// SPDX-License-Identifier: MPL-2.0

namespace BlackSharp.HardwareMonitoring.Contracts.Protocol
{
    /// <summary>
    /// Contains the process CPU counters used to measure service utilization.
    /// </summary>
    public sealed class HardwareMonitorProcessCpuSample
    {
        #region Properties

        /// <summary>
        /// Gets the cumulative processor time of the service process in <see cref="TimeSpan"/> ticks.
        /// </summary>
        public long TotalProcessorTimeTicks { get; init; }

        /// <summary>
        /// Gets the time since the service sampling clock started in <see cref="TimeSpan"/> ticks.
        /// </summary>
        public long ElapsedTimeTicks { get; init; }

        /// <summary>
        /// Gets the number of logical processors reported to the service process.
        /// </summary>
        public int ProcessorCount { get; init; }

        #endregion
    }
}
