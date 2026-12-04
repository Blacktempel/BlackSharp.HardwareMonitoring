// SPDX-License-Identifier: MPL-2.0

namespace BlackSharp.HardwareMonitoring.Contracts.Protocol.Messages
{
    /// <summary>
    /// Requests automatic fan control.
    /// </summary>
    public sealed class SetAutomaticFanControlProtocolMessage : FanControlProtocolMessage
    {
        #region Properties

        /// <inheritdoc/>
        public override HardwareMonitorProtocolMessageKind Kind => HardwareMonitorProtocolMessageKind.SetAutomaticFanControl;

        #endregion
    }
}
