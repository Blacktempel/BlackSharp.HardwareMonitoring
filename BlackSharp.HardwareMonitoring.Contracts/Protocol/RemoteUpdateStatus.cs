// SPDX-License-Identifier: MPL-2.0

namespace BlackSharp.HardwareMonitoring.Contracts.Protocol
{
    /// <summary>
    /// Provides the remote update status implementation used by the hardware monitoring system.
    /// </summary>
    public sealed class RemoteUpdateStatus
    {
        #region Properties

        /// <summary>
        /// Gets or sets the job identifier.
        /// </summary>
        public string JobID { get; init; } = string.Empty;

        /// <summary>
        /// Gets or sets the client request identifier.
        /// </summary>
        public string ClientRequestID { get; init; } = string.Empty;

        /// <summary>
        /// Gets or sets the state.
        /// </summary>
        public RemoteUpdateJobState State { get; init; }

        /// <summary>
        /// Gets or sets the progress percent.
        /// </summary>
        public double? ProgressPercent { get; init; }

        /// <summary>
        /// Gets or sets the message.
        /// </summary>
        public string Message { get; init; } = string.Empty;

        /// <summary>
        /// Gets or sets the current version.
        /// </summary>
        public string CurrentVersion { get; init; } = string.Empty;

        /// <summary>
        /// Gets or sets the available version.
        /// </summary>
        public string AvailableVersion { get; init; } = string.Empty;

        /// <summary>
        /// Gets or sets the repair.
        /// </summary>
        public bool Repair { get; init; }

        /// <summary>
        /// Gets or sets a value indicating whether cancel can be performed.
        /// </summary>
        public bool CanCancel { get; init; }

        /// <summary>
        /// Gets or sets the updated at.
        /// </summary>
        public DateTimeOffset UpdatedAt { get; init; } = DateTimeOffset.UtcNow;

        #endregion
    }
}
