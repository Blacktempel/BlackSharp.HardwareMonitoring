// SPDX-License-Identifier: MPL-2.0

namespace BlackSharp.HardwareMonitoring.Contracts.Protocol.Messages
{
    /// <summary>
    /// Requests a hardware report.
    /// </summary>
    public sealed class GetHardwareReportProtocolMessage : HardwareMonitorProtocolMessage
    {
        #region Properties

        /// <inheritdoc/>
        public override HardwareMonitorProtocolMessageKind Kind => HardwareMonitorProtocolMessageKind.GetHardwareReport;

        /// <summary>
        /// Gets or sets the requested report kind.
        /// </summary>
        public HardwareMonitorReportKind ReportKind { get; set; } = HardwareMonitorReportKind.Standard;

        /// <summary>
        /// Gets or sets the requested report scope.
        /// </summary>
        public HardwareMonitorReportOptions Options { get; set; }

        #endregion
    }
}
