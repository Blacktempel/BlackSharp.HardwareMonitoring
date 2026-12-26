// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitoring.Contracts.Configuration;

namespace BlackSharp.HardwareMonitoring.Contracts.Protocol
{
    /// <summary>
    /// Defines the contract for hardware monitor client operations.
    /// </summary>
    public interface IHardwareMonitorClient : IDisposable
    {
        #region Properties

        /// <summary>
        /// Gets the current snapshot.
        /// </summary>
        HardwareMonitorSnapshot CurrentSnapshot { get; }

        /// <summary>
        /// Gets or sets the hardware options.
        /// </summary>
        HardwareMonitorHardwareOptions HardwareOptions { get; set; }

        /// <summary>
        /// Gets or sets the include hidden sensors.
        /// </summary>
        bool IncludeHiddenSensors { get; set; }

        #endregion

        #region Public

        /// <summary>
        /// Discovers hardware async.
        /// </summary>
        /// <param name="cancellationToken">A token that signals when the operation should be canceled.</param>
        /// <returns>The value produced by discover hardware async.</returns>
        Task<HardwareMonitorSnapshot> DiscoverHardwareAsync(CancellationToken cancellationToken);

        /// <summary>
        /// Retrieves hardware report async.
        /// </summary>
        /// <param name="reportKind">The report kind used by the operation.</param>
        /// <param name="cancellationToken">A token that signals when the operation should be canceled.</param>
        /// <returns>The requested hardware report async.</returns>
        Task<HardwareMonitorReportResult> GetHardwareReportAsync(HardwareMonitorReportKind reportKind, CancellationToken cancellationToken);

        /// <summary>
        /// Collects a report for the selected hardware categories.
        /// </summary>
        /// <param name="options">The report scope and identity settings.</param>
        /// <param name="cancellationToken">Cancels report collection.</param>
        /// <returns>The report with its matching snapshot.</returns>
        Task<HardwareMonitorReportResult> GetHardwareReportAsync(HardwareMonitorReportOptions options, CancellationToken cancellationToken);

        /// <summary>
        /// Retrieves raw ACPI tables from the machine running the monitoring service.
        /// </summary>
        /// <param name="cancellationToken">A token used to cancel the read.</param>
        /// <returns>The tables and any reported read issues.</returns>
        Task<ACPITableSnapshot> GetACPITablesAsync(CancellationToken cancellationToken);

        /// <summary>
        /// Refreshes hardware async.
        /// </summary>
        /// <param name="cancellationToken">A token that signals when the operation should be canceled.</param>
        /// <returns>The value produced by refresh hardware async.</returns>
        Task<HardwareMonitorSnapshot> RefreshHardwareAsync(CancellationToken cancellationToken);

        /// <summary>
        /// Attempts to set automatic fan control async.
        /// </summary>
        /// <param name="hardwareID">The hardware identifier.</param>
        /// <param name="controlID">The control identifier.</param>
        /// <param name="cancellationToken">A token that signals when the operation should be canceled.</param>
        /// <returns>The value produced by try set automatic fan control async.</returns>
        Task<HardwareMonitorCommandResult> TrySetAutomaticFanControlAsync(
            string hardwareID,
            string controlID,
            CancellationToken cancellationToken);

        /// <summary>
        /// Attempts to set manual fan duty percent async.
        /// </summary>
        /// <param name="hardwareID">The hardware identifier.</param>
        /// <param name="controlID">The control identifier.</param>
        /// <param name="dutyPercent">The duty percent used by the operation.</param>
        /// <param name="cancellationToken">A token that signals when the operation should be canceled.</param>
        /// <returns>The value produced by try set manual fan duty percent async.</returns>
        Task<HardwareMonitorCommandResult> TrySetManualFanDutyPercentAsync(
            string hardwareID,
            string controlID,
            int dutyPercent,
            CancellationToken cancellationToken);

        #endregion
    }
}
