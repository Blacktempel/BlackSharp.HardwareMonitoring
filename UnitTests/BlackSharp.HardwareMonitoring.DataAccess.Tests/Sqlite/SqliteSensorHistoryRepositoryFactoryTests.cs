// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitoring.Contracts.Configuration;
using BlackSharp.HardwareMonitoring.DataAccess.Sqlite;

namespace BlackSharp.HardwareMonitoring.DataAccess.Tests.Sqlite
{
    /// <summary>
    /// Verifies SQLite provider selection and database path resolution.
    /// </summary>
    [TestClass]
    public sealed class SqliteSensorHistoryRepositoryFactoryTests
    {
        #region Public

        /// <summary>
        /// Verifies default, relative, and absolute database paths.
        /// </summary>
        [TestMethod]
        public void FactoryResolvesConfiguredPaths()
        {
            // Arrange
            var directory = Path.Combine(Path.GetTempPath(), "BlackSharp-HistoryFactory-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);

            try
            {
                var factory = new SqliteSensorHistoryRepositoryFactory();
                var options = new SensorHistoryRecordingOptions();

                var defaultPath = Path.Combine(directory, SqliteSensorHistoryRepositoryFactory.DefaultDatabaseFileName);

                // Act
                using var defaultRepository = (SqliteSensorHistoryRepository)factory.Create(options, directory);

                options.SQLiteDatabasePath = Path.Combine("nested", "history.db");

                using var relativeRepository = (SqliteSensorHistoryRepository)factory.Create(options, directory);

                options.SQLiteDatabasePath = Path.Combine(directory, "absolute.db");

                using var absoluteRepository = (SqliteSensorHistoryRepository)factory.Create(options, directory);

                File.WriteAllBytes(defaultPath, Array.Empty<byte>());

                options.SQLiteDatabasePath = string.Empty;

                // Assert
                Assert.AreEqual(SensorHistoryRecordingOptions.SQLiteProviderID, factory.ProviderID);
                Assert.AreEqual(defaultPath, defaultRepository.DatabasePath);
                Assert.AreEqual(Path.Combine(directory, "nested", "history.db"), relativeRepository.DatabasePath);
                Assert.AreEqual(Path.Combine(directory, "absolute.db"), absoluteRepository.DatabasePath);

                Assert.IsTrue(factory.HasExistingStore(options, directory));
            }
            finally
            {
                Directory.Delete(directory, true);
            }
        }

        /// <summary>
        /// Verifies that the provider requires recording options and a configuration directory.
        /// </summary>
        [TestMethod]
        public void FactoryRejectsInvalidConfiguration()
        {
            // Arrange
            var factory = new SqliteSensorHistoryRepositoryFactory();
            var options = new SensorHistoryRecordingOptions();

            // Act and assert
            Assert.ThrowsExactly<ArgumentNullException>(() => factory.Create(null, "configuration"));
            Assert.ThrowsExactly<ArgumentException>(() => factory.Create(options, string.Empty));

            Assert.IsFalse(factory.HasExistingStore(
                options,
                Path.Combine(Path.GetTempPath(), "BlackSharp-HistoryFactory-" + Guid.NewGuid().ToString("N"))));
        }

        #endregion
    }
}
