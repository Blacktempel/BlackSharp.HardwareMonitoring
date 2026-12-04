// SPDX-License-Identifier: MPL-2.0

namespace BlackSharp.HardwareMonitoring.Contracts.Protocol.Messages
{
    /// <summary>
    /// Reports a protocol error.
    /// </summary>
    public sealed class ErrorProtocolMessage : HardwareMonitorProtocolMessage
    {
        #region Properties

        /// <inheritdoc/>
        public override HardwareMonitorProtocolMessageKind Kind => HardwareMonitorProtocolMessageKind.Error;

        /// <summary>
        /// Gets or sets the error description.
        /// </summary>
        public string ErrorMessage { get; set; } = string.Empty;

        #endregion
    }
}
