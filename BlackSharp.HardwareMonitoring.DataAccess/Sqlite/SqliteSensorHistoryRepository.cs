// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitoring.Contracts.Export;
using BlackSharp.HardwareMonitoring.Contracts.Protocol;
using BlackSharp.HardwareMonitoring.DataAccess.Interfaces;
using BlackSharp.HardwareMonitoring.DataAccess.Models;
using Microsoft.Data.Sqlite;

namespace BlackSharp.HardwareMonitoring.DataAccess.Sqlite
{
    /// <summary>
    /// Persists sensor observations in a local SQLite database using short-lived connections.
    /// </summary>
    public sealed class SqliteSensorHistoryRepository : ISensorHistoryRepository
    {
        #region Constructor

        /// <summary>
        /// Initializes a repository for the requested database file.
        /// </summary>
        /// <param name="databasePath">The absolute database path.</param>
        public SqliteSensorHistoryRepository(string databasePath)
        {
            if (string.IsNullOrWhiteSpace(databasePath))
            {
                throw new ArgumentException("A database path is required.", nameof(databasePath));
            }

            DatabasePath = Path.GetFullPath(databasePath);

            _connectionString = new SqliteConnectionStringBuilder
            {
                DataSource = DatabasePath,
                Mode       = SqliteOpenMode.ReadWriteCreate,
                Cache      = SqliteCacheMode.Shared,
                Pooling    = true,
            }.ToString();
        }

        #endregion

        #region Fields

        /// <summary>
        /// Contains the SQLite connection string.
        /// </summary>
        private readonly string _connectionString;

        /// <summary>
        /// Contains the most recently saved metadata document.
        /// </summary>
        private byte[] _lastMetadataDocument;

        #endregion

        #region Properties

        /// <summary>
        /// Gets the absolute path of the database file.
        /// </summary>
        public string DatabasePath { get; }

        #endregion

        #region Public

        /// <inheritdoc/>
        public Task InitializeAsync(CancellationToken cancellationToken)
        {
            return Task.Run(() =>
            {
                cancellationToken.ThrowIfCancellationRequested();

                var existingDatabase = File.Exists(DatabasePath);

                Directory.CreateDirectory(Path.GetDirectoryName(DatabasePath)!);

                using var connection = OpenConnection();
                using var command    = connection.CreateCommand();

                var schemaVersion = SqliteSensorHistoryStore.ReadSchemaVersion(connection);

                if (existingDatabase && schemaVersion != SensorHistoryDatabaseSchema.Version)
                {
                    throw new InvalidDataException(
                        $"Sensor-history database schema version {schemaVersion} is unsupported; expected {SensorHistoryDatabaseSchema.Version}.");
                }

                command.CommandText = """
                    PRAGMA journal_mode=WAL;
                    PRAGMA synchronous=NORMAL;
                    PRAGMA auto_vacuum=INCREMENTAL;
                    """;

                command.ExecuteNonQuery();

                SqliteSensorHistoryStore.CreateSchema(connection);
            }, cancellationToken);
        }

        /// <inheritdoc/>
        public Task SaveMetadataAsync(SensorHistoryDatabaseMetadata metadata, CancellationToken cancellationToken)
        {
            var document = SensorHistoryDatabaseMetadataSerializer.Serialize(metadata);

            if (_lastMetadataDocument?.AsSpan().SequenceEqual(document) == true)
            {
                return Task.CompletedTask;
            }

            return Task.Run(() =>
            {
                cancellationToken.ThrowIfCancellationRequested();

                using var connection = OpenConnection();
                using var command = connection.CreateCommand();

                command.CommandText = """
                    INSERT INTO sensor_history_metadata (id, document) VALUES (1, $document)
                    ON CONFLICT(id) DO UPDATE SET document = excluded.document
                    WHERE document <> excluded.document;
                    """;

                command.Parameters.AddWithValue("$document", document);
                command.ExecuteNonQuery();

                _lastMetadataDocument = document;
            }, cancellationToken);
        }

