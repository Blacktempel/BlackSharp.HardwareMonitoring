// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitoring.Contracts.Configuration;

namespace BlackSharp.HardwareMonitoring.Contracts.Protocol.Messages
{
    /// <summary>
    /// Creates or updates a sensor warning rule.
    /// </summary>
    public sealed class UpsertSensorWarningRuleProtocolMessage : HardwareMonitorProtocolMessage
    {
        #region Properties

        /// <inheritdoc/>
        public override HardwareMonitorProtocolMessageKind Kind => HardwareMonitorProtocolMessageKind.UpsertSensorWarningRule;

        /// <summary>
        /// Gets or sets the rule to save.
        /// </summary>
        public SensorWarningRule SensorWarningRule { get; set; }

        #endregion
    }
}
