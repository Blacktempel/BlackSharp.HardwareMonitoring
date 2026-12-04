// SPDX-License-Identifier: MPL-2.0

namespace BlackSharp.HardwareMonitoring.Contracts.Reporting
{
    /// <summary>
    /// Provides the hardware monitor client timing diagnostics implementation used by the hardware monitoring system.
    /// </summary>
    public sealed class HardwareMonitorClientTimingDiagnostics
    {
        #region Properties

        /// <summary>
        /// Gets or sets the last connect duration milliseconds.
        /// </summary>
        public long? LastConnectDurationMilliseconds { get; set; }

        /// <summary>
        /// Gets or sets the last ensure connected duration milliseconds.
        /// </summary>
        public long? LastEnsureConnectedDurationMilliseconds { get; set; }

        /// <summary>
        /// Gets or sets the last hello round trip duration milliseconds.
        /// </summary>
        public long? LastHelloRoundTripDurationMilliseconds { get; set; }

        /// <summary>
        /// Gets or sets the last local service initial probe duration milliseconds.
        /// </summary>
        public long? LastLocalServiceInitialProbeDurationMilliseconds { get; set; }

        /// <summary>
        /// Gets or sets the last local service probe attempt count.
        /// </summary>
        public int LastLocalServiceProbeAttemptCount { get; set; }

        /// <summary>
        /// Gets or sets the last local service probe connect timeout milliseconds.
        /// </summary>
        public long? LastLocalServiceProbeConnectTimeoutMilliseconds { get; set; }

        /// <summary>
        /// Gets or sets the last local service process start duration milliseconds.
        /// </summary>
        public long? LastLocalServiceProcessStartDurationMilliseconds { get; set; }

        /// <summary>
        /// Gets or sets the last local service reachable wait duration milliseconds.
        /// </summary>
        public long? LastLocalServiceReachableWaitDurationMilliseconds { get; set; }

        /// <summary>
        /// Gets or sets the last local service startup duration milliseconds.
        /// </summary>
        public long? LastLocalServiceStartupDurationMilliseconds { get; set; }

        /// <summary>
        /// Gets or sets the last protocol deserialization duration milliseconds.
        /// </summary>
        public long? LastProtocolDeserializationDurationMilliseconds { get; set; }

        /// <summary>
        /// Gets or sets the last protocol read message size bytes.
        /// </summary>
        public long? LastProtocolReadMessageSizeBytes { get; set; }

        /// <summary>
        /// Gets or sets the last protocol serialization duration milliseconds.
        /// </summary>
        public long? LastProtocolSerializationDurationMilliseconds { get; set; }

        /// <summary>
        /// Gets or sets the last protocol write message size bytes.
        /// </summary>
        public long? LastProtocolWriteMessageSizeBytes { get; set; }

        /// <summary>
        /// Gets or sets the last request kind.
        /// </summary>
        public string LastRequestKind { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the last request round trip duration milliseconds.
        /// </summary>
        public long? LastRequestRoundTripDurationMilliseconds { get; set; }

        /// <summary>
        /// Gets or sets the last request write duration milliseconds.
        /// </summary>
        public long? LastRequestWriteDurationMilliseconds { get; set; }

        /// <summary>
        /// Gets or sets the last response read duration milliseconds.
        /// </summary>
        public long? LastResponseReadDurationMilliseconds { get; set; }

        /// <summary>
        /// Gets or sets the last snapshot apply duration milliseconds.
        /// </summary>
        public long? LastSnapshotApplyDurationMilliseconds { get; set; }

        /// <summary>
        /// Gets or sets the last tcp connect timeout milliseconds.
        /// </summary>
        public long? LastTcpConnectTimeoutMilliseconds { get; set; }

        /// <summary>
        /// Gets or sets the last tcp connect duration milliseconds.
        /// </summary>
        public long? LastTcpConnectDurationMilliseconds { get; set; }

        #endregion
    }
}
