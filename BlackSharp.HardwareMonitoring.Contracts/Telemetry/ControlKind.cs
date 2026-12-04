// SPDX-License-Identifier: MPL-2.0

namespace BlackSharp.HardwareMonitoring.Contracts.Telemetry
{
    /// <summary>
    /// Defines the supported control kind values.
    /// </summary>
    public enum ControlKind
    {
        /// <summary>
        /// Indicates that the control kind value could not be determined.
        /// </summary>
        Unknown           = 0,

        /// <summary>
        /// Identifies the fan control kind option.
        /// </summary>
        Fan               = 1,

        /// <summary>
        /// Identifies the pump control kind option.
        /// </summary>
        Pump              = 2,

        /// <summary>
        /// Identifies the voltage control kind option.
        /// </summary>
        Voltage           = 3,

        /// <summary>
        /// Identifies the power limit control kind option.
        /// </summary>
        PowerLimit        = 4,

        /// <summary>
        /// Identifies the clock control kind option.
        /// </summary>
        Clock             = 5,

        /// <summary>
        /// Identifies the brightness control kind option.
        /// </summary>
        Brightness        = 6,

        /// <summary>
        /// Identifies the temperature target control kind option.
        /// </summary>
        TemperatureTarget = 7,

        /// <summary>
        /// Identifies the other control kind option.
        /// </summary>
        Other             = 255,
    }
}
