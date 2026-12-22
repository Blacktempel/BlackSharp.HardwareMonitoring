// SPDX-License-Identifier: MPL-2.0

using BlackSharp.Driver.Services.Linux;
using BlackSharp.Hardware.Reporting;
using HardwareMonitorEngine = BlackSharp.Hardware.HardwareMonitor;

namespace BlackSharp.HardwareMonitoring.Backend.BlackSharp.Backends
{
    /// <summary>
    /// Provides the backend's host operations for Linux driver availability and hardware reports.
    /// </summary>
    internal interface IBlackSharpMonitorHost
    {
        #region Public

        /// <summary>
        /// Checks the Linux driver installation and installs the driver if needed.
        /// </summary>
        /// <param name="cancellationToken">Cancels the installation check.</param>
        /// <returns>A task that provides the installation result.</returns>
        Task<LinuxDkmsInstallationResult> EnsureLinuxDriverInstalledAsync(CancellationToken cancellationToken);

        /// <summary>
        /// Obtains a hardware report from an open monitoring engine.
        /// </summary>
        /// <param name="monitor">The engine that provides the hardware report.</param>
        /// <param name="options">The diagnostics to include in the report.</param>
        /// <param name="refresh">Whether to refresh hardware for the report.</param>
        /// <param name="cancellationToken">Cancels report generation.</param>
        /// <returns>A task that provides the generated report text.</returns>
        Task<string> ReadMonitorReportAsync(
            HardwareMonitorEngine monitor,
            HardwareReportOptions options,
            bool refresh,
            CancellationToken cancellationToken);

        #endregion
    }
}
