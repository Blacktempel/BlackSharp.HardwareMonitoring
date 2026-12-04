// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitoring.Contracts.Export;
using BlackSharp.HardwareMonitoring.Contracts.Protocol;
using BlackSharp.HardwareMonitoring.Contracts.Telemetry;
using Microsoft.Data.Sqlite;
using System.Diagnostics;

namespace BlackSharp.HardwareMonitoring.DataAccess.Sqlite
{
    /// <summary>
    /// Exports sensor observations to SQLite and opens recorded databases in read-only mode.
    /// </summary>
    public sealed class SensorHistoryDatabase
    {
        #region Constructor

        /// <summary>
        /// Stores the database path, metadata, and latest observation timestamp.
        /// </summary>
        /// <param name="path">The SQLite file path.</param>
        /// <param name="metadata">The source system and hardware snapshot.</param>
        /// <param name="latestTimestampUtc">The timestamp of the newest stored observation.</param>
        private SensorHistoryDatabase(string path, SensorHistoryDatabaseMetadata metadata, DateTime latestTimestampUtc)
        {
            Path               = path;
            Metadata           = metadata;
            LatestTimestampUtc = latestTimestampUtc;
        }

        #endregion

        #region Properties

        /// <summary>
        /// Gets the absolute SQLite file path.
        /// </summary>
        public string Path { get; }

        /// <summary>
        /// Gets the source description and hardware snapshot.
        /// </summary>
        public SensorHistoryDatabaseMetadata Metadata { get; }

        /// <summary>
        /// Gets the newest recorded timestamp.
        /// </summary>
        public DateTime LatestTimestampUtc { get; }

        #endregion

        #region Public

        /// <summary>
        /// Reads and validates a sensor-history database and loads its latest sensor values.
        /// </summary>
        /// <param name="path">The SQLite database path.</param>
        /// <returns>The database path, loaded metadata, and latest observation timestamp.</returns>
        /// <exception cref="ArgumentException">The database path is blank.</exception>
        /// <exception cref="FileNotFoundException">The database file does not exist.</exception>
        /// <exception cref="InvalidDataException">The schema, metadata or observations are invalid.</exception>
        /// <exception cref="TimeoutException">The database read exceeds the execution budget.</exception>
        public static SensorHistoryDatabase Open(string path) => OpenCore(path, CancellationToken.None);

        /// <summary>
        /// Validates the schema and asynchronously loads the latest readings.
        /// </summary>
        /// <param name="path">The SQLite database path.</param>
        /// <param name="cancellationToken">Cancels the import.</param>
        /// <returns>A task containing the database path, loaded metadata and latest observation timestamp.</returns>
        /// <exception cref="ArgumentException">The database path is blank.</exception>
        /// <exception cref="FileNotFoundException">The database file does not exist.</exception>
        /// <exception cref="InvalidDataException">The schema, metadata or observations are invalid.</exception>
        /// <exception cref="TimeoutException">The database read exceeds the execution budget.</exception>
        /// <exception cref="OperationCanceledException">The cancellation token is signaled.</exception>
        public static Task<SensorHistoryDatabase> OpenAsync(string path, CancellationToken cancellationToken = default)
            => Task.Run(() => OpenCore(path, cancellationToken), cancellationToken);

