// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitoring.Contracts.Configuration;
using BlackSharp.HardwareMonitoring.Contracts.Telemetry;
using System.Text.Json;

namespace BlackSharp.HardwareMonitoring.Contracts.Tests.Configuration
{
    /// <summary>
    /// Verifies category-specific hardware update interval configuration.
    /// </summary>
    [TestClass]
    public sealed class HardwareCategoryUpdateIntervalsTests
    {
        /// <summary>
        /// Verifies that every supported category can be set, cloned, compared, and serialized independently.
        /// </summary>
        [TestMethod]
        public void EveryHardwareCategoryRoundTripsAndParticipatesInComparison()
        {
            // Arrange
            var intervals = new HardwareCategoryUpdateIntervals();

            for (int index = 0; index < HardwareCategoryUpdateIntervals.HardwareKinds.Count; ++index)
            {
                intervals.SetInterval(
                    HardwareCategoryUpdateIntervals.HardwareKinds[index],
                    TimeSpan.FromMilliseconds(100 + index));
            }

            var clone = intervals.Clone();

            // Act and assert
            Assert.IsTrue(HardwareCategoryUpdateIntervals.AreEquivalent(intervals, clone));
            Assert.AreEqual(TimeSpan.FromMilliseconds(100), intervals.GetMinimumInterval(TimeSpan.FromSeconds(1)));

            var json         = JsonSerializer.Serialize(intervals);
            var deserialized = JsonSerializer.Deserialize<HardwareCategoryUpdateIntervals>(json);

            Assert.IsNotNull(deserialized);
            Assert.IsTrue(HardwareCategoryUpdateIntervals.AreEquivalent(intervals, deserialized));

            clone.SetInterval(HardwareKind.CPU, null);

            Assert.IsFalse(HardwareCategoryUpdateIntervals.AreEquivalent(intervals, clone));
            Assert.IsNull(clone.GetInterval(HardwareKind.CPU));
        }

        /// <summary>
        /// Verifies default and invalid-category behavior.
        /// </summary>
        [TestMethod]
        public void DefaultsAndUnsupportedHardwareKindsAreHandledExplicitly()
        {
            // Arrange
            var intervals = HardwareCategoryUpdateIntervals.CloneOrDefault(null);

            // Act and assert
            Assert.IsTrue(HardwareCategoryUpdateIntervals.AreEquivalent(null, intervals));

            Assert.AreEqual(TimeSpan.FromSeconds(2), intervals.GetMinimumInterval(TimeSpan.FromSeconds(2)));

            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => intervals.GetInterval(HardwareKind.Unknown));
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(
                () => intervals.SetInterval(HardwareKind.Unknown, TimeSpan.FromSeconds(1)));
        }
    }
}
