// SPDX-License-Identifier: MPL-2.0

namespace BlackSharp.HardwareMonitoring.Contracts.Telemetry
{
    /// <summary>
    /// Defines the supported fan control mode values.
    /// </summary>
    public enum FanControlMode
    {
        /// <summary>
        /// Indicates that the fan control mode value could not be determined.
        /// </summary>
        Unknown    = 0,

        /// <summary>
        /// Identifies the manual duty fan control mode option.
        /// </summary>
        ManualDuty = 1,

        /// <summary>
        /// Identifies the automatic fan control mode option.
        /// </summary>
        Automatic  = 2,

        /// <summary>
        /// Identifies the curve fan control mode option.
        /// </summary>
        Curve      = 3,

        /// <summary>
        /// Identifies the off fan control mode option.
        /// </summary>
        Off        = 4,
    }
}
