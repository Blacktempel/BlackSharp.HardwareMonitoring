// SPDX-License-Identifier: MPL-2.0

namespace BlackSharp.HardwareMonitoring.Contracts.Configuration
{
    /// <summary>
    /// Defines the scheduling priority requested for the service's system startup registration.
    /// </summary>
    public enum HardwareMonitorServiceStartupPriority
    {
        /// <summary>
        /// Requests the normal scheduling priority.
        /// </summary>
        Normal = 0,

        /// <summary>
        /// Requests a scheduling priority below normal.
        /// </summary>
        Low    = 1,

        /// <summary>
        /// Requests a scheduling priority above normal.
        /// </summary>
        High   = 2,
    }
}
