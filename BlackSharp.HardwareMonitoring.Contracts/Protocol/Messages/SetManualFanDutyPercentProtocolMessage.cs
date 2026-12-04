// SPDX-License-Identifier: MPL-2.0

namespace BlackSharp.HardwareMonitoring.Contracts.Protocol.Messages
{
    /// <summary>
    /// Requests a manual fan duty percentage.
    /// </summary>
    public sealed class SetManualFanDutyPercentProtocolMessage : FanControlProtocolMessage
    {
        #region Properties

        /// <inheritdoc/>
        public override HardwareMonitorProtocolMessageKind Kind => HardwareMonitorProtocolMessageKind.SetManualFanDutyPercent;

        /// <summary>
        /// Gets or sets the requested duty percentage.
        /// </summary>
        public int DutyPercent { get; set; }

        #endregion
    }
}
