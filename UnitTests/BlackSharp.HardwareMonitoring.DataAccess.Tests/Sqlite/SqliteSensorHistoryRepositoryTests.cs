// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitoring.Contracts.Export;
using BlackSharp.HardwareMonitoring.Contracts.Protocol;
using BlackSharp.HardwareMonitoring.DataAccess.Models;
using BlackSharp.HardwareMonitoring.DataAccess.Sqlite;
using BlackSharp.HardwareMonitoring.Tests;
using Microsoft.Data.Sqlite;

namespace BlackSharp.HardwareMonitoring.DataAccess.Tests.Sqlite
{
    /// <summary>
    /// Verifies durable SQLite storage, query sample limits, and retention cleanup.
    /// </summary>
    [TestClass]
    public sealed class SqliteSensorHistoryRepositoryTests
    {
        #region Public

        /// <summary>
        /// Verifies that observations survive reopening and expired points are removed.
        /// </summary>
        [TestMethod]
        public async Task ObservationsSurviveReopeningAndRetention()
        {
            // Arrange
            var directory = CreateTestDirectory();
            var databasePath = Path.Combine(directory, "history.db");

            var startUtc = new DateTime(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc);

            try
            {
                using (var repository = new SqliteSensorHistoryRepository(databasePath))
                {
                    await repository.InitializeAsync(CancellationToken.None);

                    // Act
                    await repository.AppendAsync(
                        [
                            new RecordedSensorSample("hardware", "sensor", startUtc, 42.5),
                            new RecordedSensorSample("hardware", "sensor", startUtc.AddSeconds(1), null),
                            new RecordedSensorSample("other"   , "sensor", startUtc, 19),
                        ],
                        CancellationToken.None);
                }

                using var reopened = new SqliteSensorHistoryRepository(databasePath);

                await reopened.InitializeAsync(CancellationToken.None);

                var readings = await reopened.ReadAsync(
                    "hardware", "sensor", startUtc, startUtc.AddMinutes(1), 16, CancellationToken.None);

                // Assert
                Assert.HasCount(2, readings);

                Assert.AreEqual(42.5, readings[0].Value);

                Assert.IsNull(readings[1].Value);

                await reopened.DeleteBeforeAsync(startUtc.AddSeconds(1), CancellationToken.None);

                var retained = await reopened.ReadAsync(
                    "hardware", "sensor", startUtc, startUtc.AddMinutes(1), 16, CancellationToken.None);

                Assert.HasCount(1, retained);

                Assert.AreEqual(startUtc.AddSeconds(1), retained[0].TimestampUtc);
            }
            finally
            {
                DeleteTestDirectory(directory, databasePath);
            }
        }

        /// <summary>
        /// Verifies that history queries with a sample limit retain a short peak and an unavailable reading.
        /// </summary>
        [TestMethod]
        public async Task BoundedQueryPreservesPeakAndMissingReading()
        {
            // Arrange
            var directory = CreateTestDirectory();

            var databasePath = Path.Combine(directory, "history.db");
            var startUtc = new DateTime(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc);

            try
            {
                using var repository = new SqliteSensorHistoryRepository(databasePath);

                await repository.InitializeAsync(CancellationToken.None);

                var samples = Enumerable.Range(0, 100)
                    .Select(index => new RecordedSensorSample(
                        "hardware",
                        "sensor",
                        startUtc.AddSeconds(index),
                        index == 50 ? null : index == 27 ? 1000 : 20))
                    .ToArray();

                // Act
                await repository.AppendAsync(samples, CancellationToken.None);

                var readings = await repository.ReadAsync(
                    "hardware", "sensor", startUtc, startUtc.AddSeconds(99), 16, CancellationToken.None);

                // Assert
                Assert.IsTrue(readings.Count <= 16);
                Assert.IsTrue(readings.Any(reading => reading.Value == 1000));
                Assert.IsTrue(readings.Any(reading => reading.Value == null));
                Assert.IsTrue(readings.SequenceEqual(readings.OrderBy(reading => reading.TimestampUtc)));
            }
            finally
            {
                DeleteTestDirectory(directory, databasePath);
            }
        }

        /// <summary>
        /// Verifies that a series below the response limit retains every observation.
        /// </summary>
        [TestMethod]
        public async Task QueryBelowLimitKeepsEveryObservation()
        {
            // Arrange
            var directory = CreateTestDirectory();

            var databasePath = Path.Combine(directory, "history.db");
            var startUtc = new DateTime(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc);

            try
            {
                using var repository = new SqliteSensorHistoryRepository(databasePath);

                await repository.InitializeAsync(CancellationToken.None);

                var samples = Enumerable.Range(0, 100)
                    .Select(index => new RecordedSensorSample(
                        "hardware",
                        "sensor",
                        startUtc.AddMilliseconds(index * 10),
                        20))
                    .ToArray();

                // Act
                await repository.AppendAsync(samples, CancellationToken.None);

                var readings = await repository.ReadAsync(
                    "hardware", "sensor", startUtc, startUtc.AddSeconds(1), 100, CancellationToken.None);

                // Assert
                Assert.HasCount(100, readings);

                Assert.AreEqual(samples[50].TimestampUtc, readings[50].TimestampUtc);
            }
            finally
            {
                DeleteTestDirectory(directory, databasePath);
            }
        }

        /// <summary>
        /// Verifies that hardware metadata is stored in the service database.
        /// </summary>
        [TestMethod]
        public async Task ServiceDatabaseStoresHardwareMetadata()
        {
            // Arrange
            var directory = CreateTestDirectory();
            var databasePath = Path.Combine(directory, "history.db");

            var metadata = new SensorHistoryDatabaseMetadata
            {
                SourceDisplayName     = "Test system",
                SourceOperatingSystem = "Test OS",
                Snapshot              = HardwareMonitorSnapshot.Empty,
            };

            try
            {
                using var repository = new SqliteSensorHistoryRepository(databasePath);

                await repository.InitializeAsync(CancellationToken.None);

                // Act
                await repository.SaveMetadataAsync(metadata, CancellationToken.None);

                using var connection = new SqliteConnection($"Data Source={databasePath};Mode=ReadOnly;Pooling=False");
                connection.Open();

                using var command = connection.CreateCommand();
                command.CommandText = "SELECT document FROM sensor_history_metadata WHERE id=1;";

                var stored = SensorHistoryDatabaseMetadataSerializer.Deserialize((byte[])command.ExecuteScalar());

                // Assert
                Assert.AreEqual(metadata.SourceDisplayName    , stored.SourceDisplayName    );
                Assert.AreEqual(metadata.SourceOperatingSystem, stored.SourceOperatingSystem);

                Assert.IsNotNull(stored.Snapshot);
            }
            finally
            {
                DeleteTestDirectory(directory, databasePath);
            }
        }

        #endregion

        #region Private

        /// <summary>
        /// Creates an isolated directory for one SQLite test.
        /// </summary>
        /// <returns>The created directory path.</returns>
        private static string CreateTestDirectory()
        {
            var directory = Path.Combine(Path.GetTempPath(), "BlackSharp-History-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);

            return directory;
        }

        /// <summary>
        /// Releases SQLite handles and removes an isolated test directory.
        /// </summary>
        /// <param name="directory">The directory created by this test.</param>
        /// <param name="databasePath">The repository database created by this test.</param>
        private static void DeleteTestDirectory(string directory, string databasePath)
        {
            SqliteHistoryTestPool.Clear(databasePath);

            if (Directory.Exists(directory))
            {
                Directory.Delete(directory, true);
            }
        }

        #endregion
    }
}
