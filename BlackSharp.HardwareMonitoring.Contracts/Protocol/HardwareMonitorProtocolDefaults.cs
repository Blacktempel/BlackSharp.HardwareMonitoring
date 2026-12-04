// SPDX-License-Identifier: MPL-2.0

using System.Net;

namespace BlackSharp.HardwareMonitoring.Contracts.Protocol
{
    /// <summary>
    /// Defines protocol versions, transfer limits, and default service intervals.
    /// </summary>
    public static class HardwareMonitorProtocolDefaults
    {
        #region Fields

        /// <summary>
        /// Contains the IPv4 loopback address as a string.
        /// </summary>
        public static readonly string Localhost = IPAddress.Loopback.ToString();

        /// <summary>
        /// Defines the maximum localhost connection timeout in milliseconds.
        /// </summary>
        public const int    LocalhostConnectTimeoutMilliseconds = 750;

        /// <summary>
        /// Defines the default TCP port for the monitoring service.
        /// </summary>
        public const int    Port                                = 48731;

        /// <summary>
        /// Defines the hardware-monitoring protocol version.
        /// </summary>
        public const int    ProtocolVersion                     = 1;

        /// <summary>
        /// Defines the remote-update protocol version.
        /// </summary>
        public const int    RemoteUpdateProtocolVersion         = 1;

        /// <summary>
        /// Defines the maximum size of one ACPI table in bytes.
        /// </summary>
        public const int MaximumACPITableBytes    = 16 * 1024 * 1024;

        /// <summary>
        /// Defines the maximum total ACPI table data retained for one export, in bytes.
        /// </summary>
        public const int MaximumACPISnapshotBytes = 64 * 1024 * 1024;

        /// <summary>
        /// Defines the maximum ACPI table chunk size in bytes.
        /// </summary>
        public const int ACPITableChunkSize       = 256 * 1024;

        /// <summary>
        /// Defines the maximum hardware and sensor identifier length in a recorded-history query.
        /// </summary>
        public const int MaximumRecordedHistoryIdentifierLength = 512;

        /// <summary>
        /// Defines the minimum sample limit accepted for a recorded-history query.
        /// </summary>
        public const int MinimumRecordedHistorySamples = 4;

        /// <summary>
        /// Defines the maximum number of recorded sensor observations in one protocol response.
        /// </summary>
        public const int MaximumRecordedHistorySamples = 4096;

        /// <summary>
        /// Defines the default service update interval.
        /// </summary>
        public static readonly TimeSpan DefaultServiceUpdateInterval = TimeSpan.FromSeconds(1);

        /// <summary>
        /// Defines the shortest supported hardware polling interval.
        /// </summary>
        public static readonly TimeSpan MinimumServiceUpdateInterval = TimeSpan.FromMilliseconds(100);

        /// <summary>
        /// Defines the longest supported hardware polling interval.
        /// </summary>
        public static readonly TimeSpan MaximumServiceUpdateInterval = TimeSpan.FromMinutes(5);

        /// <summary>
        /// Defines the longest supported client delivery interval.
        /// </summary>
        public static readonly TimeSpan MaximumDeliveryInterval      = TimeSpan.FromHours(1);

        #endregion
    }
}
