// SPDX-License-Identifier: MPL-2.0

namespace BlackSharp.HardwareMonitoring.Contracts.Protocol
{
    /// <summary>
    /// Defines the supported hardware monitor permissions values.
    /// </summary>
    [Flags]
    public enum HardwareMonitorPermissions
    {
        /// <summary>
        /// Indicates that no hardware monitor permissions option is selected.
        /// </summary>
        None                        = 0,

        /// <summary>
        /// Identifies the read monitoring data hardware monitor permissions option.
        /// </summary>
        ReadMonitoringData          = 1 << 0,

        /// <summary>
        /// Identifies the read hardware reports hardware monitor permissions option.
        /// </summary>
        ReadHardwareReports         = 1 << 1,

        /// <summary>
        /// Identifies the configure delivery interval hardware monitor permissions option.
        /// </summary>
        ConfigureDeliveryInterval   = 1 << 2,

        /// <summary>
        /// Identifies the configure service update hardware monitor permissions option.
        /// </summary>
        ConfigureServiceUpdate      = 1 << 3,

        /// <summary>
        /// Identifies the configure hardware monitoring hardware monitor permissions option.
        /// </summary>
        ConfigureHardwareMonitoring = 1 << 4,

        /// <summary>
        /// Identifies the control hardware hardware monitor permissions option.
        /// </summary>
        ControlHardware             = 1 << 5,

        /// <summary>
        /// Identifies the restart service hardware monitor permissions option.
        /// </summary>
        RestartService              = 1 << 6,

        /// <summary>
        /// Identifies the shutdown service hardware monitor permissions option.
        /// </summary>
        ShutdownService             = 1 << 7,

        /// <summary>
        /// Identifies the manage service configuration hardware monitor permissions option.
        /// </summary>
        ManageServiceConfiguration  = 1 << 8,

        /// <summary>
        /// Identifies the manage credentials hardware monitor permissions option.
        /// </summary>
        ManageCredentials           = 1 << 9,

        /// <summary>
        /// Identifies the manage application updates hardware monitor permissions option.
        /// </summary>
        ManageApplicationUpdates    = 1 << 10,

        /// <summary>
        /// Includes all supported hardware monitor permissions options.
        /// </summary>
        All                         = ReadMonitoringData
                                    | ReadHardwareReports
                                    | ConfigureDeliveryInterval
                                    | ConfigureServiceUpdate
                                    | ConfigureHardwareMonitoring
                                    | ControlHardware
                                    | RestartService
                                    | ShutdownService
                                    | ManageServiceConfiguration
                                    | ManageCredentials
                                    | ManageApplicationUpdates,

        /// <summary>
        /// Identifies the user hardware monitor permissions option.
        /// </summary>
        User                        = ReadMonitoringData
                                    | ReadHardwareReports
                                    | ConfigureDeliveryInterval,
    }
}
