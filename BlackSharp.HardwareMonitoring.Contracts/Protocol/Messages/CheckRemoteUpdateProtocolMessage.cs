// SPDX-License-Identifier: MPL-2.0

namespace BlackSharp.HardwareMonitoring.Contracts.Protocol.Messages
{
    /// <summary>
    /// Checks for a remote update.
    /// </summary>
    public sealed class CheckRemoteUpdateProtocolMessage : RemoteUpdateRequestProtocolMessage
    {
        #region Properties

        /// <inheritdoc/>
        public override HardwareMonitorProtocolMessageKind Kind => HardwareMonitorProtocolMessageKind.CheckRemoteUpdate;

        #endregion
    }
}
