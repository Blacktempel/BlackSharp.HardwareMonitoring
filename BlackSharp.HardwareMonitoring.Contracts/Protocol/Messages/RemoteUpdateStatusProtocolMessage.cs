// SPDX-License-Identifier: MPL-2.0

namespace BlackSharp.HardwareMonitoring.Contracts.Protocol.Messages
{
    /// <summary>
    /// Returns remote update status.
    /// </summary>
    public sealed class RemoteUpdateStatusProtocolMessage : HardwareMonitorProtocolMessage
    {
        #region Properties

        /// <inheritdoc/>
        public override HardwareMonitorProtocolMessageKind Kind => HardwareMonitorProtocolMessageKind.RemoteUpdateStatus;

        /// <summary>
        /// Gets or sets the remote update status.
        /// </summary>
        public RemoteUpdateStatus RemoteUpdateStatus { get; set; }

        #endregion
    }
}
