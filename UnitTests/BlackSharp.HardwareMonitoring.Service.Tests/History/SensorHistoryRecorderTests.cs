// SPDX-License-Identifier: MPL-2.0

using BlackSharp.Core.Logging;
using BlackSharp.HardwareMonitoring.Contracts.Configuration;
using BlackSharp.HardwareMonitoring.Contracts.Export;
using BlackSharp.HardwareMonitoring.Contracts.Protocol;
using BlackSharp.HardwareMonitoring.Contracts.Telemetry;
using BlackSharp.HardwareMonitoring.DataAccess.Sqlite;
using BlackSharp.HardwareMonitoring.Service.History;
using BlackSharp.HardwareMonitoring.Tests;
using Microsoft.Data.Sqlite;

namespace BlackSharp.HardwareMonitoring.Service.Tests.History
{
    /// <summary>
    /// Verifies opt-in sampling and background persistence of service snapshots.
    /// </summary>
    [TestClass]
    public sealed class SensorHistoryRecorderTests
    {
        #region Public

        /// <summary>
        /// Verifies opt-in recording and continued access to saved values after recording stops.
        /// </summary>
        [TestMethod]
        public async Task RecordingIsOptionalAndSavedReadingsRemainAccessible()
        {
            // Arrange
            var directory = Path.Combine(Path.GetTempPath(), "BlackSharp-Recorder-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);

            var options = new SensorHistoryRecordingOptions
            {
                SamplingInterval = TimeSpan.FromSeconds(30),
                Retention        = TimeSpan.FromDays(1),
            };

            var factory = new SqliteSensorHistoryRepositoryFactory();
            var databasePath = Path.Combine(directory, SqliteSensorHistoryRepositoryFactory.DefaultDatabaseFileName);

            var snapshot = new HardwareMonitorSnapshot
            {
                Hardware =
                [
                    new HardwareModel
                    {
                        HardwareID = "device",
                        Sensors =
                        [
                            new SensorModel { SensorID = "temperature", Value = 42.5 },
                        ],
                    },
                ],
            };

            try
            {
                using var recorder = new SensorHistoryRecorder(options, TimeSpan.FromSeconds(1), factory, directory, null);

                // Act
                recorder.Record(snapshot);

                Assert.IsFalse(File.Exists(databasePath));

                options.Enabled = true;

                var observationTime = DateTime.UtcNow;

                recorder.UpdateOptions(options);
                recorder.Record(snapshot, TimeSpan.Zero, observationTime);
                recorder.Record(snapshot, TimeSpan.FromMilliseconds(1), observationTime.AddMilliseconds(1));

                await recorder.StopAsync();

                options.Enabled = false;

                recorder.UpdateOptions(options);

                var readings = await recorder.ReadAsync(
                    "device",
                    "temperature",
                    observationTime.AddMinutes(-1),
                    observationTime.AddMinutes(1),
                    16,
                    CancellationToken.None);

                // Assert
                Assert.IsTrue(File.Exists(databasePath));

                Assert.HasCount(1, readings);

                Assert.AreEqual(42.5, readings[0].Value);

                using var connection = new SqliteConnection($"Data Source={databasePath};Mode=ReadOnly;Pooling=False");
                connection.Open();

                using var command = connection.CreateCommand();
                command.CommandText = "SELECT document FROM sensor_history_metadata WHERE id=1;";

                var metadata = SensorHistoryDatabaseMetadataSerializer.Deserialize((byte[])command.ExecuteScalar());

                Assert.IsNull(metadata.Snapshot.Hardware[0].Sensors[0].Value);

                Assert.AreEqual("temperature", metadata.Snapshot.Hardware[0].Sensors[0].SensorID);
            }
            finally
            {
                SqliteHistoryTestPool.Clear(databasePath);

                Directory.Delete(directory, true);
            }
        }

        /// <summary>
        /// Verifies error logging for an invalid database path and persistence of nested missing values on a valid path.
        /// </summary>
        [TestMethod]
        public async Task StorageFailureIsReportedAndCanRecoverWithACorrectedPath()
        {
            // Arrange
            const string correctedDatabaseName = "history.db";

            var directory = Path.Combine(Path.GetTempPath(), "BlackSharp-Recorder-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);

            try
            {
                File.WriteAllText(Path.Combine(directory, "file-not-directory"), "existing file");

                var options = new SensorHistoryRecordingOptions
                {
                    Enabled            = true,
                    SQLiteDatabasePath = Path.Combine("file-not-directory", "history.db"),
                };

                var logPath  = Path.Combine(directory, "storage.log");
                var factory  = new SqliteSensorHistoryRepositoryFactory();
                var logger   = new Logger(logPath, LogLevel.Error);
                var snapshot = new HardwareMonitorSnapshot
                {
                    Hardware =
                    [
                        null,
                        new HardwareModel
                        {
                            HardwareID  = "parent",
                            SubHardware =
                            [
                                new HardwareModel
                                {
                                    HardwareID = "child",
                                    Sensors    = [null, new SensorModel { SensorID = "value", Value = double.PositiveInfinity }],
                                },
                            ],
                        },
                    ],
                };

                // Act
                using (var recorder = new SensorHistoryRecorder(options, TimeSpan.FromSeconds(1), factory, directory, logger))
                {
                    recorder.Record(null);
                    recorder.Record(snapshot);
                    await recorder.StopAsync();
                }

                options.SQLiteDatabasePath = correctedDatabaseName;
                using var corrected = new SensorHistoryRecorder(options, TimeSpan.FromSeconds(1), factory, directory, logger);
                corrected.Record(snapshot);
                await corrected.StopAsync();

                var now = DateTime.UtcNow;
                var observations = await corrected.ReadAsync("child", "value", now.AddMinutes(-1), now, 16, CancellationToken.None);

                // Assert
                StringAssert.Contains(File.ReadAllText(logPath), "Persistent sensor-history storage failed.");
                Assert.IsNull(observations.Single().Value);
            }
            finally
            {
                SqliteHistoryTestPool.Clear(Path.Combine(directory, correctedDatabaseName));

                Directory.Delete(directory, true);
            }
        }

        /// <summary>
        /// Verifies that recording follows the service interval until a custom interval is selected.
        /// </summary>
        [TestMethod]
        public async Task RecordingIntervalFollowsServiceOrCustomSetting()
        {
            // Arrange
            var directory    = Path.Combine(Path.GetTempPath(), "BlackSharp-Recorder-" + Guid.NewGuid().ToString("N"));
            var databasePath = Path.Combine(directory, SqliteSensorHistoryRepositoryFactory.DefaultDatabaseFileName);

            Directory.CreateDirectory(directory);

            var options = new SensorHistoryRecordingOptions
            {
                Enabled          = true,
                SamplingInterval = TimeSpan.FromMilliseconds(200),
            };

            var snapshots = Enumerable.Range(0, 5)
                .Select(index => new HardwareMonitorSnapshot
                {
                    Hardware =
                    [
                        new HardwareModel
                        {
                            HardwareID = "device",
                            Sensors    = [new SensorModel { SensorID = "temperature", Value = 42.5 + index }],
                        },
                    ],
                })
                .ToArray();

            try
            {
                using var recorder = new SensorHistoryRecorder(
                    options,
                    TimeSpan.FromMinutes(1),
                    new SqliteSensorHistoryRepositoryFactory(),
                    directory,
                    null);

                var start = DateTime.UtcNow;

                // Act
                recorder.Record(snapshots[0], TimeSpan.Zero, start);
                recorder.Record(snapshots[0], TimeSpan.FromMilliseconds(10), start.AddMilliseconds(10));

                recorder.UpdateServiceUpdateInterval(TimeSpan.FromMilliseconds(100));
                recorder.Record(snapshots[1], TimeSpan.FromMilliseconds(10), start.AddMilliseconds(10));
                recorder.Record(snapshots[2], TimeSpan.FromMilliseconds(110), start.AddMilliseconds(110));

                options.FollowServiceUpdateInterval = false;
                recorder.UpdateOptions(options);

                recorder.Record(snapshots[3], TimeSpan.FromMilliseconds(150), start.AddMilliseconds(150));
                recorder.Record(snapshots[4], TimeSpan.FromMilliseconds(300), start.AddMilliseconds(300));
                recorder.Record(snapshots[4], TimeSpan.FromMilliseconds(350), start.AddMilliseconds(350));
                await recorder.StopAsync();

                var readings = await recorder.ReadAsync(
                    "device",
                    "temperature",
                    start,
                    start.AddSeconds(1),
                    16,
                    CancellationToken.None);

                // Assert
                Assert.HasCount(5, readings);

                CollectionAssert.AreEqual(
                    new double?[] { 42.5, 43.5, 44.5, 45.5, 46.5 },
                    readings.Select(reading => reading.Value).ToArray());
            }
            finally
            {
                SqliteHistoryTestPool.Clear(databasePath);

                Directory.Delete(directory, true);
            }
        }

        #endregion
    }
}