        /// <summary>
        /// Writes a standalone SQLite database with a hardware snapshot and retained observations.
        /// </summary>
        /// <param name="path">The new database path.</param>
        /// <param name="metadata">The hardware metadata to store.</param>
        /// <param name="series">The captured sensor histories.</param>
        /// <param name="cancellationToken">Cancels the export.</param>
        /// <returns>A task that completes when the database is written.</returns>
        public static Task ExportAsync(
            string path,
            SensorHistoryDatabaseMetadata metadata,
            IReadOnlyList<SensorHistorySeries> series,
            CancellationToken cancellationToken)
        {
            if (series == null)
            {
                throw new ArgumentNullException(nameof(series));
            }

            var document = SensorHistoryDatabaseMetadataSerializer.Serialize(metadata);
            var fullPath = System.IO.Path.GetFullPath(path);

            return Task.Run(() =>
            {
                cancellationToken.ThrowIfCancellationRequested();

                using (new FileStream(fullPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                }

                using var connection = OpenConnection(fullPath, SqliteOpenMode.ReadWriteCreate);
                using var schema = connection.CreateCommand();

                schema.CommandText = "PRAGMA journal_mode=DELETE;";
                schema.ExecuteNonQuery();

                SqliteSensorHistoryStore.CreateSchema(connection);

                using var transaction = connection.BeginTransaction();
                using var command     = connection.CreateCommand();

                command.Transaction = transaction;
                command.CommandText = "INSERT INTO sensor_history_metadata (id, document) VALUES (1, $document);";
                command.Parameters.AddWithValue("$document", document);
                command.ExecuteNonQuery();

                command.Parameters.Clear();
                command.CommandText = """
                    INSERT INTO sensor_samples (hardware_id, sensor_id, observed_ticks, value)
                    VALUES ($hardware, $sensor, $ticks, $value);
                    """;

                var hardwareParameter = command.Parameters.Add("$hardware", SqliteType.Text   );
                var sensorParameter   = command.Parameters.Add("$sensor"  , SqliteType.Text   );
                var ticksParameter    = command.Parameters.Add("$ticks"   , SqliteType.Integer);
                var valueParameter    = command.Parameters.Add("$value"   , SqliteType.Real   );

                // Validate each sensor series and insert its observations.
                foreach (var history in series)
                {
                    if (history == null
                     || string.IsNullOrWhiteSpace(history.HardwareID)
                     || string.IsNullOrWhiteSpace(history.SensorID)
                     || history.Samples == null)
                    {
                        throw new InvalidDataException("The sensor-history export contains an invalid sensor series.");
                    }

                    // Validate and insert each timestamped observation.
                    foreach (var sample in history.Samples)
                    {
                        cancellationToken.ThrowIfCancellationRequested();

                        if (sample == null
                         || sample.TimestampUtc.Kind != DateTimeKind.Utc
                         || sample.Value.HasValue
                         && (double.IsNaN(sample.Value.Value) || double.IsInfinity(sample.Value.Value)))
                        {
                            throw new InvalidDataException("The sensor-history export contains an invalid observation.");
                        }

                        hardwareParameter.Value = history.HardwareID;
                        sensorParameter  .Value = history.SensorID;
                        ticksParameter   .Value = sample.TimestampUtc.Ticks;
                        valueParameter   .Value = sample.Value.HasValue ? sample.Value.Value : DBNull.Value;

                        command.ExecuteNonQuery();
                    }
                }

                transaction.Commit();
            }, cancellationToken);
        }

        /// <summary>
        /// Reads observations for one sensor and a requested UTC interval from the SQLite file.
        /// </summary>
        /// <param name="hardwareID">The owning hardware identifier.</param>
        /// <param name="sensorID">The sensor identifier.</param>
        /// <param name="startUtc">The beginning of the UTC time range.</param>
        /// <param name="endUtc">The end of the UTC time range.</param>
        /// <param name="maximumSamples">The maximum number of returned observations.</param>
        /// <param name="cancellationToken">Cancels the query.</param>
        /// <returns>A task containing the observations in timestamp order.</returns>
        /// <exception cref="ArgumentException">An identifier, timestamp range or sample limit is invalid.</exception>
        /// <exception cref="InvalidDataException">The schema or an observation is invalid.</exception>
        /// <exception cref="TimeoutException">The database read exceeds the execution budget.</exception>
        /// <exception cref="OperationCanceledException">The cancellation token is signaled.</exception>
        public Task<IReadOnlyList<SensorHistoryPoint>> ReadAsync(
            string hardwareID,
            string sensorID,
            DateTime startUtc,
            DateTime endUtc,
            int maximumSamples,
            CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(hardwareID)
             || string.IsNullOrWhiteSpace(sensorID)
             || startUtc.Kind != DateTimeKind.Utc
             || endUtc.Kind != DateTimeKind.Utc
             || endUtc < startUtc
             || maximumSamples < HardwareMonitorProtocolDefaults.MinimumRecordedHistorySamples
             || maximumSamples > HardwareMonitorProtocolDefaults.MaximumRecordedHistorySamples)
            {
                throw new ArgumentException("The sensor-history query is invalid.");
            }

            return Task.Run<IReadOnlyList<SensorHistoryPoint>>(() =>
            {
                cancellationToken.ThrowIfCancellationRequested();

                return ReadDatabase(Path, cancellationToken, connection => SqliteSensorHistoryStore.ReadSamples(
                    connection,
                    hardwareID,
                    sensorID,
                    startUtc,
                    endUtc,
                    maximumSamples,
                    cancellationToken));
            }, cancellationToken);
        }