        /// <inheritdoc/>
        public Task AppendAsync(IReadOnlyList<RecordedSensorSample> samples, CancellationToken cancellationToken)
        {
            if (samples == null)
            {
                throw new ArgumentNullException(nameof(samples));
            }

            if (samples.Count == 0)
            {
                return Task.CompletedTask;
            }

            return Task.Run(() =>
            {
                using var connection  = OpenConnection();
                using var transaction = connection.BeginTransaction();
                using var command     = connection.CreateCommand();

                command.Transaction = transaction;
                command.CommandText = """
                    INSERT OR REPLACE INTO sensor_samples
                        (hardware_id, sensor_id, observed_ticks, value)
                    VALUES
                        ($hardware, $sensor, $ticks, $value);
                    """;

                var hardwareParameter = command.Parameters.Add("$hardware", SqliteType.Text   );
                var sensorParameter   = command.Parameters.Add("$sensor"  , SqliteType.Text   );
                var ticksParameter    = command.Parameters.Add("$ticks"   , SqliteType.Integer);
                var valueParameter    = command.Parameters.Add("$value"   , SqliteType.Real   );

                foreach (var sample in samples)
                {
                    cancellationToken.ThrowIfCancellationRequested();

                    hardwareParameter.Value = sample.HardwareID;
                    sensorParameter  .Value = sample.SensorID;
                    ticksParameter   .Value = sample.TimestampUtc.Ticks;
                    valueParameter   .Value = sample.Value.HasValue ? sample.Value.Value : DBNull.Value;

                    command.ExecuteNonQuery();
                }

                transaction.Commit();
            }, cancellationToken);
        }

        /// <inheritdoc/>
        public Task<IReadOnlyList<RecordedSensorSample>> ReadAsync(
            string hardwareID,
            string sensorID,
            DateTime startUtc,
            DateTime endUtc,
            int maximumSamples,
            CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(hardwareID))
            {
                throw new ArgumentException("A hardware identifier is required.", nameof(hardwareID));
            }

            if (string.IsNullOrWhiteSpace(sensorID))
            {
                throw new ArgumentException("A sensor identifier is required.", nameof(sensorID));
            }

            if (startUtc.Kind != DateTimeKind.Utc || endUtc.Kind != DateTimeKind.Utc || endUtc < startUtc)
            {
                throw new ArgumentOutOfRangeException(nameof(startUtc), "A valid UTC interval is required.");
            }

            if (maximumSamples < HardwareMonitorProtocolDefaults.MinimumRecordedHistorySamples)
            {
                throw new ArgumentOutOfRangeException(nameof(maximumSamples));
            }

            return Task.Run<IReadOnlyList<RecordedSensorSample>>(() =>
            {
                using var connection = OpenConnection();

                return SqliteSensorHistoryStore.ReadSamples(
                    connection,
                    hardwareID,
                    sensorID,
                    startUtc,
                    endUtc,
                    maximumSamples,
                    cancellationToken)
                    .Select(point => new RecordedSensorSample(
                        hardwareID,
                        sensorID,
                        point.TimestampUtc,
                        point.Value))
                    .ToArray();
            }, cancellationToken);
        }

        /// <inheritdoc/>
        public Task DeleteBeforeAsync(DateTime cutoffUtc, CancellationToken cancellationToken)
        {
            if (cutoffUtc.Kind != DateTimeKind.Utc)
            {
                throw new ArgumentException("The retention boundary must be UTC.", nameof(cutoffUtc));
            }

            return Task.Run(() =>
            {
                using var connection = OpenConnection();
                using var command    = connection.CreateCommand();

                command.CommandText = "DELETE FROM sensor_samples WHERE observed_ticks < $cutoff;";
                command.Parameters.AddWithValue("$cutoff", cutoffUtc.Ticks);
                command.ExecuteNonQuery();

                using var vacuum = connection.CreateCommand();
                vacuum.CommandText = "PRAGMA incremental_vacuum;";
                vacuum.ExecuteNonQuery();
            }, cancellationToken);
        }

        /// <inheritdoc/>
        public void Dispose()
        {
        }

        #endregion

        #region Private

        /// <summary>
        /// Opens a SQLite connection and sets a five-second busy timeout.
        /// </summary>
        /// <returns>An open SQLite connection.</returns>
        private SqliteConnection OpenConnection()
        {
            var connection = new SqliteConnection(_connectionString);
            connection.Open();

            using var command = connection.CreateCommand();
            command.CommandText = "PRAGMA busy_timeout=5000;";
            command.ExecuteNonQuery();

            return connection;
        }

        #endregion
    }
}
