// SPDX-License-Identifier: MPL-2.0

namespace BlackSharp.HardwareMonitoring.Contracts.Protocol
{
    /// <summary>
    /// Defines the supported hardware monitor update mode values.
    /// </summary>
    public enum HardwareMonitorUpdateMode
    {
        /// <summary>
        /// Identifies the delta hardware monitor update mode option.
        /// </summary>
        Delta        = 0,

        /// <summary>
        /// Identifies the full snapshot hardware monitor update mode option.
        /// </summary>
        FullSnapshot = 1,
    }
}