        #endregion

        #region Private

        /// <summary>
        /// Validates the schema and loads the latest readings from one read transaction.
        /// </summary>
        /// <param name="path">The SQLite database path.</param>
        /// <param name="cancellationToken">Cancels the import.</param>
        /// <returns>The validated database and its latest readings.</returns>
        private static SensorHistoryDatabase OpenCore(string path, CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                throw new ArgumentException("A sensor-history database path is required.", nameof(path));
            }

            var fullPath = System.IO.Path.GetFullPath(path);

            if (!File.Exists(fullPath))
            {
                throw new FileNotFoundException("The sensor-history database does not exist.", fullPath);
            }

            return ReadDatabase(fullPath, cancellationToken, connection =>
            {
                using var command = connection.CreateCommand();

                command.CommandText = "SELECT length(document) FROM main.sensor_history_metadata WHERE id = 1 AND typeof(document) = 'blob';";

                if (command.ExecuteScalar() is not long documentLength
                 || documentLength <= 0
                 || documentLength > HardwareMonitorDataFileSerializer.MaximumFileSizeBytes)
                {
                    throw new InvalidDataException("The sensor-history database has invalid hardware metadata.");
                }

                command.CommandText = "SELECT document FROM main.sensor_history_metadata WHERE id = 1;";

                if (command.ExecuteScalar() is not byte[] document)
                {
                    throw new InvalidDataException("The sensor-history database has no hardware metadata.");
                }

                var metadata = SensorHistoryDatabaseMetadataSerializer.Deserialize(document);

                command.CommandText = "SELECT MAX(observed_ticks) FROM main.sensor_samples INDEXED BY idx_sensor_samples_observed_ticks;";

                var latestTicks = command.ExecuteScalar();

                var latestTimestampUtc = latestTicks switch
                {
                    null or DBNull                   => metadata.Snapshot.TimestampUtc,
                    long ticks when ticks >= 0
                 && ticks <= DateTime.MaxValue.Ticks => new DateTime(ticks, DateTimeKind.Utc),
                    _                                => throw new InvalidDataException(
                        "The sensor-history database contains an invalid timestamp."),
                };

                metadata = new SensorHistoryDatabaseMetadata
                {
                    SourceDisplayName     = metadata.SourceDisplayName,
                    SourceOperatingSystem = metadata.SourceOperatingSystem,
                    Snapshot              = LoadLatestSnapshot(connection, metadata.Snapshot, latestTimestampUtc, cancellationToken),
                };

                return new SensorHistoryDatabase(fullPath, metadata, latestTimestampUtc);
            });
        }

        /// <summary>
        /// Sets the SQLite execution limit, validates the schema and runs the supplied read in one transaction.
        /// </summary>
        /// <typeparam name="T">The query result type.</typeparam>
        /// <param name="path">The SQLite file path.</param>
        /// <param name="cancellationToken">Cancels SQLite execution and subsequent processing.</param>
        /// <param name="read">The query to run in the read transaction.</param>
        /// <returns>The query result.</returns>
        private static T ReadDatabase<T>(string path, CancellationToken cancellationToken, Func<SqliteConnection, T> read)
        {
            using var connection = OpenConnection(path, SqliteOpenMode.ReadOnly);

            var stopwatch = Stopwatch.StartNew();
            var executionBudget = TimeSpan.FromSeconds(15);

            var handle = connection.Handle;

            // Set the maximum size of an individual SQLite value or row.
            SQLitePCL.raw.sqlite3_limit(handle, SQLitePCL.raw.SQLITE_LIMIT_LENGTH,
                HardwareMonitorDataFileSerializer.MaximumFileSizeBytes + 64 * 1024);

            SQLitePCL.raw.sqlite3_progress_handler(handle, 1000,
                _ => cancellationToken.IsCancellationRequested || stopwatch.Elapsed >= executionBudget ? 1 : 0, null);

            try
            {
                using var setup = connection.CreateCommand();
                setup.CommandText = "PRAGMA trusted_schema=OFF; PRAGMA query_only=ON;";
                setup.ExecuteNonQuery();

                using var transaction = connection.BeginTransaction(true);
                ValidateSchema(connection);

                var result = read(connection);
                cancellationToken.ThrowIfCancellationRequested();

                if (stopwatch.Elapsed >= executionBudget)
                {
                    throw new TimeoutException("Reading the sensor-history database exceeded the execution budget.");
                }

                return result;
            }
            catch (SqliteException ex) when (ex.SqliteErrorCode == SQLitePCL.raw.SQLITE_INTERRUPT)
            {
                cancellationToken.ThrowIfCancellationRequested();
                throw new TimeoutException("Reading the sensor-history database exceeded the execution budget.", ex);
            }
            finally
            {
                SQLitePCL.raw.sqlite3_progress_handler(handle, 0, null, null);
            }
        }

