// SPDX-License-Identifier: MPL-2.0

namespace BlackSharp.HardwareMonitoring.Contracts.Protocol.Messages
{
    /// <summary>
    /// Returns the service capabilities after a successful handshake.
    /// </summary>
    public sealed class HelloResultProtocolMessage : HardwareMonitorProtocolMessage
    {
        #region Properties

        /// <inheritdoc/>
        public override HardwareMonitorProtocolMessageKind Kind => HardwareMonitorProtocolMessageKind.HelloResult;

        /// <summary>
        /// Gets or sets the advertised service capabilities.
        /// </summary>
        public HardwareMonitorProtocolCapabilities Capabilities { get; set; }

        #endregion
    }
}
