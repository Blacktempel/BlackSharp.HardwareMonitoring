// SPDX-License-Identifier: MPL-2.0

namespace BlackSharp.HardwareMonitoring.Contracts.Protocol.Messages
{
    /// <summary>
    /// Requests a CPU sample from the monitoring service process.
    /// </summary>
    public sealed class GetServiceProcessCpuSampleProtocolMessage : HardwareMonitorProtocolMessage
    {
        #region Properties

        /// <inheritdoc/>
        public override HardwareMonitorProtocolMessageKind Kind => HardwareMonitorProtocolMessageKind.GetServiceProcessCpuSample;

        #endregion
    }
}
