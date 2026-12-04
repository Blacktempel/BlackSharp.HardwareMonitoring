// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitoring.Contracts.Protocol;

namespace BlackSharp.HardwareMonitoring.Contracts.Tests.Protocol
{
    /// <summary>
    /// Verifies the behavior of remote update job state extensions.
    /// </summary>
    [TestClass]
    public class RemoteUpdateJobStateExtensionsTests
    {
        #region Public

        /// <summary>
        /// Verifies that is active.
        /// </summary>
        [TestMethod]
        public void IsActive()
        {
            // Arrange
            var activeStates = new[]
            {
                RemoteUpdateJobState.Checking,
                RemoteUpdateJobState.WaitingForUser,
                RemoteUpdateJobState.Downloading,
                RemoteUpdateJobState.Verifying,
                RemoteUpdateJobState.Applying,
                RemoteUpdateJobState.Restarting,
            };

            var inactiveStates = new[]
            {
                RemoteUpdateJobState.None,
                RemoteUpdateJobState.UpdateAvailable,
                RemoteUpdateJobState.Completed,
                RemoteUpdateJobState.NoUpdate,
                RemoteUpdateJobState.Canceled,
                RemoteUpdateJobState.Failed,
            };

            // Act and assert
            Assert.IsTrue(activeStates.All(state => state.IsActive()));
            Assert.IsTrue(inactiveStates.All(state => !state.IsActive()));
        }

        #endregion
    }
}
