// SPDX-License-Identifier: MPL-2.0

namespace BlackSharp.HardwareMonitoring.Contracts.Protocol.Messages
{
    /// <summary>
    /// Changes the service polling interval.
    /// </summary>
    public sealed class SetServiceUpdateIntervalProtocolMessage : HardwareMonitorProtocolMessage
    {
        #region Properties

        /// <inheritdoc/>
        public override HardwareMonitorProtocolMessageKind Kind => HardwareMonitorProtocolMessageKind.SetServiceUpdateInterval;

        /// <summary>
        /// Gets or sets the requested service polling interval.
        /// </summary>
        public TimeSpan? ServiceUpdateInterval { get; set; }

        #endregion
    }
}
