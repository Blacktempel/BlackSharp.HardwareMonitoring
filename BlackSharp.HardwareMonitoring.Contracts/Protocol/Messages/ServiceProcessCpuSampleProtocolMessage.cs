// SPDX-License-Identifier: MPL-2.0

namespace BlackSharp.HardwareMonitoring.Contracts.Protocol.Messages
{
    /// <summary>
    /// Returns the requested CPU sample from the monitoring service process.
    /// </summary>
    public sealed class ServiceProcessCpuSampleProtocolMessage : HardwareMonitorProtocolMessage
    {
        #region Properties

        /// <inheritdoc/>
        public override HardwareMonitorProtocolMessageKind Kind => HardwareMonitorProtocolMessageKind.ServiceProcessCpuSample;

        /// <summary>
        /// Gets or sets the service process CPU sample.
        /// </summary>
        public HardwareMonitorProcessCpuSample Sample { get; set; }

        #endregion
    }
}
