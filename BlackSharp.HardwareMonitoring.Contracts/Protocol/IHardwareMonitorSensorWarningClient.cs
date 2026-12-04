// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitoring.Contracts.Configuration;

namespace BlackSharp.HardwareMonitoring.Contracts.Protocol
{
    /// <summary>
    /// Exposes service-owned sensor warning rules and their current active state.
    /// </summary>
    public interface IHardwareMonitorSensorWarningClient : IAuthorizedHardwareMonitorClient
    {
        #region Properties

        /// <summary>
        /// Gets the identifiers of rules active in the latest delivered service update.
        /// </summary>
        IReadOnlyList<string> ActiveSensorWarningRuleIDs { get; }

        #endregion

        #region Public

        /// <summary>
        /// Reads configured service warning rules.
        /// </summary>
        /// <param name="cancellationToken">Cancels the request.</param>
        /// <returns>Independent rule instances from the service.</returns>
        Task<IReadOnlyList<SensorWarningRule>> GetSensorWarningRulesAsync(CancellationToken cancellationToken);

        /// <summary>
        /// Creates or updates a service warning rule.
        /// </summary>
        /// <param name="rule">The rule to save.</param>
        /// <param name="cancellationToken">Cancels the request.</param>
        /// <returns>A task that completes when the service responds.</returns>
        Task UpsertSensorWarningRuleAsync(SensorWarningRule rule, CancellationToken cancellationToken);

        /// <summary>
        /// Removes a service warning rule by identifier.
        /// </summary>
        /// <param name="ruleID">The rule identifier.</param>
        /// <param name="cancellationToken">Cancels the request.</param>
        /// <returns>A task that completes when the service responds.</returns>
        Task RemoveSensorWarningRuleAsync(string ruleID, CancellationToken cancellationToken);

        #endregion
    }
}
