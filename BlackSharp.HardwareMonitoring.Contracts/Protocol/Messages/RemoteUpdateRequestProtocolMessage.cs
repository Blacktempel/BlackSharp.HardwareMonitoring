// SPDX-License-Identifier: MPL-2.0

namespace BlackSharp.HardwareMonitoring.Contracts.Protocol.Messages
{
    /// <summary>
    /// Carries a remote update request.
    /// </summary>
    public abstract class RemoteUpdateRequestProtocolMessage : HardwareMonitorProtocolMessage
    {
        #region Properties

        /// <summary>
        /// Gets or sets the remote update request.
        /// </summary>
        public RemoteUpdateRequest RemoteUpdateRequest { get; set; }

        #endregion
    }
}
