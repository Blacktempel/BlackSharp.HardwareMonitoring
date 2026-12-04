// SPDX-License-Identifier: MPL-2.0

namespace BlackSharp.HardwareMonitoring.Contracts.Telemetry
{
    /// <summary>
    /// Defines the supported sensor kind values.
    /// </summary>
    public enum SensorKind
    {
        /// <summary>
        /// Indicates that the sensor kind value could not be determined.
        /// </summary>
        Unknown     = 0,

        /// <summary>
        /// Identifies the voltage sensor kind option.
        /// </summary>
        Voltage     = 1,

        /// <summary>
        /// Identifies the fan sensor kind option.
        /// </summary>
        Fan         = 2,

        /// <summary>
        /// Identifies the temperature sensor kind option.
        /// </summary>
        Temperature = 3,

        /// <summary>
        /// Identifies the flow sensor kind option.
        /// </summary>
        Flow        = 4,

        /// <summary>
        /// Identifies the current sensor kind option.
        /// </summary>
        Current     = 5,

        /// <summary>
        /// Identifies the power sensor kind option.
        /// </summary>
        Power       = 6,

        /// <summary>
        /// Identifies the energy sensor kind option.
        /// </summary>
        Energy      = 7,

        /// <summary>
        /// Identifies the clock sensor kind option.
        /// </summary>
        Clock       = 8,

        /// <summary>
        /// Identifies the load sensor kind option.
        /// </summary>
        Load        = 9,

        /// <summary>
        /// Identifies the level sensor kind option.
        /// </summary>
        Level       = 10,

        /// <summary>
        /// Identifies the capacity sensor kind option.
        /// </summary>
        Capacity    = 11,

        /// <summary>
        /// Identifies the data sensor kind option.
        /// </summary>
        Data        = 12,

        /// <summary>
        /// Identifies the throughput sensor kind option.
        /// </summary>
        Throughput  = 13,

        /// <summary>
        /// Identifies the time sensor kind option.
        /// </summary>
        Time        = 14,

        /// <summary>
        /// Identifies the humidity sensor kind option.
        /// </summary>
        Humidity    = 15,

        /// <summary>
        /// Identifies the pressure sensor kind option.
        /// </summary>
        Pressure    = 16,

        /// <summary>
        /// Identifies the noise sensor kind option.
        /// </summary>
        Noise       = 17,

        /// <summary>
        /// Identifies the other sensor kind option.
        /// </summary>
        Other       = 255,
    }
}
