// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitoring.Contracts.Protocol;

namespace BlackSharp.HardwareMonitoring.Service.Updates
{
    /// <summary>
    /// Defines the contract for remote update launcher operations.
    /// </summary>
    public interface IRemoteUpdateLauncher
    {
        #region Public

        /// <summary>
        /// Processes check async for the remote update launcher component.
        /// </summary>
        /// <param name="request">The request used by the operation.</param>
        /// <param name="cancellationToken">A token that signals when the operation should be canceled.</param>
        /// <returns>The value produced by check async.</returns>
        Task<RemoteUpdateStatus> CheckAsync(RemoteUpdateRequest request, CancellationToken cancellationToken);

        /// <summary>
        /// Processes launch async for the remote update launcher component.
        /// </summary>
        /// <param name="request">The request used by the operation.</param>
        /// <param name="jobID">The job identifier.</param>
        /// <param name="cancellationToken">A token that signals when the operation should be canceled.</param>
        /// <returns>The value produced by launch async.</returns>
        Task LaunchAsync(RemoteUpdateRequest request, string jobID, CancellationToken cancellationToken);

        /// <summary>
        /// Determines whether cel async.
        /// </summary>
        /// <param name="jobID">The job identifier.</param>
        /// <param name="cancellationToken">A token that signals when the operation should be canceled.</param>
        /// <returns>
        /// <see langword="true"/> when the requested condition is satisfied; otherwise, <see langword="false"/>.
        /// </returns>
        Task<bool> CancelAsync(string jobID, CancellationToken cancellationToken);

        #endregion
    }
}
