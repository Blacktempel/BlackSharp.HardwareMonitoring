// SPDX-License-Identifier: MPL-2.0

namespace BlackSharp.HardwareMonitoring.Contracts.Protocol.Messages
{
    /// <summary>
    /// Carries a hardware-update delivery configuration.
    /// </summary>
    public abstract class SubscriptionProtocolMessage : HardwareMonitorProtocolMessage
    {
        #region Properties

        /// <summary>
        /// Gets or sets the requested delivery interval.
        /// </summary>
        public TimeSpan? DeliveryInterval { get; set; }

        /// <summary>
        /// Gets or sets the update transmission mode.
        /// </summary>
        public HardwareMonitorUpdateMode UpdateMode { get; set; } = HardwareMonitorUpdateMode.Delta;

        #endregion
    }
}
