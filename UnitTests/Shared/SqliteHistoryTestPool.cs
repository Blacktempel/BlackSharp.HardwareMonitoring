// SPDX-License-Identifier: MPL-2.0

using Microsoft.Data.Sqlite;

namespace BlackSharp.HardwareMonitoring.Tests
{
    /// <summary>
    /// Clears pooled connections for an individual history test database.
    /// </summary>
    internal static class SqliteHistoryTestPool
    {
        #region Internal

        /// <summary>
        /// Clears the pool keyed by the history repository's connection string.
        /// </summary>
        /// <param name="databasePath">The path of the test database.</param>
        internal static void Clear(string databasePath)
        {
            var connectionString = new SqliteConnectionStringBuilder
            {
                DataSource = Path.GetFullPath(databasePath),
                Mode       = SqliteOpenMode.ReadWriteCreate,
                Cache      = SqliteCacheMode.Shared,
                Pooling    = true,
            }.ToString();

            using var connection = new SqliteConnection(connectionString);
            SqliteConnection.ClearPool(connection);
        }

        #endregion
    }
}
