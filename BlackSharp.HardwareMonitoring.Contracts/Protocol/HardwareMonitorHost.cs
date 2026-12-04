// SPDX-License-Identifier: MPL-2.0

using System.Net;

namespace BlackSharp.HardwareMonitoring.Contracts.Protocol
{
    /// <summary>
    /// Provides the hardware monitor host implementation used by the hardware monitoring system.
    /// </summary>
    public static class HardwareMonitorHost
    {
        #region Public

        /// <summary>
        /// Determines whether loopback.
        /// </summary>
        /// <param name="host">The host used by the operation.</param>
        /// <returns>
        /// <see langword="true"/> when the requested condition is satisfied; otherwise, <see langword="false"/>.
        /// </returns>
        public static bool IsLoopback(string host)
        {
            return TryGetLoopbackAddress(host, out _);
        }

        /// <summary>
        /// Attempts to get loopback address.
        /// </summary>
        /// <param name="host">The host used by the operation.</param>
        /// <param name="address">When this method returns, contains the address result.</param>
        /// <returns><see langword="true"/> when the operation succeeds; otherwise, <see langword="false"/>.</returns>
        public static bool TryGetLoopbackAddress(string host, out string address)
        {
            address = string.Empty;

            if (string.IsNullOrWhiteSpace(host))
            {
                return false;
            }

            var normalizedHost = host.Trim();

            // Normalize the name to the canonical IPv4 loopback value, while preserving explicit IPv4 or IPv6 loopback
            // addresses in their canonical representation.
            if (string.Equals(normalizedHost, "localhost", StringComparison.OrdinalIgnoreCase))
            {
                address = IPAddress.Loopback.ToString();

                return true;
            }

            if (IPAddress.TryParse(normalizedHost, out var parsedAddress)
             && IPAddress.IsLoopback(parsedAddress))
            {
                address = parsedAddress.ToString();

                return true;
            }

            return false;
        }

        #endregion
    }
}
