// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitoring.Contracts.Telemetry;

namespace BlackSharp.HardwareMonitoring.Contracts.Protocol
{
    /// <summary>
    /// Provides the hardware monitor delta implementation used by the hardware monitoring system.
    /// </summary>
    public sealed class HardwareMonitorDelta
    {
        #region Properties

        /// <summary>
        /// Gets or sets the base snapshot revision.
        /// </summary>
        public long                                         BaseSnapshotRevision             { get; init; }

        /// <summary>
        /// Gets or sets the snapshot revision.
        /// </summary>
        public long                                         SnapshotRevision                 { get; init; }

        /// <summary>
        /// Gets or sets the sensor update duration milliseconds.
        /// </summary>
        public long?                                        SensorUpdateDurationMilliseconds { get; init; }

        /// <summary>
        /// Gets or sets the changed hardware associated with this instance.
        /// </summary>
        public IReadOnlyList<HardwareModel>                 ChangedHardware                  { get; init; } = Array.Empty<HardwareModel>();

        /// <summary>
        /// Gets or sets the changed sensors associated with this instance.
        /// </summary>
        public IReadOnlyList<SensorUpdateModel>             ChangedSensors                   { get; init; } = Array.Empty<SensorUpdateModel>();

        /// <summary>
        /// Gets or sets the changed controls associated with this instance.
        /// </summary>
        public IReadOnlyList<ControlUpdateModel>            ChangedControls                  { get; init; } = Array.Empty<ControlUpdateModel>();

        /// <summary>
        /// Gets or sets the changed states associated with this instance.
        /// </summary>
        public IReadOnlyList<HardwareStateUpdateModel>      ChangedStates                    { get; init; } = Array.Empty<HardwareStateUpdateModel>();

        /// <summary>
        /// Gets or sets the removed hardware IDs associated with this instance.
        /// </summary>
        public IReadOnlyList<string>                        RemovedHardwareIDs               { get; init; } = Array.Empty<string>();

        /// <summary>
        /// Gets or sets the removed sensors associated with this instance.
        /// </summary>
        public IReadOnlyList<HardwareItemRemovalModel>      RemovedSensors                   { get; init; } = Array.Empty<HardwareItemRemovalModel>();

        /// <summary>
        /// Gets or sets the removed controls associated with this instance.
        /// </summary>
        public IReadOnlyList<HardwareItemRemovalModel>      RemovedControls                  { get; init; } = Array.Empty<HardwareItemRemovalModel>();

        /// <summary>
        /// Gets or sets the driver error.
        /// </summary>
        public string                                       DriverError                      { get; init; } = string.Empty;

        /// <summary>
        /// Gets the informational version of the remote BlackSharp.Driver assembly.
        /// </summary>
        public string                                       DriverAssemblyVersion            { get; init; } = string.Empty;

        /// <summary>
        /// Gets the driver hash or an empty value when unavailable.
        /// </summary>
        public string                                       DriverHash                       { get; init; } = string.Empty;

        /// <summary>
        /// Gets or sets the passive PCI SMBus candidate inventory.
        /// </summary>
        public IReadOnlyList<SMBusCandidateModel>           SMBusCandidates                  { get; init; } = Array.Empty<SMBusCandidateModel>();

        /// <summary>
        /// Gets provider results when they changed since the base snapshot.
        /// </summary>
        public IReadOnlyList<ProviderDiscoveryStatusModel>  ProviderDiagnostics { get; init; }

        /// <summary>
        /// Gets or sets the timestamp utc.
        /// </summary>
        public DateTime                                     TimestampUtc                     { get; init; } = DateTime.UtcNow;

        #endregion
    }
}
