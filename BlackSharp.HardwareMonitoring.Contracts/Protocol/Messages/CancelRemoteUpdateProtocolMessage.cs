// SPDX-License-Identifier: MPL-2.0

namespace BlackSharp.HardwareMonitoring.Contracts.Protocol.Messages
{
    /// <summary>
    /// Requests cancellation of a remote update.
    /// </summary>
    public sealed class CancelRemoteUpdateProtocolMessage : RemoteUpdateRequestProtocolMessage
    {
        #region Properties

        /// <inheritdoc/>
        public override HardwareMonitorProtocolMessageKind Kind => HardwareMonitorProtocolMessageKind.CancelRemoteUpdate;

        #endregion
    }
}
