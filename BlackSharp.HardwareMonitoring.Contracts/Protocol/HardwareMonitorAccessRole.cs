// SPDX-License-Identifier: MPL-2.0

namespace BlackSharp.HardwareMonitoring.Contracts.Protocol
{
    /// <summary>
    /// Defines the supported hardware monitor access role values.
    /// </summary>
    public enum HardwareMonitorAccessRole
    {
        /// <summary>
        /// Indicates that no hardware monitor access role option is selected.
        /// </summary>
        None          = 0,

        /// <summary>
        /// Identifies the local hardware monitor access role option.
        /// </summary>
        Local         = 1,

        /// <summary>
        /// Identifies the administrator hardware monitor access role option.
        /// </summary>
        Administrator = 2,

        /// <summary>
        /// Identifies the user hardware monitor access role option.
        /// </summary>
        User          = 3,
    }
}
