// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitoring.Contracts.Configuration;
using System.Net.Security;

namespace BlackSharp.HardwareMonitoring.Client.Transport
{
    /// <summary>
    /// Provides the server certificate validation implementation used by the hardware monitoring system.
    /// </summary>
    internal static class ServerCertificateValidation
    {
        #region Internal

        /// <summary>
        /// Processes create for the server certificate validation component.
        /// </summary>
        /// <param name="connectionOptions">The connection options used by the operation.</param>
        /// <returns>The value produced by create.</returns>
        /// <exception cref="ArgumentNullException">
        /// Thrown when <paramref name="connectionOptions"/> is <see langword="null"/>.
        /// </exception>
        internal static RemoteCertificateValidationCallback Create(HardwareMonitorConnectionOptions connectionOptions)
        {
            if (connectionOptions == null)
            {
                throw new ArgumentNullException(nameof(connectionOptions));
            }

            return (_, _, _, errors) =>
                errors == SslPolicyErrors.None
                || connectionOptions.AllowUntrustedServerCertificate;
        }

        #endregion
    }
}
