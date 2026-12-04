// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitoring.Contracts.Configuration;
using BlackSharp.HardwareMonitoring.Contracts.Protocol;
using BlackSharp.HardwareMonitoring.Contracts.Telemetry;
using System.Text.Json;

namespace BlackSharp.HardwareMonitoring.Contracts.Tests.Configuration
{
    /// <summary>
    /// Verifies provider rediscovery interval persistence and validation.
    /// </summary>
    [TestClass]
    public sealed class HardwareProviderRediscoveryIntervalsTests
    {
        #region Public

        /// <summary>
        /// Verifies that discovery overrides round-trip.
        /// </summary>
        [TestMethod]
        public void ProviderIntervalsRoundTripWithSubscriptionOptions()
        {
            // Arrange
            var options = new HardwareMonitorSubscriptionOptions
            {
                UpdateInterval  = TimeSpan.FromSeconds(1),
                HardwareOptions = new HardwareMonitorHardwareOptions
                {
                    ProviderRediscoveryIntervals = new HardwareProviderRediscoveryIntervals
                    {
                        GPU    = TimeSpan.FromSeconds(5),
                        Memory = TimeSpan.FromSeconds(10),
                    },
                },
            };

            // Act
            var copy = JsonSerializer.Deserialize<HardwareMonitorSubscriptionOptions>(JsonSerializer.Serialize(options));

            var clone = copy.HardwareOptions.Clone();
            clone.ProviderRediscoveryIntervals.Memory = null;

            // Assert
            Assert.AreEqual(TimeSpan.FromSeconds(2), copy.GetEffectiveRediscoveryInterval());
            Assert.AreEqual(TimeSpan.FromSeconds(5), copy.HardwareOptions.ProviderRediscoveryIntervals.GPU);
            Assert.AreEqual(TimeSpan.FromSeconds(10), copy.HardwareOptions.ProviderRediscoveryIntervals.Memory);

            Assert.IsNull(copy.HardwareOptions.ProviderRediscoveryIntervals.Battery);

            Assert.IsTrue(HardwareMonitorHardwareOptions.AreEquivalent(options.HardwareOptions, copy.HardwareOptions));
            Assert.IsFalse(HardwareMonitorHardwareOptions.AreEquivalent(clone, copy.HardwareOptions));
        }

        /// <summary>
        /// Verifies that automatic rediscovery uses the provider default.
        /// </summary>
        /// <param name="kind">The hardware kind to check.</param>
        /// <param name="expectedMilliseconds">The expected default interval in milliseconds.</param>
        [TestMethod]
        [DataRow(HardwareKind.Battery, 6000)]
        [DataRow(HardwareKind.Chipset, 16000)]
        [DataRow(HardwareKind.GPU, 8000)]
        [DataRow(HardwareKind.Memory, 18000)]
        [DataRow(HardwareKind.PowerMonitor, 12000)]
        [DataRow(HardwareKind.UPS, 20000)]
        public void AutomaticRediscoveryUsesProviderDefault(HardwareKind kind, int expectedMilliseconds)
        {
            // Arrange
            var options = new HardwareMonitorHardwareOptions();

            // Act
            var effectiveOptions = HardwareMonitorHardwareOptions.CloneWithProviderRediscoveryDefaults(options, null);

            // Assert
            Assert.AreEqual(TimeSpan.FromMilliseconds(expectedMilliseconds), effectiveOptions.ProviderRediscoveryIntervals.GetInterval(kind));

            Assert.IsNull(options.ProviderRediscoveryIntervals.GetInterval(kind));
        }

        /// <summary>
        /// Verifies that explicit intervals take precedence over automatic defaults.
        /// </summary>
        /// <param name="isGlobalConfigured">Whether a global interval is configured.</param>
        /// <param name="globalMilliseconds">The global interval to use when configured.</param>
        [TestMethod]
        [DataRow(false, 0)]
        [DataRow(true, 0)]
        [DataRow(true, 5000)]
        public void ExplicitRediscoveryIntervalsTakePrecedence(bool isGlobalConfigured, int globalMilliseconds)
        {
            // Arrange
            var customMemoryInterval = TimeSpan.FromSeconds(9);

            var options = new HardwareMonitorHardwareOptions
            {
                ProviderRediscoveryIntervals = new HardwareProviderRediscoveryIntervals
                {
                    Memory = customMemoryInterval,
                },
            };

            TimeSpan? globalInterval         = isGlobalConfigured ? TimeSpan.FromMilliseconds(globalMilliseconds) : null;
            TimeSpan? defaultBatteryInterval = isGlobalConfigured ? null : TimeSpan.FromSeconds(6);

            // Act
            var effectiveOptions = HardwareMonitorHardwareOptions.CloneWithProviderRediscoveryDefaults(options, globalInterval);

            // Assert
            Assert.AreEqual(customMemoryInterval, effectiveOptions.ProviderRediscoveryIntervals.Memory);
            Assert.AreEqual(defaultBatteryInterval, effectiveOptions.ProviderRediscoveryIntervals.Battery);

            Assert.IsNull(options.ProviderRediscoveryIntervals.Battery);
        }

        /// <summary>
        /// Verifies that a non-periodic category never receives a rediscovery interval.
        /// </summary>
        [TestMethod]
        public void NonPeriodicCategoryCannotAcquireARediscoveryInterval()
        {
            // Arrange
            var intervals = new HardwareProviderRediscoveryIntervals
            {
                Memory = TimeSpan.FromSeconds(9),
            };

            // Act and assert
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => intervals.SetInterval(HardwareKind.CPU, TimeSpan.FromSeconds(20)));
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => HardwareProviderRediscoveryIntervals.GetDefaultInterval(HardwareKind.CPU));
            Assert.IsNull(intervals.GetInterval(HardwareKind.CPU));
            Assert.AreEqual(TimeSpan.FromSeconds(9), intervals.Memory);
        }

        /// <summary>
        /// Verifies that custom values below the minimum interval are rejected.
        /// </summary>
        [TestMethod]
        public void ProviderIntervalBelowMinimumIsRejected()
        {
            // Arrange
            var intervals = new HardwareProviderRediscoveryIntervals();

            // Act
            intervals.SetInterval(HardwareKind.Battery, TimeSpan.FromMilliseconds(99));

            // Assert
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(intervals.Validate);
        }

        #endregion
    }
}
