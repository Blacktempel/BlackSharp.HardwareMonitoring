// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitoring.Contracts.Protocol;
using System.Net;

namespace BlackSharp.HardwareMonitoring.Contracts.Tests.Protocol
{
    /// <summary>
    /// Verifies the behavior of hardware monitor host.
    /// </summary>
    [TestClass]
    public sealed class HardwareMonitorHostTests
    {
        #region Public

        /// <summary>
        /// Verifies that recognizes and normalizes loopback hosts.
        /// </summary>
        [TestMethod]
        public void RecognizesAndNormalizesLoopbackHosts()
        {
            // Act and assert
            Assert.AreEqual(IPAddress.Loopback.ToString(), HardwareMonitorProtocolDefaults.Localhost);

            Assert.IsTrue(HardwareMonitorHost.TryGetLoopbackAddress("localhost", out var localhost));
            Assert.AreEqual(IPAddress.Loopback.ToString(), localhost);

            Assert.IsTrue(HardwareMonitorHost.IsLoopback("127.0.0.1"));
            Assert.IsTrue(HardwareMonitorHost.IsLoopback("::1"));

            Assert.IsFalse(HardwareMonitorHost.IsLoopback("example.test"));
        }

        #endregion
    }
}
