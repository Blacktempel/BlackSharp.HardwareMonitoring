// SPDX-License-Identifier: MPL-2.0

namespace BlackSharp.HardwareMonitoring.Contracts.Export
{
    /// <summary>
    /// Stores one observed sensor value; a missing value separates disconnected parts of a graph.
    /// </summary>
    public sealed class SensorHistoryPoint
    {
        #region Properties

        /// <summary>
        /// Gets or sets the time at which the client observed the value, in UTC.
        /// </summary>
        public DateTime TimestampUtc { get; init; }

        /// <summary>
        /// Gets or sets the unconverted sensor value, or <see langword="null"/> for a gap.
        /// </summary>
        public double? Value { get; init; }

        #endregion
    }
}
