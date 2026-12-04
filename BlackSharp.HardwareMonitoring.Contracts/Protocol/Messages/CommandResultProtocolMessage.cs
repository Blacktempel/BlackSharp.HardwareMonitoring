// SPDX-License-Identifier: MPL-2.0

namespace BlackSharp.HardwareMonitoring.Contracts.Protocol.Messages
{
    /// <summary>
    /// Returns the outcome of a service command.
    /// </summary>
    public sealed class CommandResultProtocolMessage : HardwareMonitorProtocolMessage
    {
        #region Properties

        /// <inheritdoc/>
        public override HardwareMonitorProtocolMessageKind Kind => HardwareMonitorProtocolMessageKind.CommandResult;

        /// <summary>
        /// Gets or sets the command result.
        /// </summary>
        public HardwareMonitorCommandResult Result { get; set; }

        #endregion
    }
}
