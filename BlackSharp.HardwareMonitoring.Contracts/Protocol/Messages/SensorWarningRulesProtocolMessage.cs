// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitoring.Contracts.Configuration;

namespace BlackSharp.HardwareMonitoring.Contracts.Protocol.Messages
{
    /// <summary>
    /// Returns service warning rules and active identifiers.
    /// </summary>
    public sealed class SensorWarningRulesProtocolMessage : HardwareMonitorProtocolMessage
    {
        #region Properties

        /// <inheritdoc/>
        public override HardwareMonitorProtocolMessageKind Kind => HardwareMonitorProtocolMessageKind.SensorWarningRules;

        /// <summary>
        /// Gets or sets service warning rules.
        /// </summary>
        public IReadOnlyList<SensorWarningRule> SensorWarningRules { get; set; }

        /// <summary>
        /// Gets or sets active warning rule identifiers.
        /// </summary>
        public IReadOnlyList<string> ActiveSensorWarningRuleIDs { get; set; }

        #endregion
    }
}
