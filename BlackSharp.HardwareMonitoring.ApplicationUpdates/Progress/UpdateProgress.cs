// SPDX-License-Identifier: MPL-2.0

namespace BlackSharp.HardwareMonitoring.ApplicationUpdates.Progress
{
    /// <summary>
    /// Represents update progress data.
    /// </summary>
    /// <param name="Kind">The kind used by the operation.</param>
    /// <param name="Status">The status used by the operation.</param>
    /// <param name="Percent">The percent used by the operation.</param>
    public sealed record UpdateProgress(UpdateProgressKind Kind, string Status, double? Percent)
    {
        #region Public

        /// <summary>
        /// Processes indeterminate for the update progress component.
        /// </summary>
        /// <param name="kind">The kind used by the operation.</param>
        /// <param name="status">The status used by the operation.</param>
        /// <returns>The value produced by indeterminate.</returns>
        public static UpdateProgress Indeterminate(UpdateProgressKind kind, string status)
        {
            return new UpdateProgress(kind, status, null);
        }

        /// <summary>
        /// Processes with percent for the update progress component.
        /// </summary>
        /// <param name="kind">The kind used by the operation.</param>
        /// <param name="status">The status used by the operation.</param>
        /// <param name="percent">The percent used by the operation.</param>
        /// <returns>The value produced by with percent.</returns>
        public static UpdateProgress WithPercent(UpdateProgressKind kind, string status, double percent)
        {
            return new UpdateProgress(kind, status, Math.Min(Math.Max(percent, 0.0), 100.0));
        }

        #endregion
    }
}
