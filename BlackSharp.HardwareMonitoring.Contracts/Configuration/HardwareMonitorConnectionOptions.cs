// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitoring.Contracts.Protocol;
using System.Net;

namespace BlackSharp.HardwareMonitoring.Contracts.Configuration
{
    /// <summary>
    /// Specifies configuration used by the hardware monitor connection component.
    /// </summary>
    public sealed class HardwareMonitorConnectionOptions
    {
        #region Fields

        /// <summary>
        /// Defines the default maximum connection attempts.
        /// </summary>
        public const int DefaultMaximumConnectionAttempts = 5;

        #endregion

        #region Properties

        /// <summary>
        /// Gets or sets the host.
        /// </summary>
        public string Host { get; set; } = IPAddress.Loopback.ToString();

        /// <summary>
        /// Gets or sets the port.
        /// </summary>
        public int Port { get; set; } = HardwareMonitorProtocolDefaults.Port;

        /// <summary>
        /// Gets or sets whether to use OS-authenticated local IPC instead of TCP.
        /// </summary>
        public bool UseLocalTransport { get; set; }

        /// <summary>
        /// Gets or sets the application identifier in the local IPC endpoint name.
        /// </summary>
        public string LocalTransportApplicationID { get; set; } = HardwareMonitorLocalTransport.DefaultApplicationID;

        /// <summary>
        /// Gets or sets the authentication token.
        /// </summary>
        public string AuthenticationToken { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets a value indicating whether TLS is enabled.
        /// </summary>
        public bool UseTLS { get; set; }

        /// <summary>
        /// Gets or sets the allow untrusted server certificate.
        /// </summary>
        public bool AllowUntrustedServerCertificate { get; set; }

        /// <summary>
        /// Gets or sets the maximum connection attempts.
        /// </summary>
        public int MaximumConnectionAttempts { get; set; } = DefaultMaximumConnectionAttempts;

        #endregion

        #region Public

        /// <summary>
        /// Copies the connection options.
        /// </summary>
        /// <returns>A new set of connection options with the same values.</returns>
        public HardwareMonitorConnectionOptions Clone()
        {
            return new HardwareMonitorConnectionOptions
            {
                Host                            = Host,
                Port                            = Port,
                UseLocalTransport               = UseLocalTransport,
                LocalTransportApplicationID     = LocalTransportApplicationID,
                AuthenticationToken             = AuthenticationToken,
                UseTLS                          = UseTLS,
                AllowUntrustedServerCertificate = AllowUntrustedServerCertificate,
                MaximumConnectionAttempts       = MaximumConnectionAttempts,
            };
        }

        #endregion
    }
}
