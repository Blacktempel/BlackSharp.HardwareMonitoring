// SPDX-License-Identifier: MPL-2.0

using BlackSharp.Core.Network;
using System.Globalization;
using System.Net.Sockets;
using PlatformOperatingSystem = BlackSharp.Core.Platform.OperatingSystem;

#if NET8_0_OR_GREATER
using BlackSharp.HardwareMonitoring.Contracts.Protocol;
#endif

namespace BlackSharp.HardwareMonitoring.Contracts.Configuration
{
    /// <summary>
    /// Provides local service IPC authenticated by the operating system.
    /// </summary>
    public static class HardwareMonitorLocalTransport
    {
        #region Fields

        /// <summary>
        /// The default application identifier for local IPC endpoints.
        /// </summary>
        public const string DefaultApplicationID = "BlackSharp.HardwareMonitor";

        /// <summary>
        /// The maximum application identifier length in ASCII characters.
        /// </summary>
        private const int MaximumApplicationIDLength = 64;

        #endregion

        #region Public

        /// <summary>
        /// Creates an OS-authenticated listener for the supplied desktop account.
        /// </summary>
        /// <param name="port">The service port used as a local instance identifier.</param>
        /// <param name="account">The authorized Windows user SID or numeric Linux UID.</param>
        /// <param name="applicationID">The ASCII application identifier included in the endpoint name.</param>
        /// <returns>The listening endpoint.</returns>
        /// <exception cref="ArgumentOutOfRangeException">The port is outside the valid range.</exception>
        /// <exception cref="ArgumentException">The application identifier is invalid.</exception>
        /// <exception cref="UnauthorizedAccessException">The listener requires an elevated Windows process or a Linux root process.</exception>
        /// <exception cref="PlatformNotSupportedException">The platform does not support this local transport.</exception>
        public static IHardwareMonitorLocalListener Listen(int port, string account, string applicationID = DefaultApplicationID)
        {
            var name = GetName(port, applicationID);

            if (PlatformOperatingSystem.IsWindows())
            {
                return new WindowsHardwareMonitorLocalListener(name, account);
            }

#if NET8_0_OR_GREATER
            if (PlatformOperatingSystem.IsLinux())
            {
                return new LinuxHardwareMonitorLocalListener(name, uint.Parse(account, NumberStyles.None, CultureInfo.InvariantCulture));
            }
#endif

            throw new PlatformNotSupportedException("Local service IPC requires Windows or .NET 8 or later on Linux.");
        }

        /// <summary>
        /// Connects to the local IPC endpoint and verifies the server's operating-system identity.
        /// </summary>
        /// <param name="port">The service port used as a local instance identifier.</param>
        /// <param name="cancellationToken">Cancels the connection.</param>
        /// <param name="applicationID">The ASCII application identifier included in the endpoint name.</param>
        /// <returns>The authenticated service stream.</returns>
        /// <exception cref="ArgumentOutOfRangeException">The port is outside the valid range.</exception>
        /// <exception cref="ArgumentException">The application identifier is invalid.</exception>
        /// <exception cref="OperationCanceledException">The connection attempt was canceled.</exception>
        /// <exception cref="System.Security.Authentication.AuthenticationException">The server identity could not be verified.</exception>
        /// <exception cref="PlatformNotSupportedException">The platform does not support this local transport.</exception>
        public static async Task<Stream> ConnectAsync(
            int port, CancellationToken cancellationToken, string applicationID = DefaultApplicationID)
        {
            var name = GetName(port, applicationID);

            if (PlatformOperatingSystem.IsWindows())
            {
                return await WindowsHardwareMonitorLocalListener.ConnectAsync(name, cancellationToken).ConfigureAwait(false);
            }

#if NET8_0_OR_GREATER
            if (PlatformOperatingSystem.IsLinux())
            {
                return await LinuxHardwareMonitorLocalListener.ConnectAsync(name, cancellationToken).ConfigureAwait(false);
            }
#endif

            throw new PlatformNotSupportedException("Local service IPC requires Windows or .NET 8 or later on Linux.");
        }

