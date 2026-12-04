// SPDX-License-Identifier: MPL-2.0

namespace BlackSharp.HardwareMonitoring.Contracts.Protocol
{
    /// <summary>
    /// Provides the remote update request implementation used by the hardware monitoring system.
    /// </summary>
    public sealed class RemoteUpdateRequest
    {
        #region Properties

        /// <summary>
        /// Gets or sets the client request identifier.
        /// </summary>
        public string ClientRequestID { get; init; } = string.Empty;

        /// <summary>
        /// Gets or sets the job identifier.
        /// </summary>
        public string JobID { get; init; } = string.Empty;

        /// <summary>
        /// Gets or sets the repair.
        /// </summary>
        public bool Repair { get; init; }

        /// <summary>
        /// Gets or sets a value indicating whether r cancellation timeout seconds is enabled.
        /// </summary>
        public int UserCancellationTimeoutSeconds { get; init; } = 30;

        #endregion
    }
}
