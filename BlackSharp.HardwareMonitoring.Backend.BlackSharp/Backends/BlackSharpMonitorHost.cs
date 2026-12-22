// SPDX-License-Identifier: MPL-2.0

using BlackSharp.Driver.Services.Linux;
using BlackSharp.Hardware.Reporting;
using HardwareMonitorEngine = BlackSharp.Hardware.HardwareMonitor;

namespace BlackSharp.HardwareMonitoring.Backend.BlackSharp.Backends
{
    /// <summary>
    /// Uses the local DKMS installer and the monitoring engine's report methods.
    /// </summary>
    internal sealed class BlackSharpMonitorHost : IBlackSharpMonitorHost
    {
        #region Public

        /// <inheritdoc/>
        public Task<LinuxDkmsInstallationResult> EnsureLinuxDriverInstalledAsync(CancellationToken cancellationToken)
        {
            return LinuxDkmsDriverInstaller.EnsureInstalledAsync(cancellationToken);
        }

        /// <inheritdoc/>
        public Task<string> ReadMonitorReportAsync(
            HardwareMonitorEngine monitor,
            HardwareReportOptions options,
            bool refresh,
            CancellationToken cancellationToken)
        {
            return refresh
                 ? monitor.RefreshAndGetReportAsync(options, cancellationToken)
                 : monitor.GetReportAsync          (options, cancellationToken);
        }

        #endregion
    }
}
