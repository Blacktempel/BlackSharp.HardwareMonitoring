// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitoring.Contracts.Export;
using BlackSharp.HardwareMonitoring.Contracts.Protocol;
using BlackSharp.HardwareMonitoring.Contracts.Telemetry;
using BlackSharp.HardwareMonitoring.DataAccess.Sqlite;
using Microsoft.Data.Sqlite;

namespace BlackSharp.HardwareMonitoring.DataAccess.Tests.Sqlite
{
    /// <summary>
    /// Verifies standalone SQLite history export and read-only offline import.
    /// </summary>
    [TestClass]
    public sealed class SensorHistoryDatabaseTests
    {
        #region Public

        /// <summary>
        /// Verifies that metadata, missing values, and observations survive a database round trip.
        /// </summary>
        [TestMethod]
        public async Task ExportedDatabaseCanBeOpenedAndQueried()
        {
            // Arrange
            var directory = CreateTestDirectory();
            var path = Path.Combine(directory, "history.db");

            var timestamp = new DateTime(2026, 11, 1, 12, 0, 0, DateTimeKind.Utc);

            try
            {
                var metadata = new SensorHistoryDatabaseMetadata
                {
                    SourceDisplayName     = "Test system",
                    SourceOperatingSystem = "Test OS",
                    Snapshot              = new HardwareMonitorSnapshot
                    {
                        TimestampUtc = timestamp,
                        Hardware     =
                        [
                            new HardwareModel
                            {
                                HardwareID   = "device",
                                Name         = "Device",
                                HardwareKind = HardwareKind.CPU,
                                Sensors      =
                                [
                                    new SensorModel { SensorID = "sensor", Name = "Temperature" },
                                    new SensorModel { SensorID = "unrecorded", Name = "Unrecorded", Value = 12.5, TimestampUtc = timestamp },
                                ],
                            },
                        ],
                    },
                };

                // Act
                await SensorHistoryDatabase.ExportAsync(
                    path,
                    metadata,
                    [
                        new SensorHistorySeries
                        {
                            HardwareID = "device",
                            SensorID   = "sensor",
                            Samples    =
                            [
                                new SensorHistoryPoint { TimestampUtc = timestamp              , Value = 42.5 },
                                new SensorHistoryPoint { TimestampUtc = timestamp.AddSeconds(1), Value = null },
                            ],
                        },
                    ],
                    CancellationToken.None);

                var database = await SensorHistoryDatabase.OpenAsync(path);

                var points = await database.ReadAsync(
                    "device", "sensor", timestamp, timestamp.AddSeconds(2), 16, CancellationToken.None);

                // Assert
                Assert.AreEqual("Test system", database.Metadata.SourceDisplayName);
                Assert.AreEqual("Test OS"    , database.Metadata.SourceOperatingSystem);
                Assert.AreEqual("Temperature", database.Metadata.Snapshot.Hardware[0].Sensors[0].Name);
                Assert.AreEqual(timestamp.AddSeconds(1), database.LatestTimestampUtc);

                Assert.IsNull(database.Metadata.Snapshot.Hardware[0].Sensors[0].Value);

                Assert.AreEqual(timestamp.AddSeconds(1), database.Metadata.Snapshot.Hardware[0].Sensors[0].TimestampUtc);
                Assert.AreEqual(12.5                   , database.Metadata.Snapshot.Hardware[0].Sensors[1].Value);
                Assert.AreEqual(timestamp              , database.Metadata.Snapshot.Hardware[0].Sensors[1].TimestampUtc);

                Assert.HasCount(2, points);

                Assert.AreEqual(42.5, points[0].Value);

                Assert.IsNull(points[1].Value);
            }
            finally
            {
                Directory.Delete(directory, true);
            }
        }

        /// <summary>
        /// Verifies that old or unknown SQLite schemas are rejected.
        /// </summary>
        [TestMethod]
        public async Task ImportRejectsUnsupportedSchemaVersion()
        {
            // Arrange
            var directory = CreateTestDirectory();
            var path = Path.Combine(directory, "history.db");

            try
            {
                await SensorHistoryDatabase.ExportAsync(
                    path,
                    new SensorHistoryDatabaseMetadata(),
                    Array.Empty<SensorHistorySeries>(),
                    CancellationToken.None);

                using (var connection = new SqliteConnection($"Data Source={path}"))
                {
                    connection.Open();

                    using var command = connection.CreateCommand();
                    command.CommandText = "PRAGMA user_version=0;";
                    command.ExecuteNonQuery();
                }

                // Act and assert
                Assert.ThrowsExactly<InvalidDataException>(() => SensorHistoryDatabase.Open(path));
            }
            finally
            {
                SqliteConnection.ClearAllPools();

                Directory.Delete(directory, true);
            }
        }

        /// <summary>
        /// Verifies that import rejects a view in place of the metadata table.
        /// </summary>
        /// <returns>A task that checks the import exception.</returns>
        [TestMethod]
        public async Task ImportRejectsViewInPlaceOfMetadataTable()
        {
            // Arrange
            var directory = CreateTestDirectory();
            var path = Path.Combine(directory, "history.db");

            try
            {
                await SensorHistoryDatabase.ExportAsync(
                    path, new SensorHistoryDatabaseMetadata(), Array.Empty<SensorHistorySeries>(), CancellationToken.None);

                using (var connection = new SqliteConnection($"Data Source={path};Pooling=False"))
                {
                    connection.Open();
                    using var command = connection.CreateCommand();

                    command.CommandText = """
                        ALTER TABLE sensor_history_metadata RENAME TO original_metadata;
                        CREATE VIEW sensor_history_metadata AS SELECT id, document FROM original_metadata;
                        """;

                    command.ExecuteNonQuery();
                }

                // Act and assert
                await Assert.ThrowsExactlyAsync<InvalidDataException>(() => SensorHistoryDatabase.OpenAsync(path));
            }
            finally
            {
                Directory.Delete(directory, true);
            }
        }

        #endregion

        #region Private

        /// <summary>
        /// Creates one isolated test directory.
        /// </summary>
        /// <returns>The directory path.</returns>
        private static string CreateTestDirectory()
        {
            var directory = Path.Combine(Path.GetTempPath(), "BlackSharp-HistoryImport-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);

            return directory;
        }

        #endregion
    }
}
