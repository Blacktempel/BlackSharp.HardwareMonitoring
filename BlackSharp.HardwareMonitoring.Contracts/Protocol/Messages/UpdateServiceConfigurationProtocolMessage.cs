// SPDX-License-Identifier: MPL-2.0

namespace BlackSharp.HardwareMonitoring.Contracts.Protocol.Messages
{
    /// <summary>
    /// Changes the service configuration.
    /// </summary>
    public sealed class UpdateServiceConfigurationProtocolMessage : HardwareMonitorProtocolMessage
    {
        #region Properties

        /// <inheritdoc/>
        public override HardwareMonitorProtocolMessageKind Kind => HardwareMonitorProtocolMessageKind.UpdateServiceConfiguration;

        /// <summary>
        /// Gets or sets the service configuration.
        /// </summary>
        public HardwareMonitorServiceConfiguration ServiceConfiguration { get; set; }

        #endregion
    }
}
