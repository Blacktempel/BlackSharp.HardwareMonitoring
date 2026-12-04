// SPDX-License-Identifier: MPL-2.0

namespace BlackSharp.HardwareMonitoring.Contracts.Configuration
{
    /// <summary>
    /// Selects the threshold direction of a sensor warning rule.
    /// </summary>
    public enum SensorWarningComparison
    {
        /// <summary>
        /// Activates the rule when a reading exceeds its threshold.
        /// </summary>
        Above,

        /// <summary>
        /// Activates the rule when a reading falls below its threshold.
        /// </summary>
        Below,
    }
}
