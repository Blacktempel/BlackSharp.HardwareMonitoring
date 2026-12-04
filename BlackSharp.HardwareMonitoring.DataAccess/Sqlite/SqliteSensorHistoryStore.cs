// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitoring.Contracts.Export;
using Microsoft.Data.Sqlite;

namespace BlackSharp.HardwareMonitoring.DataAccess.Sqlite
{
    /// <summary>
    /// Provides the shared SQLite schema and sensor-history queries.
    /// </summary>
    public static class SqliteSensorHistoryStore
    {
        #region Public

        /// <summary>
        /// Reads the schema version stored in an open SQLite database.
        /// </summary>
        /// <param name="connection">The open database connection.</param>
        /// <returns>The schema version, or zero for an unversioned database.</returns>
        public static int ReadSchemaVersion(SqliteConnection connection)
        {
            if (connection == null)
            {
                throw new ArgumentNullException(nameof(connection));
            }

            using var command = connection.CreateCommand();
            command.CommandText = "PRAGMA user_version;";

            return Convert.ToInt32(command.ExecuteScalar());
        }

        /// <summary>
        /// Creates the sensor-history tables and records the current schema version.
        /// </summary>
        /// <param name="connection">The open writable database connection.</param>
        public static void CreateSchema(SqliteConnection connection)
        {
            if (connection == null)
            {
                throw new ArgumentNullException(nameof(connection));
            }

            using var command = connection.CreateCommand();

            command.CommandText = """
                CREATE TABLE IF NOT EXISTS sensor_samples (
                    hardware_id TEXT NOT NULL,
                    sensor_id TEXT NOT NULL,
                    observed_ticks INTEGER NOT NULL,
                    value REAL NULL,
                    PRIMARY KEY (hardware_id, sensor_id, observed_ticks)
                ) WITHOUT ROWID;
                CREATE INDEX IF NOT EXISTS idx_sensor_samples_observed_ticks
                    ON sensor_samples (observed_ticks);
                CREATE TABLE IF NOT EXISTS sensor_history_metadata (
                    id INTEGER PRIMARY KEY CHECK (id = 1),
                    document BLOB NOT NULL
                );
                """;
            command.ExecuteNonQuery();

            command.CommandText = $"PRAGMA user_version = {SensorHistoryDatabaseSchema.Version};";
            command.ExecuteNonQuery();
        }

        /// <summary>
        /// Reads sensor observations, selecting time-bucket boundaries and extrema when the sample limit is exceeded.
        /// </summary>
        /// <param name="connection">The open database connection.</param>
        /// <param name="hardwareID">The owning hardware identifier.</param>
        /// <param name="sensorID">The sensor identifier.</param>
        /// <param name="startUtc">The inclusive beginning of the UTC interval.</param>
        /// <param name="endUtc">The inclusive end of the UTC interval.</param>
        /// <param name="maximumSamples">The maximum number of returned points.</param>
        /// <param name="cancellationToken">Cancels the query.</param>
        /// <returns>Sensor readings in timestamp order.</returns>
        public static IReadOnlyList<SensorHistoryPoint> ReadSamples(
            SqliteConnection connection,
            string hardwareID,
            string sensorID,
            DateTime startUtc,
            DateTime endUtc,
            int maximumSamples,
            CancellationToken cancellationToken)
        {
            if (connection == null)
            {
                throw new ArgumentNullException(nameof(connection));
            }

            if (string.IsNullOrWhiteSpace(hardwareID) || string.IsNullOrWhiteSpace(sensorID)
             || startUtc.Kind != DateTimeKind.Utc || endUtc.Kind != DateTimeKind.Utc || endUtc < startUtc
             || maximumSamples <= 0)
            {
                throw new ArgumentException("The sensor-history query is invalid.");
            }

            cancellationToken.ThrowIfCancellationRequested();

            using var command = connection.CreateCommand();

            command.Parameters.AddWithValue("$hardware", hardwareID);
            command.Parameters.AddWithValue("$sensor", sensorID);
            command.Parameters.AddWithValue("$start", startUtc.Ticks);
            command.Parameters.AddWithValue("$end", endUtc.Ticks);

            using var countCommand = connection.CreateCommand();

            countCommand.CommandText = """
                SELECT COUNT(*) FROM sensor_samples
                WHERE hardware_id = $hardware AND sensor_id = $sensor
                  AND observed_ticks BETWEEN $start AND $end;
                """;
            countCommand.Parameters.AddWithValue("$hardware", hardwareID);
            countCommand.Parameters.AddWithValue("$sensor", sensorID);
            countCommand.Parameters.AddWithValue("$start", startUtc.Ticks);
            countCommand.Parameters.AddWithValue("$end", endUtc.Ticks);

            if ((long)countCommand.ExecuteScalar() <= maximumSamples)
            {
                command.CommandText = """
                    SELECT observed_ticks, value FROM sensor_samples
                    WHERE hardware_id = $hardware AND sensor_id = $sensor
                      AND observed_ticks BETWEEN $start AND $end
                    ORDER BY observed_ticks;
                    """;
            }
            else
            {
                // Retain the first, last, minimum, and maximum reading of each time bucket.
                // Include NULL values when ranking observations.
                var bucketTicks = Math.Max(1L, (endUtc.Ticks - startUtc.Ticks) / Math.Max(1, maximumSamples / 4));

                command.Parameters.AddWithValue("$bucketTicks", bucketTicks);
                command.Parameters.AddWithValue("$limit", maximumSamples);
                command.CommandText = """
                    WITH samples AS (
                        SELECT observed_ticks, value,
                               (observed_ticks - $start) / $bucketTicks AS bucket
                        FROM sensor_samples
                        WHERE hardware_id = $hardware AND sensor_id = $sensor
                          AND observed_ticks BETWEEN $start AND $end
                    ), ranked AS (
                        SELECT observed_ticks, value,
                               ROW_NUMBER() OVER (PARTITION BY bucket ORDER BY observed_ticks) AS first_rank,
                               ROW_NUMBER() OVER (PARTITION BY bucket ORDER BY observed_ticks DESC) AS last_rank,
                               ROW_NUMBER() OVER (PARTITION BY bucket ORDER BY value) AS low_rank,
                               ROW_NUMBER() OVER (PARTITION BY bucket ORDER BY value DESC) AS high_rank
                        FROM samples
                    )
                    SELECT observed_ticks, value FROM ranked
                    WHERE first_rank = 1 OR last_rank = 1 OR low_rank = 1 OR high_rank = 1
                    ORDER BY observed_ticks LIMIT $limit;
                    """;
            }

            using var reader = command.ExecuteReader();
            var points = new List<SensorHistoryPoint>();

            while (reader.Read())
            {
                cancellationToken.ThrowIfCancellationRequested();

                double? value = reader.IsDBNull(1) ? null : reader.GetDouble(1);

                if (value.HasValue && (double.IsNaN(value.Value) || double.IsInfinity(value.Value)))
                {
                    throw new InvalidDataException("The sensor-history database contains a nonfinite observation.");
                }

                points.Add(new SensorHistoryPoint
                {
                    TimestampUtc = new DateTime(reader.GetInt64(0), DateTimeKind.Utc),
                    Value        = value,
                });
            }

            return points;
        }

        #endregion
    }
}
