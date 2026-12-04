// SPDX-License-Identifier: MPL-2.0

namespace BlackSharp.HardwareMonitoring.DataAccess.Models
{
    /// <summary>
    /// Represents one timestamped sensor observation in persistent history.
    /// </summary>
    public readonly struct RecordedSensorSample
    {
        #region Constructor

        /// <summary>
        /// Initializes a timestamped observation for a sensor.
        /// </summary>
        /// <param name="hardwareID">The owning hardware identifier.</param>
        /// <param name="sensorID">The sensor identifier.</param>
        /// <param name="timestampUtc">The UTC observation time.</param>
        /// <param name="value">The measured value, if available.</param>
        public RecordedSensorSample(string hardwareID, string sensorID, DateTime timestampUtc, double? value)
        {
            HardwareID   = hardwareID ?? throw new ArgumentNullException(nameof(hardwareID));
            SensorID     = sensorID   ?? throw new ArgumentNullException(nameof(sensorID));
            TimestampUtc = timestampUtc;
            Value        = value;
        }

        #endregion

        #region Properties

        /// <summary>
        /// Gets the owning hardware identifier.
        /// </summary>
        public string HardwareID { get; }

        /// <summary>
        /// Gets the sensor identifier.
        /// </summary>
        public string SensorID { get; }

        /// <summary>
        /// Gets the UTC observation time.
        /// </summary>
        public DateTime TimestampUtc { get; }

        /// <summary>
        /// Gets the measured value, if available.
        /// </summary>
        public double? Value { get; }

        #endregion
    }
}
