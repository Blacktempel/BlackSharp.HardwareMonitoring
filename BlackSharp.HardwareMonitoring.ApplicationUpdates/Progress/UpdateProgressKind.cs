// SPDX-License-Identifier: MPL-2.0

namespace BlackSharp.HardwareMonitoring.ApplicationUpdates.Progress
{
    /// <summary>
    /// Defines the supported update progress kind values.
    /// </summary>
    public enum UpdateProgressKind
    {
        /// <summary>
        /// Identifies the checking update progress kind option.
        /// </summary>
        Checking,

        /// <summary>
        /// Identifies the downloading update progress kind option.
        /// </summary>
        Downloading,

        /// <summary>
        /// Identifies the extracting update progress kind option.
        /// </summary>
        Extracting,

        /// <summary>
        /// Identifies the verifying update progress kind option.
        /// </summary>
        Verifying,

        /// <summary>
        /// Identifies the replacing update progress kind option.
        /// </summary>
        Replacing,

        /// <summary>
        /// Identifies the cleaning up update progress kind option.
        /// </summary>
        CleaningUp,

        /// <summary>
        /// Identifies the completed update progress kind option.
        /// </summary>
        Completed,
    }
}
