// SPDX-License-Identifier: MPL-2.0

namespace BlackSharp.HardwareMonitoring.Contracts.Protocol.Messages
{
    /// <summary>
    /// Requests recorded sensor observations.
    /// </summary>
    public sealed class GetRecordedSensorHistoryProtocolMessage : HardwareMonitorProtocolMessage
    {
        #region Properties

        /// <inheritdoc/>
        public override HardwareMonitorProtocolMessageKind Kind => HardwareMonitorProtocolMessageKind.GetRecordedSensorHistory;

        /// <summary>
        /// Gets or sets the hardware identifier.
        /// </summary>
        public string HardwareID { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the sensor identifier.
        /// </summary>
        public string SensorID { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the inclusive UTC start of the query.
        /// </summary>
        public DateTime HistoryStartUtc { get; set; }

        /// <summary>
        /// Gets or sets the inclusive UTC end of the query.
        /// </summary>
        public DateTime HistoryEndUtc { get; set; }

        /// <summary>
        /// Gets or sets the maximum observation count.
        /// </summary>
        public int HistoryMaximumSamples { get; set; }

        #endregion
    }
}
