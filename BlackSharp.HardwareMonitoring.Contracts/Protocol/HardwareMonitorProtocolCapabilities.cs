// SPDX-License-Identifier: MPL-2.0

namespace BlackSharp.HardwareMonitoring.Contracts.Protocol
{
    /// <summary>
    /// Describes the protocol features and service state advertised during connection setup.
    /// </summary>
    public sealed class HardwareMonitorProtocolCapabilities
    {
        #region Properties

        /// <summary>
        /// Gets or sets the protocol version.
        /// </summary>
        public int ProtocolVersion { get; init; } = HardwareMonitorProtocolDefaults.ProtocolVersion;

        /// <summary>
        /// Gets or sets a value indicating whether this instance supports delta updates.
        /// </summary>
        public bool SupportsDeltaUpdates { get; init; } = true;

        /// <summary>
        /// Gets or sets a value indicating whether this instance supports full snapshots.
        /// </summary>
        public bool SupportsFullSnapshots { get; init; } = true;

        /// <summary>
        /// Gets or sets a value indicating whether this instance supports fan control.
        /// </summary>
        public bool SupportsFanControl { get; init; } = true;

        /// <summary>
        /// Gets or sets a value indicating whether this instance supports hardware reports.
        /// </summary>
        public bool SupportsHardwareReports { get; init; } = true;

        /// <summary>
        /// Gets whether recorded sensor history can be queried from this service.
        /// </summary>
        public bool SupportsRecordedSensorHistory { get; init; }

        /// <summary>
        /// Gets whether the authenticated client can request service process CPU samples.
        /// </summary>
        public bool SupportsServiceProcessCpuSampling { get; init; }

        /// <summary>
        /// Gets or sets the remote update protocol version.
        /// </summary>
        public int RemoteUpdateProtocolVersion { get; init; } = HardwareMonitorProtocolDefaults.RemoteUpdateProtocolVersion;

        /// <summary>
        /// Gets or sets a value indicating whether this instance supports remote updates.
        /// </summary>
        public bool SupportsRemoteUpdates { get; init; } = true;

        /// <summary>
        /// Gets or sets a value indicating whether this instance supports repair.
        /// </summary>
        public bool SupportsRepair { get; init; } = true;

        /// <summary>
        /// Gets or sets a value indicating whether this instance supports TLS.
        /// </summary>
        public bool SupportsTLS { get; init; }

        /// <summary>
        /// Gets or sets the requires authentication.
        /// </summary>
        public bool RequiresAuthentication { get; init; }

        /// <summary>
        /// Gets or sets the service is elevated.
        /// </summary>
        public bool ServiceIsElevated { get; init; }

        /// <summary>
        /// Gets or sets the service process identifier.
        /// </summary>
        public int ServiceProcessID { get; init; }

        /// <summary>
        /// Gets or sets the service machine name.
        /// </summary>
        public string ServiceMachineName { get; init; } = string.Empty;

        /// <summary>
        /// Gets or sets the service operating system.
        /// </summary>
        public string ServiceOperatingSystem { get; init; } = string.Empty;

        /// <summary>
        /// Gets or sets the service version.
        /// </summary>
        public string ServiceVersion { get; init; } = string.Empty;

        /// <summary>
        /// Gets or sets the access role.
        /// </summary>
        public HardwareMonitorAccessRole AccessRole { get; init; }

        /// <summary>
        /// Gets the operations permitted for the authenticated client.
        /// </summary>
        public HardwareMonitorPermissions Permissions { get; init; }

        /// <summary>
        /// Gets or sets the service update interval.
        /// </summary>
        public TimeSpan ServiceUpdateInterval { get; init; } = HardwareMonitorProtocolDefaults.DefaultServiceUpdateInterval;

        /// <summary>
        /// Gets the optional update-interval overrides for individual hardware categories.
        /// </summary>
        public Configuration.HardwareCategoryUpdateIntervals HardwareCategoryUpdateIntervals { get; init; } = new();

        /// <summary>
        /// Gets or sets the backend identifier.
        /// </summary>
        public string BackendID { get; init; } = string.Empty;

        /// <summary>
        /// Gets or sets whether polling continues when the service has no subscribers.
        /// </summary>
        public bool UpdateWithoutSubscribers { get; init; } = true;

        /// <summary>
        /// Indicates whether the service continues running after the client exits.
        /// </summary>
        public bool KeepServiceRunningOnExit { get; init; }

        /// <summary>
        /// Gets or sets a value indicating whether the service starts with the operating system.
        /// </summary>
        public bool StartWithOperatingSystem { get; init; }

        /// <summary>
        /// Gets the configured priority for service startup. A null value indicates that priority changes are unavailable.
        /// </summary>
        public Configuration.HardwareMonitorServiceStartupPriority? ServiceStartupPriority { get; init; }

        /// <summary>
        /// Gets or sets the influence policy.
        /// </summary>
        public Configuration.HardwareMonitorServiceInfluencePolicy InfluencePolicy { get; init; }
            = Configuration.HardwareMonitorServiceInfluencePolicy.All;

        #endregion
    }
}
