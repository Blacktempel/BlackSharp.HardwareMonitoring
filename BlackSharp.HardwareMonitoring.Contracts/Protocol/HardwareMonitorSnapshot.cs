// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitoring.Contracts.Telemetry;

namespace BlackSharp.HardwareMonitoring.Contracts.Protocol
{
    /// <summary>
    /// Provides the hardware monitor snapshot implementation used by the hardware monitoring system.
    /// </summary>
    public sealed class HardwareMonitorSnapshot
    {
        #region Properties

        /// <summary>
        /// Gets the empty.
        /// </summary>
        public static HardwareMonitorSnapshot Empty { get; } = new HardwareMonitorSnapshot();

        /// <summary>
        /// Gets or sets the snapshot revision.
        /// </summary>
        public long SnapshotRevision { get; init; }

        /// <summary>
        /// Gets or sets the sensor update duration milliseconds.
        /// </summary>
        public long? SensorUpdateDurationMilliseconds { get; init; }

        /// <summary>
        /// Gets or sets the hardware associated with this instance.
        /// </summary>
        public IReadOnlyList<HardwareModel> Hardware { get; init; } = Array.Empty<HardwareModel>();

        /// <summary>
        /// Gets or sets the passive PCI SMBus candidate inventory.
        /// </summary>
        public IReadOnlyList<SMBusCandidateModel> SMBusCandidates { get; init; } = Array.Empty<SMBusCandidateModel>();

        /// <summary>
        /// Gets the latest results of registered hardware providers.
        /// </summary>
        public IReadOnlyList<ProviderDiscoveryStatusModel> ProviderDiagnostics { get; init; } = Array.Empty<ProviderDiscoveryStatusModel>();

        /// <summary>
        /// Gets or sets the driver error.
        /// </summary>
        public string DriverError { get; init; } = string.Empty;

        /// <summary>
        /// Gets the informational version of the remote BlackSharp.Driver assembly.
        /// </summary>
        public string DriverAssemblyVersion { get; init; } = string.Empty;

        /// <summary>
        /// Gets the driver hash or an empty value when unavailable.
        /// </summary>
        public string DriverHash { get; init; } = string.Empty;

        /// <summary>
        /// Gets or sets the timestamp utc.
        /// </summary>
        public DateTime TimestampUtc { get; init; } = DateTime.UtcNow;

        #endregion
    }
}
