// SPDX-License-Identifier: MPL-2.0

namespace BlackSharp.HardwareMonitoring.Contracts.Protocol
{
    /// <summary>
    /// Defines the contract for remote update client operations.
    /// </summary>
    public interface IRemoteUpdateClient
    {
        #region Public

        /// <summary>
        /// Processes check async for the remote update client component.
        /// </summary>
        /// <param name="repair">The repair used by the operation.</param>
        /// <param name="cancellationToken">A token that signals when the operation should be canceled.</param>
        /// <returns>The value produced by check async.</returns>
        Task<RemoteUpdateStatus> CheckAsync(bool repair, CancellationToken cancellationToken);

        /// <summary>
        /// Retrieves status async.
        /// </summary>
        /// <param name="cancellationToken">A token that signals when the operation should be canceled.</param>
        /// <returns>The requested status async.</returns>
        Task<RemoteUpdateStatus> GetStatusAsync(CancellationToken cancellationToken);

        /// <summary>
        /// Starts async.
        /// </summary>
        /// <param name="clientRequestID">The client request identifier.</param>
        /// <param name="repair">The repair used by the operation.</param>
        /// <param name="cancellationToken">A token that signals when the operation should be canceled.</param>
        /// <param name="userCancellationTimeoutSeconds">
        /// The user cancellation timeout seconds used by the operation.
        /// </param>
        /// <returns>The value produced by start async.</returns>
        Task<RemoteUpdateStatus> StartAsync(
            string clientRequestID,
            bool repair,
            CancellationToken cancellationToken,
            int userCancellationTimeoutSeconds = 30);

        /// <summary>
        /// Determines whether cel async.
        /// </summary>
        /// <param name="jobID">The job identifier.</param>
        /// <param name="cancellationToken">A token that signals when the operation should be canceled.</param>
        /// <returns>The value produced by cancel async.</returns>
        Task<RemoteUpdateStatus> CancelAsync(string jobID, CancellationToken cancellationToken);

        #endregion
    }
}
