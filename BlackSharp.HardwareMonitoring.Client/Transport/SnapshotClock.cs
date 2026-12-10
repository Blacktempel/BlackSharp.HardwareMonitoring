// SPDX-License-Identifier: MPL-2.0

using System.Diagnostics;

namespace BlackSharp.HardwareMonitoring.Client.Transport
{
    /// <summary>
    /// Supplies timestamps for hardware snapshots.
    /// </summary>
    internal class SnapshotClock
    {
        #region Fields

        /// <summary>
        /// Measures elapsed time from a shared origin.
        /// </summary>
        private static readonly Stopwatch s_stopwatch = Stopwatch.StartNew();

        #endregion

        #region Properties

        /// <summary>
        /// Gets the time elapsed since the clock's origin.
        /// </summary>
        public virtual TimeSpan Elapsed => s_stopwatch.Elapsed;

        #endregion
    }
}
