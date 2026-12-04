// SPDX-License-Identifier: MPL-2.0

namespace BlackSharp.HardwareMonitoring.Contracts.Protocol.Messages
{
    /// <summary>
    /// Removes a sensor warning rule.
    /// </summary>
    public sealed class RemoveSensorWarningRuleProtocolMessage : HardwareMonitorProtocolMessage
    {
        #region Properties

        /// <inheritdoc/>
        public override HardwareMonitorProtocolMessageKind Kind => HardwareMonitorProtocolMessageKind.RemoveSensorWarningRule;

        /// <summary>
        /// Gets or sets the rule identifier to remove.
        /// </summary>
        public string SensorWarningRuleIDToRemove { get; set; } = string.Empty;

        #endregion
    }
}
