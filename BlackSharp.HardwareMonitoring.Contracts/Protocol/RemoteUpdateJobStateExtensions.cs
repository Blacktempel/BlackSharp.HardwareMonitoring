// SPDX-License-Identifier: MPL-2.0

namespace BlackSharp.HardwareMonitoring.Contracts.Protocol
{
    /// <summary>
    /// Provides state classification operations for remote update jobs.
    /// </summary>
    public static class RemoteUpdateJobStateExtensions
    {
        #region Public

        /// <summary>
        /// Returns whether a remote update job is currently performing or awaiting update work.
        /// </summary>
        /// <param name="state">The state to classify.</param>
        /// <returns><see langword="true"/> when the job is active.</returns>
        public static bool IsActive(this RemoteUpdateJobState state)
        {
            return state is RemoteUpdateJobState.Checking
                         or RemoteUpdateJobState.WaitingForUser
                         or RemoteUpdateJobState.Downloading
                         or RemoteUpdateJobState.Verifying
                         or RemoteUpdateJobState.Applying
                         or RemoteUpdateJobState.Restarting;
        }

        #endregion
    }
}
