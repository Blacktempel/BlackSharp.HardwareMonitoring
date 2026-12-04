// SPDX-License-Identifier: MPL-2.0

namespace BlackSharp.HardwareMonitoring.Contracts.Reporting
{
    /// <summary>
    /// Provides the hardware monitor service timing diagnostics implementation used by the hardware monitoring system.
    /// </summary>
    public sealed class HardwareMonitorServiceTimingDiagnostics
    {
        #region Properties

        /// <summary>
        /// Gets or sets the last create monitor builder duration milliseconds.
        /// </summary>
        public long? LastCreateMonitorBuilderDurationMilliseconds { get; set; }

        /// <summary>
        /// Gets or sets the last discover hardware duration milliseconds.
        /// </summary>
        public long? LastDiscoverHardwareDurationMilliseconds { get; set; }

        /// <summary>
        /// Gets or sets the last get hardware report duration milliseconds.
        /// </summary>
        public long? LastGetHardwareReportDurationMilliseconds { get; set; }

        /// <summary>
        /// Gets or sets the last monitor open duration milliseconds.
        /// </summary>
        public long? LastMonitorOpenDurationMilliseconds { get; set; }

        /// <summary>
        /// Gets or sets the last monitor refresh duration milliseconds.
        /// </summary>
        public long? LastMonitorRefreshDurationMilliseconds { get; set; }

        /// <summary>
        /// Gets or sets the last previous monitor dispose duration milliseconds.
        /// </summary>
        public long? LastPreviousMonitorDisposeDurationMilliseconds { get; set; }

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
        /// Gets or sets the last refresh hardware duration milliseconds.
        /// </summary>
        public long? LastRefreshHardwareDurationMilliseconds { get; set; }

        /// <summary>
        /// Gets or sets the last report build duration milliseconds.
        /// </summary>
        public long? LastReportBuildDurationMilliseconds { get; set; }

        /// <summary>
        /// Gets or sets the last snapshot mapping duration milliseconds.
        /// </summary>
        public long? LastSnapshotMappingDurationMilliseconds { get; set; }

        /// <summary>
        /// Gets or sets the delta update count.
        /// </summary>
        public long DeltaUpdateCount { get; set; }

        /// <summary>
        /// Gets or sets the full snapshot update count.
        /// </summary>
        public long FullSnapshotUpdateCount { get; set; }

        /// <summary>
        /// Gets or sets the last full snapshot reason.
        /// </summary>
        public string LastFullSnapshotReason { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the managed heap size bytes.
        /// </summary>
        public long ManagedHeapSizeBytes { get; set; }

        /// <summary>
        /// Gets or sets the managed fragmented bytes.
        /// </summary>
        public long ManagedFragmentedBytes { get; set; }

        /// <summary>
        /// Gets or sets the total allocated bytes.
        /// </summary>
        public long TotalAllocatedBytes { get; set; }

        /// <summary>
        /// Gets or sets the generation 0 collection count.
        /// </summary>
        public int Generation0CollectionCount { get; set; }

        /// <summary>
        /// Gets or sets the generation 1 collection count.
        /// </summary>
        public int Generation1CollectionCount { get; set; }

        /// <summary>
        /// Gets or sets the generation 2 collection count.
        /// </summary>
        public int Generation2CollectionCount { get; set; }

        #endregion
    }
}
