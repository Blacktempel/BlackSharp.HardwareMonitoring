// SPDX-License-Identifier: MPL-2.0

namespace BlackSharp.HardwareMonitoring.Contracts.Protocol.Messages
{
    /// <summary>
    /// Changes service credentials.
    /// </summary>
    public sealed class UpdateCredentialsProtocolMessage : HardwareMonitorProtocolMessage
    {
        #region Properties

        /// <inheritdoc/>
        public override HardwareMonitorProtocolMessageKind Kind => HardwareMonitorProtocolMessageKind.UpdateCredentials;

        /// <summary>
        /// Gets or sets credential updates.
        /// </summary>
        public IReadOnlyList<HardwareMonitorCredentialUpdate> CredentialUpdates { get; set; }

        #endregion
    }
}
