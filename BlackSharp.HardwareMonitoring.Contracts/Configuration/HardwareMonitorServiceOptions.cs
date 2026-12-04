// SPDX-License-Identifier: MPL-2.0

using BlackSharp.Core.Logging;
using BlackSharp.HardwareMonitoring.Contracts.Protocol;
using System.Globalization;
using System.Net;
using System.Text.Json.Serialization;

namespace BlackSharp.HardwareMonitoring.Contracts.Configuration
{
    /// <summary>
    /// Configures the monitoring service's listener, authentication, and hardware polling.
    /// </summary>
    public sealed class HardwareMonitorServiceOptions
    {
        #region Properties

        /// <summary>
        /// Gets or sets the network address on which the service listens.
        /// </summary>
        public string Host { get; set; } = IPAddress.Loopback.ToString();

        /// <summary>
        /// Gets or sets the service's TCP listening port.
        /// </summary>
        public int Port { get; set; } = HardwareMonitorProtocolDefaults.Port;

        /// <summary>
        /// Gets or sets the language used for service-generated text.
        /// </summary>
        public string Language { get; set; } = CultureInfo.CurrentUICulture.Name;

        /// <summary>
        /// Gets or sets the minimum severity recorded by service, driver and hardware diagnostics.
        /// </summary>
        public LogLevel LogLevel { get; set; } = LogLevel.Error;

        /// <summary>
        /// Gets or sets whether failed driver I/O control requests are written to a separate log file.
        /// </summary>
        public bool EnableIoctlLogging { get; set; }

        /// <summary>
        /// Gets or sets the hashed credentials for TCP connections.
        /// </summary>
        public List<HardwareMonitorCredentialOptions> Credentials { get; set; } = new();

        /// <summary>
        /// Gets or sets the default interval between hardware polls.
        /// </summary>
        public TimeSpan ServiceUpdateInterval { get; set; } = HardwareMonitorProtocolDefaults.DefaultServiceUpdateInterval;

        /// <summary>
        /// Gets or sets optional update-interval overrides for individual hardware categories.
        /// </summary>
        public HardwareCategoryUpdateIntervals HardwareCategoryUpdateIntervals { get; set; } = new();

        /// <summary>
        /// Gets or sets optional persistent sensor-history recording.
        /// </summary>
        public SensorHistoryRecordingOptions SensorHistoryRecording { get; set; } = new();

        /// <summary>
        /// Gets or sets the sensor thresholds evaluated by the service.
        /// </summary>
        public List<SensorWarningRule> SensorWarningRules { get; set; } = new();

        /// <summary>
        /// Gets or sets how often the service rediscovers hardware.
        /// </summary>
        public TimeSpan? RediscoveryInterval { get; set; }

        /// <summary>
        /// Gets or sets the hardware backend selected for polling.
        /// </summary>
        public string BackendID { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets whether polling continues when the service has no subscribers.
        /// </summary>
        public bool UpdateWithoutSubscribers { get; set; } = true;

        /// <summary>
        /// Controls whether hidden sensors appear in service snapshots.
        /// </summary>
        public bool IncludeHiddenSensors { get; set; }

        /// <summary>
        /// Gets or sets the enabled hardware categories and discovery options.
        /// </summary>
        public HardwareMonitorHardwareOptions HardwareOptions { get; set; } = new();

        /// <summary>
        /// Controls whether the service continues running after the client exits.
        /// </summary>
        public bool KeepServiceRunningOnExit { get; set; }

        /// <summary>
        /// Controls service startup during operating-system boot.
        /// </summary>
        public bool StartWithOperatingSystem { get; set; }

        /// <summary>
        /// Gets or sets the priority requested for the service's system startup registration.
        /// </summary>
        public HardwareMonitorServiceStartupPriority ServiceStartupPriority { get; set; } =
            HardwareMonitorServiceStartupPriority.Normal;

        /// <summary>
        /// Gets or sets which service settings administrators may change remotely.
        /// </summary>
        public HardwareMonitorServiceInfluencePolicy InfluencePolicy { get; set; } = HardwareMonitorServiceInfluencePolicy.All;

        /// <summary>
        /// Controls whether the service accepts connections from remote hosts.
        /// </summary>
        public bool AllowRemoteConnections { get; set; }

        /// <summary>
        /// Controls TLS encryption for service connections.
        /// </summary>
        public bool UseTLS { get; set; }

        /// <summary>
        /// Gets or sets the path to the service's TLS certificate.
        /// </summary>
        public string ServerCertificatePath { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the password that unlocks the TLS certificate.
        /// </summary>
        public string ServerCertificatePassword { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the file path from which these settings were loaded.
        /// </summary>
        [JsonIgnore]
        public string ConfigurationPath { get; set; } = string.Empty;

        #endregion

    }
}
