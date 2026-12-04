// SPDX-License-Identifier: MPL-2.0

namespace BlackSharp.HardwareMonitoring.Contracts.Protocol.Messages
{
    /// <summary>
    /// Changes hardware monitoring options.
    /// </summary>
    public sealed class UpdateHardwareMonitoringProtocolMessage : HardwareMonitorProtocolMessage
    {
        #region Properties

        /// <inheritdoc/>
        public override HardwareMonitorProtocolMessageKind Kind => HardwareMonitorProtocolMessageKind.UpdateHardwareMonitoring;

        /// <summary>
        /// Gets or sets the hardware monitoring options.
        /// </summary>
        public HardwareMonitorSubscriptionOptions SubscriptionOptions { get; set; }

        #endregion
    }
}
