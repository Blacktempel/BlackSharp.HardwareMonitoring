// SPDX-License-Identifier: MPL-2.0

namespace BlackSharp.HardwareMonitoring.Contracts.Protocol.Messages
{
    /// <summary>
    /// Starts a remote update.
    /// </summary>
    public sealed class StartRemoteUpdateProtocolMessage : RemoteUpdateRequestProtocolMessage
    {
        #region Properties

        /// <inheritdoc/>
        public override HardwareMonitorProtocolMessageKind Kind => HardwareMonitorProtocolMessageKind.StartRemoteUpdate;

        #endregion
    }
}
