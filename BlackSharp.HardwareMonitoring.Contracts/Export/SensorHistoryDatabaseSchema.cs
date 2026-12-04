// SPDX-License-Identifier: MPL-2.0

namespace BlackSharp.HardwareMonitoring.Contracts.Export
{
    /// <summary>
    /// Defines the SQLite format shared by recorded and exported sensor history.
    /// </summary>
    public static class SensorHistoryDatabaseSchema
    {
        #region Constants

        /// <summary>
        /// Identifies the supported SQLite schema.
        /// </summary>
        public const int Version = 1;

        #endregion
    }
}
