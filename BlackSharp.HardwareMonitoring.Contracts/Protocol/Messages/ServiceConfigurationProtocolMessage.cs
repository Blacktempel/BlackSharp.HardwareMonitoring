// SPDX-License-Identifier: MPL-2.0

namespace BlackSharp.HardwareMonitoring.Contracts.Protocol.Messages
{
    /// <summary>
    /// Returns service configuration and credentials.
    /// </summary>
    public sealed class ServiceConfigurationProtocolMessage : HardwareMonitorProtocolMessage
    {
        #region Properties

        /// <inheritdoc/>
        public override HardwareMonitorProtocolMessageKind Kind => HardwareMonitorProtocolMessageKind.ServiceConfiguration;

        /// <summary>
        /// Gets or sets the service configuration.
        /// </summary>
        public HardwareMonitorServiceConfiguration ServiceConfiguration { get; set; }

        /// <summary>
        /// Gets or sets credential metadata.
        /// </summary>
        public IReadOnlyList<HardwareMonitorCredentialInfo> CredentialInfos { get; set; }

        #endregion
    }
}
