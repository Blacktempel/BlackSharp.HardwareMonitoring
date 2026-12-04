// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitoring.Contracts.Configuration;

namespace BlackSharp.HardwareMonitoring.DataAccess.Interfaces
{
    /// <summary>
    /// Creates a persistent sensor-history repository for one storage provider.
    /// </summary>
    public interface ISensorHistoryRepositoryFactory
    {
        /// <summary>
        /// Gets the storage provider identifier.
        /// </summary>
        string ProviderID { get; }

        /// <summary>
        /// Checks whether a store exists at the configured location.
        /// </summary>
        /// <param name="options">The provider's recording options.</param>
        /// <param name="configurationDirectory">The service configuration directory.</param>
        /// <returns>Whether a store already exists.</returns>
        bool HasExistingStore(SensorHistoryRecordingOptions options, string configurationDirectory);

        /// <summary>
        /// Creates a repository using service-local provider configuration.
        /// </summary>
        /// <param name="options">The provider's recording options.</param>
        /// <param name="configurationDirectory">The service configuration directory.</param>
        /// <returns>A repository ready for initialization.</returns>
        ISensorHistoryRepository Create(SensorHistoryRecordingOptions options, string configurationDirectory);
    }
}
