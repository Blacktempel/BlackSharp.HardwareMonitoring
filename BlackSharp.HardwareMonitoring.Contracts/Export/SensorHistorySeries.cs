// SPDX-License-Identifier: MPL-2.0

namespace BlackSharp.HardwareMonitoring.Contracts.Export
{
    /// <summary>
    /// Groups the retained observations of one sensor by stable hardware and sensor identifiers.
    /// </summary>
    public sealed class SensorHistorySeries
    {
        #region Properties

        /// <summary>
        /// Gets or sets the identifier of the hardware that owns the sensor.
        /// </summary>
        public string HardwareID { get; init; } = string.Empty;

        /// <summary>
        /// Gets or sets the identifier of the sensor within its hardware.
        /// </summary>
        public string SensorID { get; init; } = string.Empty;

        /// <summary>
        /// Gets or sets the observations in chronological order.
        /// </summary>
        public SensorHistoryPoint[] Samples { get; init; } = Array.Empty<SensorHistoryPoint>();

        #endregion
    }
}
