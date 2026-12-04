// SPDX-License-Identifier: MPL-2.0

namespace BlackSharp.HardwareMonitoring.Contracts.Protocol
{
    /// <summary>
    /// Identifies hardware-monitoring protocol requests, responses, and notifications.
    /// </summary>
    public enum HardwareMonitorProtocolMessageKind
    {
        /// <summary>
        /// Represents an unspecified message kind.
        /// </summary>
        Unknown                                     = 0,

        /// <summary>
        /// Requests a client handshake.
        /// </summary>
        Hello                                       = 1,

        /// <summary>
        /// Returns the handshake result and service capabilities.
        /// </summary>
        HelloResult                                 = 2,

        /// <summary>
        /// Requests a subscription to hardware updates.
        /// </summary>
        SubscribeUpdates                            = 3,

        /// <summary>
        /// Changes an existing hardware-update subscription.
        /// </summary>
        UpdateSubscription                          = 4,

        /// <summary>
        /// Requests automatic control for a fan.
        /// </summary>
        SetAutomaticFanControl                      = 5,

        /// <summary>
        /// Requests a manual fan duty percentage.
        /// </summary>
        SetManualFanDutyPercent                     = 6,

        /// <summary>
        /// Returns the outcome of a command.
        /// </summary>
        CommandResult                               = 7,

        /// <summary>
        /// Reports a protocol error.
        /// </summary>
        Error                                       = 8,

        /// <summary>
        /// Requests a hardware report.
        /// </summary>
        GetHardwareReport                           = 9,

        /// <summary>
        /// Returns a hardware report.
        /// </summary>
        HardwareReport                              = 10,

        /// <summary>
        /// Requests service shutdown.
        /// </summary>
        ShutdownService                             = 11,

        /// <summary>
        /// Delivers a hardware snapshot or delta update.
        /// </summary>
        HardwareUpdate                              = 12,

        /// <summary>
        /// Changes the default hardware polling interval.
        /// </summary>
        SetServiceUpdateInterval                    = 13,

        /// <summary>
        /// Changes the hardware monitoring options.
        /// </summary>
        UpdateHardwareMonitoring                    = 14,

        /// <summary>
        /// Requests a service restart.
        /// </summary>
        RestartService                              = 15,

        /// <summary>
        /// Requests the current service configuration.
        /// </summary>
        GetServiceConfiguration                     = 16,

        /// <summary>
        /// Returns the service configuration.
        /// </summary>
        ServiceConfiguration                        = 17,

        /// <summary>
        /// Changes the service configuration.
        /// </summary>
        UpdateServiceConfiguration                  = 18,

        /// <summary>
        /// Changes service credentials.
        /// </summary>
        UpdateCredentials                           = 19,

        /// <summary>
        /// Requests a connection health response.
        /// </summary>
        Ping                                        = 20,

        /// <summary>
        /// Responds to a connection health request.
        /// </summary>
        Pong                                        = 21,

        /// <summary>
        /// Changes service configuration and credentials in one request.
        /// </summary>
        UpdateServiceConfigurationAndCredentials    = 22,

        /// <summary>
        /// Changes category-specific hardware polling intervals.
        /// </summary>
        SetHardwareCategoryUpdateIntervals          = 23,

        /// <summary>
        /// Opens a loopback-only, read-only tray status connection.
        /// </summary>
        TrayHello                                   = 24,

        /// <summary>
        /// Confirms a read-only tray status connection.
        /// </summary>
        TrayReady                                   = 25,

        /// <summary>
        /// Notifies tray clients that the service is stopping.
        /// </summary>
        ServiceStopping                             = 26,

        /// <summary>
        /// Requests recorded sensor observations for a specified time interval.
        /// </summary>
        GetRecordedSensorHistory                    = 27,

        /// <summary>
        /// Returns recorded sensor observations for the requested time interval.
        /// </summary>
        RecordedSensorHistory                       = 28,

        /// <summary>
        /// Requests the service-owned sensor warning rules.
        /// </summary>
        GetSensorWarningRules                       = 29,

        /// <summary>
        /// Returns the service-owned sensor warning rules.
        /// </summary>
        SensorWarningRules                          = 30,

        /// <summary>
        /// Creates or updates one service-owned sensor warning rule.
        /// </summary>
        UpsertSensorWarningRule                     = 31,

        /// <summary>
        /// Removes one service-owned sensor warning rule.
        /// </summary>
        RemoveSensorWarningRule                     = 32,

        /// <summary>
        /// Requests the monitoring service process CPU counters.
        /// </summary>
        GetServiceProcessCpuSample                  = 33,

        /// <summary>
        /// Returns the monitoring service process CPU counters.
        /// </summary>
        ServiceProcessCpuSample                     = 34,

        /// <summary>
        /// Requests a manifest of ACPI tables from the service machine.
        /// </summary>
        GetACPITableSnapshot                        = 200,

        /// <summary>
        /// Returns the manifest and an identifier for subsequent table chunks.
        /// </summary>
        ACPITableSnapshot                           = 201,

        /// <summary>
        /// Requests a chunk of one ACPI table.
        /// </summary>
        GetACPITableChunk                           = 202,

        /// <summary>
        /// Returns a chunk of one ACPI table.
        /// </summary>
        ACPITableChunk                              = 203,

        /// <summary>
        /// Checks for an available remote update.
        /// </summary>
        CheckRemoteUpdate                           = 1000,

        /// <summary>
        /// Starts a remote update.
        /// </summary>
        StartRemoteUpdate                           = 1001,

        /// <summary>
        /// Requests the remote update status.
        /// </summary>
        GetRemoteUpdateStatus                       = 1002,

        /// <summary>
        /// Requests cancellation of a remote update.
        /// </summary>
        CancelRemoteUpdate                          = 1003,

        /// <summary>
        /// Returns the remote update status.
        /// </summary>
        RemoteUpdateStatus                          = 1004,
    }
}
