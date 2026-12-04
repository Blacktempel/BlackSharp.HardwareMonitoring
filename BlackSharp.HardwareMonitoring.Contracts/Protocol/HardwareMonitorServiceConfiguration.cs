// SPDX-License-Identifier: MPL-2.0

using BlackSharp.Core.Logging;
using BlackSharp.HardwareMonitoring.Contracts.Configuration;
using System.Net;

namespace BlackSharp.HardwareMonitoring.Contracts.Protocol
{
    /// <summary>
    /// Carries the service settings exposed through the administration protocol.
    /// </summary>
    public sealed class HardwareMonitorServiceConfiguration
    {
        #region Properties

        /// <summary>
        /// Gets the language used for service-generated text.
        /// </summary>
        public string Language { get; init; } = string.Empty;

        /// <summary>
        /// Gets or sets the minimum severity recorded by service, driver and hardware diagnostics.
        /// </summary>
        public LogLevel LogLevel { get; init; } = LogLevel.Error;

        /// <summary>
        /// Gets or sets whether failed driver I/O control requests are written to a separate log file.
        /// </summary>
        public bool EnableIoctlLogging { get; init; }

        /// <summary>
        /// Gets the network address on which the service listens.
        /// </summary>
        public string Host { get; init; } = IPAddress.Loopback.ToString();

        /// <summary>
        /// Gets the service's TCP listening port.
        /// </summary>
        public int Port { get; init; } = HardwareMonitorProtocolDefaults.Port;

        /// <summary>
        /// Gets the default interval between hardware polls.
        /// </summary>
        public TimeSpan ServiceUpdateInterval { get; init; } = HardwareMonitorProtocolDefaults.DefaultServiceUpdateInterval;

        /// <summary>
        /// Gets update-interval overrides for individual hardware categories.
        /// </summary>
        public HardwareCategoryUpdateIntervals HardwareCategoryUpdateIntervals { get; init; } = new();

        /// <summary>
        /// Gets the service's persistent sensor-history settings.
        /// </summary>
        public SensorHistoryRecordingOptions SensorHistoryRecording { get; init; } = new();

        /// <summary>
        /// Gets how often the service rediscovers hardware.
        /// </summary>
        public TimeSpan? RediscoveryInterval { get; init; }

        /// <summary>
        /// Gets the hardware backend selected for polling.
        /// </summary>
        public string BackendID { get; init; } = string.Empty;

        /// <summary>
        /// Indicates whether the service polls hardware when no clients subscribe.
        /// </summary>
        public bool UpdateWithoutSubscribers { get; init; } = true;

        /// <summary>
        /// Indicates whether hidden sensors appear in service snapshots.
        /// </summary>
        public bool IncludeHiddenSensors { get; init; }

        /// <summary>
        /// Gets the enabled hardware categories and discovery options.
        /// </summary>
        public HardwareMonitorHardwareOptions HardwareOptions { get; init; } = new();

        /// <summary>
        /// Indicates whether the service continues running after the client exits.
        /// </summary>
        public bool KeepServiceRunningOnExit { get; init; }

        /// <summary>
        /// Indicates whether the service starts during operating-system boot.
        /// </summary>
        public bool StartWithOperatingSystem { get; init; }

        /// <summary>
        /// Gets the requested service startup priority. A null update value preserves the current priority.
        /// </summary>
        public HardwareMonitorServiceStartupPriority? ServiceStartupPriority { get; init; }

        /// <summary>
        /// Gets the settings administrators may change remotely.
        /// </summary>
        public HardwareMonitorServiceInfluencePolicy InfluencePolicy { get; init; } = HardwareMonitorServiceInfluencePolicy.All;

        /// <summary>
        /// Indicates whether the service accepts connections from remote hosts.
        /// </summary>
        public bool AllowRemoteConnections { get; init; }

        /// <summary>
        /// Indicates whether service connections use TLS encryption.
        /// </summary>
        public bool UseTLS { get; init; }

        /// <summary>
        /// Gets the path to the service's TLS certificate.
        /// </summary>
        public string ServerCertificatePath { get; init; } = string.Empty;

        /// <summary>
        /// Gets the password that unlocks the TLS certificate.
        /// </summary>
        public string ServerCertificatePassword { get; init; } = string.Empty;

        #endregion
    }
}
