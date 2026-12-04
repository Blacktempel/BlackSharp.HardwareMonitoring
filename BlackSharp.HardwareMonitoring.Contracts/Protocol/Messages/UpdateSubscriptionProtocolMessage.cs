// SPDX-License-Identifier: MPL-2.0

namespace BlackSharp.HardwareMonitoring.Contracts.Protocol.Messages
{
    /// <summary>
    /// Changes a hardware update subscription.
    /// </summary>
    public sealed class UpdateSubscriptionProtocolMessage : SubscriptionProtocolMessage
    {
        #region Properties

        /// <inheritdoc/>
        public override HardwareMonitorProtocolMessageKind Kind => HardwareMonitorProtocolMessageKind.UpdateSubscription;

        #endregion
    }
}