        /// <summary>
        /// Probes the local IPC endpoint and verifies the server's operating-system identity.
        /// </summary>
        /// <param name="port">The service port used as a local instance identifier.</param>
        /// <param name="cancellationToken">Cancels the probe.</param>
        /// <param name="applicationID">The ASCII application identifier included in the endpoint name.</param>
        /// <returns>The authenticated service stream, or <see langword="null"/> if the endpoint is unavailable within the connection timeout.</returns>
        /// <exception cref="ArgumentOutOfRangeException">The port is outside the valid range.</exception>
        /// <exception cref="ArgumentException">The application identifier is invalid.</exception>
        /// <exception cref="OperationCanceledException">The caller canceled the probe.</exception>
        /// <exception cref="System.Security.Authentication.AuthenticationException">The server identity could not be verified.</exception>
        /// <exception cref="UnauthorizedAccessException">Windows denied access to the pipe.</exception>
        /// <exception cref="IOException">A non-transient I/O error prevented the Windows pipe from opening.</exception>
        /// <exception cref="SocketException">An unexpected Linux socket error prevented the connection.</exception>
        /// <exception cref="PlatformNotSupportedException">The platform does not support this local transport.</exception>
        public static async Task<Stream> TryConnectAsync(
            int port, CancellationToken cancellationToken, string applicationID = DefaultApplicationID)
        {
            var name = GetName(port, applicationID);
            cancellationToken.ThrowIfCancellationRequested();

            if (PlatformOperatingSystem.IsWindows())
            {
                return await WindowsHardwareMonitorLocalListener.TryConnectAsync(name, cancellationToken).ConfigureAwait(false);
            }

#if NET8_0_OR_GREATER
            if (PlatformOperatingSystem.IsLinux())
            {
                using var timeout = new CancellationTokenSource(HardwareMonitorProtocolDefaults.LocalhostConnectTimeoutMilliseconds);
                using var linkedSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, timeout.Token);

                try
                {
                    return await LinuxHardwareMonitorLocalListener.ConnectAsync(name, linkedSource.Token).ConfigureAwait(false);
                }
                catch (SocketException exception) when (exception.SocketErrorCode == SocketError.ConnectionRefused)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    return null;
                }
                catch (OperationCanceledException) when (timeout.IsCancellationRequested && !cancellationToken.IsCancellationRequested)
                {
                    return null;
                }
            }
#endif

            throw new PlatformNotSupportedException("Local service IPC requires Windows or .NET 8 or later on Linux.");
        }

        #endregion

        #region Private

        /// <summary>
        /// Validates the application identifier and port, then formats the endpoint name.
        /// </summary>
        /// <param name="port">The service instance identifier.</param>
        /// <param name="applicationID">The application identifier.</param>
        /// <returns>The pipe or socket name.</returns>
        /// <exception cref="ArgumentOutOfRangeException">The port is outside the valid range.</exception>
        /// <exception cref="ArgumentException">The application identifier is invalid.</exception>
        private static string GetName(int port, string applicationID)
        {
            if (!PortValidation.IsValid(port))
            {
                throw new ArgumentOutOfRangeException(nameof(port));
            }

            if (string.IsNullOrEmpty(applicationID) || applicationID.Length > MaximumApplicationIDLength
             || applicationID.Any(character => character is not (>= 'a' and <= 'z')
                                             and not (>= 'A' and <= 'Z')
                                             and not (>= '0' and <= '9')
                                             and not '.' and not '-' and not '_'))
            {
                throw new ArgumentException("An ASCII application identifier is required.", nameof(applicationID));
            }

            return applicationID + ".Local.v1." + port.ToString(CultureInfo.InvariantCulture);
        }

        #endregion
    }
}
