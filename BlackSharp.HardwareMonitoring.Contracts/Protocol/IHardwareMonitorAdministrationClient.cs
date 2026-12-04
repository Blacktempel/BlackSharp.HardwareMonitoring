// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitoring.Contracts.Configuration;

namespace BlackSharp.HardwareMonitoring.Contracts.Protocol
{
    /// <summary>
    /// Defines the contract for hardware monitor administration client operations.
    /// </summary>
    public interface IHardwareMonitorAdministrationClient : IAuthorizedHardwareMonitorClient
    {
        #region Public

        /// <summary>
        /// Retrieves service configuration async.
        /// </summary>
        /// <param name="cancellationToken">A token that signals when the operation should be canceled.</param>
        /// <returns>The requested service configuration async.</returns>
        Task<HardwareMonitorServiceConfigurationResult> GetServiceConfigurationAsync(CancellationToken cancellationToken);

        /// <summary>
        /// Updates service update interval async.
        /// </summary>
        /// <param name="interval">The interval used by the operation.</param>
        /// <param name="cancellationToken">A token that signals when the operation should be canceled.</param>
        /// <returns>The value produced by set service update interval async.</returns>
        Task SetServiceUpdateIntervalAsync(TimeSpan interval, CancellationToken cancellationToken);

        /// <summary>
        /// Updates the hardware-category update interval overrides asynchronously.
        /// </summary>
        /// <param name="intervals">The category interval overrides to apply.</param>
        /// <param name="cancellationToken">A token that signals when the operation should be canceled.</param>
        /// <returns>A task that represents the update operation.</returns>
        Task SetHardwareCategoryUpdateIntervalsAsync(
            HardwareCategoryUpdateIntervals intervals,
            CancellationToken cancellationToken);

        /// <summary>
        /// Updates hardware monitoring async.
        /// </summary>
        /// <param name="options">The options that control the operation.</param>
        /// <param name="cancellationToken">A token that signals when the operation should be canceled.</param>
        /// <returns>The value produced by update hardware monitoring async.</returns>
        Task UpdateHardwareMonitoringAsync(HardwareMonitorSubscriptionOptions options, CancellationToken cancellationToken);

        /// <summary>
        /// Updates service configuration async.
        /// </summary>
        /// <param name="configuration">The configuration used by the operation.</param>
        /// <param name="cancellationToken">A token that signals when the operation should be canceled.</param>
        /// <returns>The value produced by update service configuration async.</returns>
        Task UpdateServiceConfigurationAsync(
            HardwareMonitorServiceConfiguration configuration,
            CancellationToken cancellationToken);

        /// <summary>
        /// Updates credentials async.
        /// </summary>
        /// <param name="credentials">The credentials used by the operation.</param>
        /// <param name="cancellationToken">A token that signals when the operation should be canceled.</param>
        /// <returns>The value produced by update credentials async.</returns>
        Task UpdateCredentialsAsync(
            IReadOnlyList<HardwareMonitorCredentialUpdate> credentials,
            CancellationToken cancellationToken);

        /// <summary>
        /// Updates service configuration and credentials async.
        /// </summary>
        /// <param name="configuration">The configuration used by the operation.</param>
        /// <param name="credentials">The credentials used by the operation.</param>
        /// <param name="cancellationToken">A token that signals when the operation should be canceled.</param>
        /// <returns>The value produced by update service configuration and credentials async.</returns>
        Task UpdateServiceConfigurationAndCredentialsAsync(
            HardwareMonitorServiceConfiguration configuration,
            IReadOnlyList<HardwareMonitorCredentialUpdate> credentials,
            CancellationToken cancellationToken);

        /// <summary>
        /// Processes restart service async for the hardware monitor administration client component.
        /// </summary>
        /// <param name="cancellationToken">A token that signals when the operation should be canceled.</param>
        /// <returns>The value produced by restart service async.</returns>
        Task<HardwareMonitorCommandResult> RestartServiceAsync(CancellationToken cancellationToken);

        /// <summary>
        /// Processes shutdown service async for the hardware monitor administration client component.
        /// </summary>
        /// <param name="cancellationToken">A token that signals when the operation should be canceled.</param>
        /// <returns>The value produced by shutdown service async.</returns>
        Task<HardwareMonitorCommandResult> ShutdownServiceAsync(CancellationToken cancellationToken);

        #endregion
    }
}
