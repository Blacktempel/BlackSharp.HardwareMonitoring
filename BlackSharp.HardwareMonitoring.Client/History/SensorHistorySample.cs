// SPDX-License-Identifier: MPL-2.0

namespace BlackSharp.HardwareMonitoring.Client.History
{
    /// <summary>
    /// Represents one sensor value at the time a client observed an update.
    /// </summary>
    public readonly struct SensorHistorySample
    {
        #region Constructor

        /// <summary>
        /// Initializes a timestamped value. A <see cref="double.NaN"/> value marks a gap.
        /// </summary>
        /// <param name="timestampUtc">The client observation time in UTC.</param>
        /// <param name="value">The observed value, or a gap marker.</param>
        public SensorHistorySample(DateTime timestampUtc, double value)
        {
            TimestampUtc = timestampUtc;
            Value        = value;
        }

        #endregion

        #region Properties

        /// <summary>
        /// Gets the client observation time in UTC.
        /// </summary>
        public DateTime TimestampUtc { get; }

        /// <summary>
        /// Gets the raw sensor value, or <see cref="double.NaN"/> for a gap.
        /// </summary>
        public double Value { get; }

        #endregion
    }
}
