// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitoring.Contracts.Protocol;

namespace BlackSharp.HardwareMonitoring.Contracts.Tests.Protocol
{
    /// <summary>
    /// Verifies the behavior of hardware monitor subscription options.
    /// </summary>
    [TestClass]
    public class HardwareMonitorSubscriptionOptionsTests
    {
        #region Public

        /// <summary>
        /// Verifies that default rediscovery interval is twice update interval.
        /// </summary>
        [TestMethod]
        public void GetEffectiveRediscoveryInterval_DefaultIsTwiceUpdateInterval()
        {
            // Arrange
            var options = new HardwareMonitorSubscriptionOptions();

            // Act and assert
            Assert.AreEqual(
                TimeSpan.FromTicks(options.UpdateInterval.Ticks * 2),
                options.GetEffectiveRediscoveryInterval());
        }

        /// <summary>
        /// Verifies that effective rediscovery interval uses current update interval.
        /// </summary>
        [TestMethod]
        public void EffectiveRediscoveryIntervalUsesCurrentUpdateInterval()
        {
            // Act
            var options = new HardwareMonitorSubscriptionOptions
            {
                UpdateInterval = TimeSpan.FromMilliseconds(750),
            };

            // Assert
            Assert.AreEqual(TimeSpan.FromMilliseconds(1500), options.GetEffectiveRediscoveryInterval());
        }

        /// <summary>
        /// Verifies that explicit rediscovery interval overrides default calculation.
        /// </summary>
        [TestMethod]
        public void ExplicitRediscoveryIntervalOverridesDefaultCalculation()
        {
            // Act
            var options = new HardwareMonitorSubscriptionOptions
            {
                UpdateInterval      = TimeSpan.FromSeconds(10),
                RediscoveryInterval = TimeSpan.FromMilliseconds(500),
            };

            // Assert
            Assert.AreEqual(TimeSpan.FromMilliseconds(500), options.GetEffectiveRediscoveryInterval());
        }

        #endregion
    }
}
