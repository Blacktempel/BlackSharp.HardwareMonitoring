// SPDX-License-Identifier: MPL-2.0

namespace BlackSharp.HardwareMonitoring.Contracts.Protocol.Messages
{
    /// <summary>
    /// Changes service configuration and credentials together.
    /// </summary>
    public sealed class UpdateServiceConfigurationAndCredentialsProtocolMessage : HardwareMonitorProtocolMessage
    {
        #region Properties

        /// <inheritdoc/>
        public override HardwareMonitorProtocolMessageKind Kind => HardwareMonitorProtocolMessageKind.UpdateServiceConfigurationAndCredentials;

        /// <summary>
        /// Gets or sets the service configuration.
        /// </summary>
        public HardwareMonitorServiceConfiguration ServiceConfiguration { get; set; }

        /// <summary>
        /// Gets or sets credential updates.
        /// </summary>
        public IReadOnlyList<HardwareMonitorCredentialUpdate> CredentialUpdates { get; set; }

        #endregion
    }
}
