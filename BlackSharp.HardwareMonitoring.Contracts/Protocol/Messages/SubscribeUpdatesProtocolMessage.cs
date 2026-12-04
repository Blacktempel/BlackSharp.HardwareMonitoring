// SPDX-License-Identifier: MPL-2.0

namespace BlackSharp.HardwareMonitoring.Contracts.Protocol.Messages
{
    /// <summary>
    /// Requests a hardware update subscription.
    /// </summary>
    public sealed class SubscribeUpdatesProtocolMessage : SubscriptionProtocolMessage
    {
        #region Properties

        /// <inheritdoc/>
        public override HardwareMonitorProtocolMessageKind Kind => HardwareMonitorProtocolMessageKind.SubscribeUpdates;

        #endregion
    }
}
