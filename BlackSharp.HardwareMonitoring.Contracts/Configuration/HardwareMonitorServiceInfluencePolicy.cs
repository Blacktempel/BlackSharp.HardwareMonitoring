// SPDX-License-Identifier: MPL-2.0

namespace BlackSharp.HardwareMonitoring.Contracts.Configuration
{
    /// <summary>
    /// Defines the supported hardware monitor service influence policy values.
    /// </summary>
    [Flags]
    public enum HardwareMonitorServiceInfluencePolicy
    {
        /// <summary>
        /// Indicates that no hardware monitor service influence policy option is selected.
        /// </summary>
        None                       = 0,

        /// <summary>
        /// Identifies the change update interval hardware monitor service influence policy option.
        /// </summary>
        ChangeUpdateInterval       = 1 << 0,

        /// <summary>
        /// Identifies the change hardware monitoring hardware monitor service influence policy option.
        /// </summary>
        ChangeHardwareMonitoring   = 1 << 1,

        /// <summary>
        /// Identifies the change service configuration hardware monitor service influence policy option.
        /// </summary>
        ChangeServiceConfiguration = 1 << 2,

        /// <summary>
        /// Identifies the change credentials hardware monitor service influence policy option.
        /// </summary>
        ChangeCredentials          = 1 << 3,

        /// <summary>
        /// Identifies the restart hardware monitor service influence policy option.
        /// </summary>
        Restart                    = 1 << 4,

        /// <summary>
        /// Identifies the shutdown hardware monitor service influence policy option.
        /// </summary>
        Shutdown                   = 1 << 5,

        /// <summary>
        /// Identifies the manage application updates hardware monitor service influence policy option.
        /// </summary>
        ManageApplicationUpdates   = 1 << 6,

        /// <summary>
        /// Includes all supported hardware monitor service influence policy options.
        /// </summary>
        All                        = ChangeUpdateInterval
                                   | ChangeHardwareMonitoring
                                   | ChangeServiceConfiguration
                                   | ChangeCredentials
                                   | Restart
                                   | Shutdown
                                   | ManageApplicationUpdates,
    }
}
