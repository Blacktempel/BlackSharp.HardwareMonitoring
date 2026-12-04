// SPDX-License-Identifier: MPL-2.0

namespace BlackSharp.HardwareMonitoring.Contracts.Protocol
{
    /// <summary>
    /// Retrieves CPU samples from the connected monitoring service process.
    /// </summary>
    public interface IHardwareMonitorProcessDiagnosticsClient
    {
        #region Public

        /// <summary>
        /// Requests the current CPU sample from the monitoring service process.
        /// </summary>
        /// <param name="cancellationToken">The token used to cancel the request.</param>
        /// <returns>The accumulated processor time, sample time and processor count.</returns>
        Task<HardwareMonitorProcessCpuSample> GetServiceProcessCpuSampleAsync(CancellationToken cancellationToken = default);

        #endregion
    }
}
