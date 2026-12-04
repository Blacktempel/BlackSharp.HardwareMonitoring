// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitoring.Contracts.Configuration;
using BlackSharp.HardwareMonitoring.DataAccess.Interfaces;

namespace BlackSharp.HardwareMonitoring.DataAccess.Sqlite
{
    /// <summary>
    /// Creates the built-in SQLite repository for persistent sensor history.
    /// </summary>
    public sealed class SqliteSensorHistoryRepositoryFactory : ISensorHistoryRepositoryFactory
    {
        #region Fields

        /// <summary>
        /// Defines the default SQLite database file name.
        /// </summary>
        public const string DefaultDatabaseFileName = "sensor-history.db";

        #endregion

        #region Properties

        /// <inheritdoc/>
        public string ProviderID => SensorHistoryRecordingOptions.SQLiteProviderID;

        #endregion

        #region Public

        /// <inheritdoc/>
        public bool HasExistingStore(SensorHistoryRecordingOptions options, string configurationDirectory)
        {
            return File.Exists(ResolvePath(options, configurationDirectory));
        }

        /// <inheritdoc/>
        public ISensorHistoryRepository Create(SensorHistoryRecordingOptions options, string configurationDirectory)
        {
            return new SqliteSensorHistoryRepository(ResolvePath(options, configurationDirectory));
        }

        #endregion

        #region Private

        /// <summary>
        /// Resolves the configured path against the service-local configuration directory.
        /// </summary>
        /// <param name="options">The SQLite provider settings.</param>
        /// <param name="configurationDirectory">The service configuration directory.</param>
        /// <returns>An absolute database path.</returns>
        private static string ResolvePath(SensorHistoryRecordingOptions options, string configurationDirectory)
        {
            if (options == null)
            {
                throw new ArgumentNullException(nameof(options));
            }

            if (string.IsNullOrWhiteSpace(configurationDirectory))
            {
                throw new ArgumentException("A service configuration directory is required.", nameof(configurationDirectory));
            }

            var configuredPath = string.IsNullOrWhiteSpace(options.SQLiteDatabasePath)
                ? DefaultDatabaseFileName
                : options.SQLiteDatabasePath;

            var path = Path.IsPathRooted(configuredPath)
                ? Path.GetFullPath(configuredPath)
                : Path.GetFullPath(Path.Combine(configurationDirectory, configuredPath));

            return path;
        }

        #endregion
    }
}
