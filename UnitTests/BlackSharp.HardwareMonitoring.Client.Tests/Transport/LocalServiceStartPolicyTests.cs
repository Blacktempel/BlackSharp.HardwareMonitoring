// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitoring.Client.Transport;
using BlackSharp.HardwareMonitoring.Contracts.Configuration;

namespace BlackSharp.HardwareMonitoring.Client.Tests.Transport
{
    /// <summary>
    /// Verifies which connections can request a local service launch.
    /// </summary>
    [TestClass]
    public sealed class LocalServiceStartPolicyTests
    {
        #region Public

        /// <summary>
        /// Checks that an established endpoint uses direct reconnects. A new local endpoint can request startup.
        /// </summary>
        [TestMethod]
        public void EstablishedLocalEndpointDoesNotRequestAnotherLaunch()
        {
            // Arrange
            var established = new HardwareMonitorConnectionOptions { UseLocalTransport = true, Port = 10101 };
            var same        = established.Clone();
            var otherPort   = new HardwareMonitorConnectionOptions { UseLocalTransport = true, Port = 10102 };

            var otherApp    = new HardwareMonitorConnectionOptions
            {
                UseLocalTransport           = true,
                Port                        = established.Port,
                LocalTransportApplicationID = "Other",
            };

            var remote = new HardwareMonitorConnectionOptions { UseLocalTransport = false, Port = established.Port };

            // Act
            var initialConnect = TcpHardwareMonitorClient.IsReconnectToEstablishedLocalEndpoint(same, null);
            var localReconnect = TcpHardwareMonitorClient.IsReconnectToEstablishedLocalEndpoint(same, established);
            var otherPortMatch = TcpHardwareMonitorClient.IsReconnectToEstablishedLocalEndpoint(otherPort, established);
            var otherAppMatch  = TcpHardwareMonitorClient.IsReconnectToEstablishedLocalEndpoint(otherApp, established);
            var remoteMatch    = TcpHardwareMonitorClient.IsReconnectToEstablishedLocalEndpoint(remote, established);

            // Assert
            Assert.IsFalse(initialConnect);
            Assert.IsTrue(localReconnect);
            Assert.IsFalse(otherPortMatch);
            Assert.IsFalse(otherAppMatch);
            Assert.IsFalse(remoteMatch);
        }

        #endregion
    }
}
