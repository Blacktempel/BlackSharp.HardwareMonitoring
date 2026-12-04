// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitoring.Contracts.Export;

namespace BlackSharp.HardwareMonitoring.Contracts.Protocol.Messages
{
    /// <summary>
    /// Returns recorded sensor observations.
    /// </summary>
    public sealed class RecordedSensorHistoryProtocolMessage : HardwareMonitorProtocolMessage
    {
        #region Properties

        /// <inheritdoc/>
        public override HardwareMonitorProtocolMessageKind Kind => HardwareMonitorProtocolMessageKind.RecordedSensorHistory;

        /// <summary>
        /// Gets or sets the recorded observations.
        /// </summary>
        public SensorHistoryPoint[] RecordedHistory { get; set; }

        #endregion
    }
}
