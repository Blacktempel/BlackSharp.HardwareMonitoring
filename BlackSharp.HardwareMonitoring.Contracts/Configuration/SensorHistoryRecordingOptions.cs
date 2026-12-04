// SPDX-License-Identifier: MPL-2.0

namespace BlackSharp.HardwareMonitoring.Contracts.Configuration
{
    /// <summary>
    /// Configures optional, service-side recording of long-term sensor history.
    /// </summary>
    public sealed class SensorHistoryRecordingOptions
    {
        #region Fields

        /// <summary>
        /// Defines the built-in storage provider identifier.
        /// </summary>
        public const string SQLiteProviderID = "sqlite";

        /// <summary>
        /// Defines the default interval between recorded snapshots.
        /// </summary>
        public static readonly TimeSpan DefaultSamplingInterval = TimeSpan.FromSeconds(30);

        /// <summary>
        /// Defines the default age limit for recorded observations.
        /// </summary>
        public static readonly TimeSpan DefaultRetention = TimeSpan.FromDays(7);

        /// <summary>
        /// Defines the shortest supported custom recording interval.
        /// </summary>
        public static readonly TimeSpan MinimumSamplingInterval = TimeSpan.FromMilliseconds(100);

        /// <summary>
        /// Defines the longest supported custom recording interval.
        /// </summary>
        public static readonly TimeSpan MaximumSamplingInterval = TimeSpan.FromHours(1);

        /// <summary>
        /// Defines the shortest supported retention period.
        /// </summary>
        public static readonly TimeSpan MinimumRetention = TimeSpan.FromHours(1);

        /// <summary>
        /// Defines the longest supported retention period.
        /// </summary>
        public static readonly TimeSpan MaximumRetention = TimeSpan.FromDays(365);

        #endregion

        #region Properties

        /// <summary>
        /// Gets or sets whether the service records persistent sensor history.
        /// </summary>
        public bool Enabled { get; set; }

        /// <summary>
        /// Gets or sets the registered storage provider identifier.
        /// </summary>
        public string ProviderID { get; set; } = SQLiteProviderID;

        /// <summary>
        /// Gets or sets whether recording uses the service's normal update interval.
        /// </summary>
        public bool FollowServiceUpdateInterval { get; set; } = true;

        /// <summary>
        /// Gets or sets the minimum interval between recorded snapshots when a custom interval is selected.
        /// </summary>
        public TimeSpan SamplingInterval { get; set; } = DefaultSamplingInterval;

        /// <summary>
        /// Gets or sets how long recorded observations remain available.
        /// </summary>
        public TimeSpan Retention { get; set; } = DefaultRetention;

        /// <summary>
        /// Gets or sets an optional SQLite database path relative to the service configuration directory.
        /// </summary>
        public string SQLiteDatabasePath { get; set; } = string.Empty;

        #endregion
    }
}