        /// <summary>
        /// Checks the schema version, physical tables, column definitions and timestamp index.
        /// </summary>
        /// <param name="connection">The read-only database connection.</param>
        /// <exception cref="InvalidDataException">The database does not match the export schema.</exception>
        private static void ValidateSchema(SqliteConnection connection)
        {
            if (SqliteSensorHistoryStore.ReadSchemaVersion(connection) != SensorHistoryDatabaseSchema.Version)
            {
                throw new InvalidDataException("The sensor-history database schema version is unsupported.");
            }

            using var command = connection.CreateCommand();
            command.CommandText = """
                SELECT count(*) FROM main.sqlite_schema
                WHERE rootpage > 0 AND (
                    (type = 'table' AND name IN ('sensor_samples', 'sensor_history_metadata'))
                    OR (type = 'index' AND name = 'idx_sensor_samples_observed_ticks' AND tbl_name = 'sensor_samples')
                );
                """;

            if (command.ExecuteScalar() is not long objectCount || objectCount != 3)
            {
                throw new InvalidDataException("The sensor-history database must contain the exported tables and timestamp index.");
            }

            command.CommandText = """
                SELECT
                    (SELECT count(*) FROM pragma_table_xinfo('sensor_samples', 'main')) = 4
                    AND (SELECT count(*) FROM pragma_table_xinfo('sensor_samples', 'main') WHERE hidden = 0 AND (
                        (name = 'hardware_id' AND type = 'TEXT' AND pk = 1)
                        OR (name = 'sensor_id' AND type = 'TEXT' AND pk = 2)
                        OR (name = 'observed_ticks' AND type = 'INTEGER' AND pk = 3)
                        OR (name = 'value' AND type = 'REAL' AND pk = 0)
                    )) = 4
                    AND (SELECT count(*) FROM pragma_table_xinfo('sensor_history_metadata', 'main')) = 2
                    AND (SELECT count(*) FROM pragma_table_xinfo('sensor_history_metadata', 'main') WHERE hidden = 0 AND (
                        (name = 'id' AND type = 'INTEGER' AND pk = 1)
                        OR (name = 'document' AND type = 'BLOB' AND pk = 0)
                    )) = 2
                    AND (SELECT count(*) FROM pragma_index_info('idx_sensor_samples_observed_ticks', 'main')) = 1
                    AND EXISTS (SELECT 1 FROM pragma_index_info('idx_sensor_samples_observed_ticks', 'main')
                                WHERE seqno = 0 AND name = 'observed_ticks');
                """;

            if (command.ExecuteScalar() is not long valid || valid != 1)
            {
                throw new InvalidDataException("The sensor-history database does not match the exported schema.");
            }
        }

