// SPDX-License-Identifier: MPL-2.0

namespace BlackSharp.HardwareMonitoring.Contracts.Telemetry
{
    /// <summary>
    /// Provides the hardware monitor units implementation used by the hardware monitoring system.
    /// </summary>
    public static class HardwareMonitorUnits
    {
        #region Fields

        /// <summary>
        /// Defines the fixed hertz value used by this component.
        /// </summary>
        public const string Hertz = "Hz";

        /// <summary>
        /// Represents kilohertz.
        /// </summary>
        public const string Kilohertz = "kHz";

        /// <summary>
        /// Defines the fixed megahertz value used by this component.
        /// </summary>
        public const string Megahertz = "MHz";

        /// <summary>
        /// Defines the fixed ampere value used by this component.
        /// </summary>
        public const string Ampere = "A";

        /// <summary>
        /// Defines the fixed celsius value used by this component.
        /// </summary>
        public const string Celsius = "°C";

        /// <summary>
        /// Defines the fixed fahrenheit value used by this component.
        /// </summary>
        public const string Fahrenheit = "°F";

        /// <summary>
        /// Defines the fixed kelvin value used by this component.
        /// </summary>
        public const string Kelvin = "K";

        /// <summary>
        /// Defines the fixed decibels A value used by this component.
        /// </summary>
        public const string DecibelsA = "dBA";

        /// <summary>
        /// Defines the fixed hectopascal value used by this component.
        /// </summary>
        public const string Hectopascal = "hPa";

        /// <summary>
        /// Defines the fixed liters per hour value used by this component.
        /// </summary>
        public const string LitersPerHour = "L/h";

        /// <summary>
        /// Defines the fixed milliwatt hours value used by this component.
        /// </summary>
        public const string MilliwattHours = "mWh";

        /// <summary>
        /// Defines the fixed nanoseconds value used by this component.
        /// </summary>
        public const string Nanoseconds = "ns";

        /// <summary>
        /// Defines the fixed percent value used by this component.
        /// </summary>
        public const string Percent = "%";

        /// <summary>
        /// Defines the fixed revolutions per minute value used by this component.
        /// </summary>
        public const string RevolutionsPerMinute = "RPM";

        /// <summary>
        /// Defines the fixed seconds value used by this component.
        /// </summary>
        public const string Seconds = "s";

        /// <summary>
        /// Defines the fixed siemens per centimeter value used by this component.
        /// </summary>
        public const string SiemensPerCentimeter = "µS/cm";

        /// <summary>
        /// Defines the fixed volt value used by this component.
        /// </summary>
        public const string Volt = "V";

        /// <summary>
        /// Defines the fixed watt value used by this component.
        /// </summary>
        public const string Watt = "W";

        /// <summary>
        /// Defines the fixed watt hours value used by this component.
        /// </summary>
        public const string WattHours = "Wh";

        /// <summary>
        /// Defines the fixed bytes value used by this component.
        /// </summary>
        public const string Bytes = "B";

        /// <summary>
        /// Defines the fixed kilobytes value used by this component.
        /// </summary>
        public const string Kilobytes = "kB";

        /// <summary>
        /// Defines the fixed megabytes value used by this component.
        /// </summary>
        public const string Megabytes = "MB";

        /// <summary>
        /// Defines the fixed gigabytes value used by this component.
        /// </summary>
        public const string Gigabytes = "GB";

        /// <summary>
        /// Defines the fixed terabytes value used by this component.
        /// </summary>
        public const string Terabytes = "TB";

        /// <summary>
        /// Denotes a quantity measured per second.
        /// </summary>
        public const string PerSecondSuffix = "/" + Seconds;

        /// <summary>
        /// Defines the fixed bytes per second value used by this component.
        /// </summary>
        public const string BytesPerSecond = Bytes + PerSecondSuffix;

        #endregion
    }
}
