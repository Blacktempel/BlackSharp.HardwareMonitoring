// SPDX-License-Identifier: MPL-2.0

namespace BlackSharp.HardwareMonitoring.Contracts.Protocol
{
    /// <summary>
    /// Defines the supported hardware monitor report kind values.
    /// </summary>
    public enum HardwareMonitorReportKind
    {
        /// <summary>
        /// Identifies the standard hardware monitor report kind option.
        /// </summary>
        Standard = 0,

        /// <summary>
        /// Identifies the extended hardware monitor report kind option.
        /// </summary>
        Extended = 1,
    }
}