        /// <summary>
        /// Combines static hardware definitions with the most recently recorded sensor values.
        /// </summary>
        /// <param name="connection">The open database connection.</param>
        /// <param name="snapshot">The stored hardware definitions.</param>
        /// <param name="latestTimestampUtc">The newest observation time.</param>
        /// <param name="cancellationToken">Cancels reading the latest observations.</param>
        /// <returns>A snapshot containing the latest recorded sensor values.</returns>
        private static HardwareMonitorSnapshot LoadLatestSnapshot(
            SqliteConnection connection,
            HardwareMonitorSnapshot snapshot,
            DateTime latestTimestampUtc,
            CancellationToken cancellationToken)
        {
            using var command = connection.CreateCommand();

            command.CommandText = """
                SELECT observed_ticks, value
                FROM main.sensor_samples
                WHERE hardware_id = $hardware AND sensor_id = $sensor
                ORDER BY observed_ticks DESC
                LIMIT 1;
                """;

            var hardwareParameter = command.Parameters.Add("$hardware", SqliteType.Text);
            var sensorParameter   = command.Parameters.Add("$sensor"  , SqliteType.Text);

            command.Prepare();

            // Query the newest observation for the supplied hardware and sensor identifiers.
            SensorHistoryPoint ReadLatest(string hardwareID, string sensorID)
            {
                cancellationToken.ThrowIfCancellationRequested();

                hardwareParameter.Value = hardwareID;
                sensorParameter  .Value = sensorID;

                using var reader = command.ExecuteReader();

                if (!reader.Read())
                {
                    return null;
                }

                double? value = reader.IsDBNull(1) ? null : reader.GetDouble(1);

                if (value.HasValue && (double.IsNaN(value.Value) || double.IsInfinity(value.Value)))
                {
                    throw new InvalidDataException("The sensor-history database contains a nonfinite observation.");
                }

                return new SensorHistoryPoint
                {
                    TimestampUtc = new DateTime(reader.GetInt64(0), DateTimeKind.Utc),
                    Value        = value,
                };
            }

            return new HardwareMonitorSnapshot
            {
                SnapshotRevision                 = snapshot.SnapshotRevision,
                SensorUpdateDurationMilliseconds = snapshot.SensorUpdateDurationMilliseconds,
                Hardware                         = snapshot.Hardware.Select(hardware => ApplyLatestValues(hardware, ReadLatest)).ToArray(),
                SMBusCandidates                  = snapshot.SMBusCandidates,
                ProviderDiagnostics              = snapshot.ProviderDiagnostics,
                DriverError                      = snapshot.DriverError,
                DriverAssemblyVersion            = snapshot.DriverAssemblyVersion,
                DriverHash                       = snapshot.DriverHash,
                TimestampUtc                     = latestTimestampUtc,
            };
        }

        /// <summary>
        /// Creates hardware and sensor models with the recorded values and timestamps.
        /// </summary>
        /// <param name="hardware">The stored hardware definition.</param>
        /// <param name="readLatest">Returns the newest reading, or null to keep the stored sensor values.</param>
        /// <returns>The hardware model with updated sensors and subhardware.</returns>
        private static HardwareModel ApplyLatestValues(
            HardwareModel hardware,
            Func<string, string, SensorHistoryPoint> readLatest)
        {
            return new HardwareModel
            {
                HardwareID   = hardware.HardwareID,
                Name         = hardware.Name,
                HardwareKind = hardware.HardwareKind,
                Manufacturer = hardware.Manufacturer,
                Model        = hardware.Model,
                SerialNumber = hardware.SerialNumber,
                Information  = hardware.Information,
                State        = hardware.State,
                Controls     = hardware.Controls,
                Sensors      = hardware.Sensors.Select(sensor =>
                {
                    var reading = readLatest(hardware.HardwareID, sensor.SensorID);

                    return new SensorModel
                    {
                        SensorID                = sensor.SensorID,
                        Name                    = sensor.Name,
                        SensorKind              = sensor.SensorKind,
                        Value                   = reading != null ? reading.Value : sensor.Value,
                        IsStale                 = sensor.IsStale,
                        LastValidValue          = sensor.LastValidValue,
                        StaleAfterMissingValues = sensor.StaleAfterMissingValues,
                        MissingValueStreak      = sensor.MissingValueStreak,
                        Unit                    = sensor.Unit,
                        TimestampUtc            = reading != null ? reading.TimestampUtc : sensor.TimestampUtc,
                    };
                }).ToArray(),
                SubHardware = hardware.SubHardware.Select(child => ApplyLatestValues(child, readLatest)).ToArray(),
            };
        }

        /// <summary>
        /// Opens a SQLite connection in the requested access mode.
        /// </summary>
        /// <param name="path">The SQLite file path.</param>
        /// <param name="mode">The access mode.</param>
        /// <returns>An open connection.</returns>
        private static SqliteConnection OpenConnection(string path, SqliteOpenMode mode)
        {
            var connection = new SqliteConnection(new SqliteConnectionStringBuilder
            {
                DataSource     = path,
                Mode           = mode,
                Pooling        = false,
                DefaultTimeout = mode == SqliteOpenMode.ReadOnly ? 3 : 30,
            }.ToString());

            connection.Open();

            return connection;
        }

        #endregion
    }
}
