// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitoring.Contracts.Configuration;
using System.Text.Json;

namespace BlackSharp.HardwareMonitoring.Contracts.Tests.Configuration
{
    /// <summary>
    /// Verifies the behavior of hardware monitor hardware options.
    /// </summary>
    [TestClass]
    public sealed class HardwareMonitorHardwareOptionsTests
    {
        #region Public

        /// <summary>
        /// Verifies the independent defaults for stale marking and missing-sensor removal.
        /// </summary>
        [TestMethod]
        public void DefaultSensorLifecycleThresholdsAreIndependent()
        {
            // Arrange
            var options = new HardwareMonitorHardwareOptions();

            // Act
            var clone = options.Clone();

            // Assert
            Assert.AreEqual(50, options.MissingSensorValueRemovalThreshold);
            Assert.AreEqual(50, clone.MissingSensorValueRemovalThreshold);
            Assert.AreEqual(5, options.MissingSensorValueStaleThreshold);
            Assert.AreEqual(5, clone.MissingSensorValueStaleThreshold);
        }

        /// <summary>
        /// Verifies that a configured stale threshold survives configuration serialization.
        /// </summary>
        [TestMethod]
        public void StaleThresholdSurvivesJsonRoundTrip()
        {
            // Arrange
            var options = new HardwareMonitorHardwareOptions
            {
                MissingSensorValueRemovalThreshold = 50,
                MissingSensorValueStaleThreshold   = 7,
            };

            // Act
            var restored = JsonSerializer.Deserialize<HardwareMonitorHardwareOptions>(JsonSerializer.Serialize(options));

            // Assert
            Assert.IsNotNull(restored);

            Assert.AreEqual(50, restored.MissingSensorValueRemovalThreshold);
            Assert.AreEqual(7, restored.MissingSensorValueStaleThreshold);
        }

        /// <summary>
        /// Verifies that ACPI discovery is independently configurable and included in option equality.
        /// </summary>
        [TestMethod]
        public void Clone_ACPIIsIndependentFromOtherHardware()
        {
            // Arrange
            var options = new HardwareMonitorHardwareOptions();

            // Act
            options.IncludeOther = false;
            var clone = options.Clone();

            // Assert
            Assert.IsTrue(options.IncludeACPI);
            Assert.IsTrue(clone.IncludeACPI);
            Assert.IsTrue(HardwareMonitorHardwareOptions.AreEquivalent(options, clone));

            // Act
            clone.IncludeACPI = false;

            // Assert
            Assert.IsFalse(HardwareMonitorHardwareOptions.AreEquivalent(options, clone));
        }

        /// <summary>
        /// Verifies that experimental memory SMBus probing is disabled by default and participates in equality.
        /// </summary>
        [TestMethod]
        public void Clone_UnknownMemorySMBusProbingRequiresOptIn()
        {
            var options = new HardwareMonitorHardwareOptions();

            Assert.IsFalse(options.ProbeUnknownMemorySMBusControllers);

            options.ProbeUnknownMemorySMBusControllers = true;

            var clone = options.Clone();

            Assert.IsTrue(clone.ProbeUnknownMemorySMBusControllers);
            Assert.IsTrue(HardwareMonitorHardwareOptions.AreEquivalent(options, clone));

            clone.ProbeUnknownMemorySMBusControllers = false;
            Assert.IsFalse(HardwareMonitorHardwareOptions.AreEquivalent(options, clone));
        }

        /// <summary>
        /// Verifies that network adapter filters are enabled by default and cloned.
        /// </summary>
        [TestMethod]
        public void Clone_NetworkAdapterFiltersAreEnabledByDefaultAndCloned()
        {
            // Arrange
            var options = new HardwareMonitorHardwareOptions();

            // Act and assert
            Assert.IsTrue(options.ExcludeInactiveNetworkAdapters);
            Assert.IsTrue(options.ExcludeVirtualNetworkAdapters);
            Assert.IsTrue(options.ExcludeHiddenOrFilterNetworkAdapters);

            options.ExcludeInactiveNetworkAdapters       = false;
            options.ExcludeVirtualNetworkAdapters        = false;
            options.ExcludeHiddenOrFilterNetworkAdapters = false;

            var clone = options.Clone();

            Assert.IsFalse(clone.ExcludeInactiveNetworkAdapters);
            Assert.IsFalse(clone.ExcludeVirtualNetworkAdapters);
            Assert.IsFalse(clone.ExcludeHiddenOrFilterNetworkAdapters);
        }

        /// <summary>
        /// Verifies that storage is enabled by default and storage options are cloned.
        /// </summary>
        [TestMethod]
        public void Clone_StorageIsEnabledByDefaultAndStorageOptionsAreCloned()
        {
            // Arrange
            var options = new HardwareMonitorHardwareOptions();

            // Act and assert
            Assert.IsTrue(options.IncludeStorage);
            Assert.IsFalse(options.IncludeStorageSpaces);
            Assert.IsFalse(options.ExcludeUsbDevices);
            Assert.IsTrue(options.IncludeOther);

            Assert.AreEqual(
                HardwareMonitorHardwareOptions.DefaultSmartUpdateCycleInterval,
                options.SmartUpdateCycleInterval);
            Assert.AreEqual(10, options.SmartUpdateCycleInterval);

            options.IncludeStorage           = false;
            options.IncludeStorageSpaces     = true;
            options.ExcludeUsbDevices        = true;
            options.IncludeOther             = false;
            options.SmartUpdateCycleInterval = 7;

            var clone = options.Clone();

            Assert.IsFalse(clone.IncludeStorage);
            Assert.IsTrue(clone.IncludeStorageSpaces);
            Assert.IsTrue(clone.ExcludeUsbDevices);
            Assert.IsFalse(clone.IncludeOther);

            Assert.AreEqual(7, clone.SmartUpdateCycleInterval);
        }

        /// <summary>
        /// Verifies USB exclusion survives JSON persistence and changes invalidate the active hardware configuration.
        /// </summary>
        /// <param name="excluded">The USB-exclusion setting to persist.</param>
        [TestMethod]
        [DataRow(false)]
        [DataRow(true)]
        public void UsbExclusionIsPersistedAndCompared(bool excluded)
        {
            // Arrange
            var options = new HardwareMonitorHardwareOptions { ExcludeUsbDevices = excluded };

            // Act
            var restored = JsonSerializer.Deserialize<HardwareMonitorHardwareOptions>(JsonSerializer.Serialize(options));

            // Assert
            Assert.IsNotNull(restored);

            Assert.AreEqual(excluded, restored.ExcludeUsbDevices);

            Assert.IsTrue(HardwareMonitorHardwareOptions.AreEquivalent(options, restored));

            // Act
            restored.ExcludeUsbDevices = !excluded;

            // Assert
            Assert.IsFalse(HardwareMonitorHardwareOptions.AreEquivalent(options, restored));
        }

        /// <summary>
        /// Verifies that optional DDC/CI VCP reads stay disabled until explicitly enabled.
        /// </summary>
        [TestMethod]
        public void Clone_DisplayVCPValuesRequireOptIn()
        {
            // Arrange
            var options = new HardwareMonitorHardwareOptions();

            // Act and assert
            Assert.IsFalse(options.IncludeDisplayVCPValues);

            options.IncludeDisplayVCPValues = true;

            var clone = options.Clone();

            Assert.IsTrue(clone.IncludeDisplayVCPValues);
            Assert.IsTrue(HardwareMonitorHardwareOptions.AreEquivalent(options, clone));

            clone.IncludeDisplayVCPValues = false;

            Assert.IsFalse(HardwareMonitorHardwareOptions.AreEquivalent(options, clone));
        }

        /// <summary>
        /// Verifies that UPS discovery requires explicit opt-in and is retained by a clone.
        /// </summary>
        [TestMethod]
        public void Clone_UPSDiscoveryRequiresOptIn()
        {
            // Arrange
            var options = new HardwareMonitorHardwareOptions();

            // Assert
            Assert.IsFalse(options.IncludeUPS);

            // Act
            options.IncludeUPS = true;
            var clone = options.Clone();

            // Assert
            Assert.IsTrue(clone.IncludeUPS);
            Assert.IsTrue(HardwareMonitorHardwareOptions.AreEquivalent(options, clone));

            clone.IncludeUPS = false;

            Assert.IsFalse(HardwareMonitorHardwareOptions.AreEquivalent(options, clone));
        }

        /// <summary>
        /// Verifies that clone or default returns independent options.
        /// </summary>
        [TestMethod]
        public void CloneOrDefault_ReturnsIndependentOptions()
        {
            // Arrange
            var options = new HardwareMonitorHardwareOptions
            {
                IncludeGPU = false,
            };

            // Act
            var clone =
                HardwareMonitorHardwareOptions.CloneOrDefault(options);
            var defaults =
                HardwareMonitorHardwareOptions.CloneOrDefault(null);

            // Assert
            Assert.AreNotSame(options, clone);

            Assert.IsFalse(clone.IncludeGPU);

            Assert.IsTrue(defaults.IncludeGPU);
        }

        /// <summary>
        /// Verifies that equivalent options compare all builder relevant values.
        /// </summary>
        [TestMethod]
        public void Clone_EquivalentOptionsCompareAllBuilderRelevantValues()
        {
            // Arrange
            var left = new HardwareMonitorHardwareOptions();

            // Act
            var right = left.Clone();

            // Assert
            Assert.IsTrue(HardwareMonitorHardwareOptions.AreEquivalent(left, right));

            right.IncludeOther = false;

            Assert.IsFalse(HardwareMonitorHardwareOptions.AreEquivalent(left, right));

            right.IncludeOther = true;

            right.IncludeStorageSpaces = true;

            Assert.IsFalse(HardwareMonitorHardwareOptions.AreEquivalent(left, right));

            right.IncludeStorageSpaces = false;

            right.SmartUpdateCycleInterval = 7;

            Assert.IsFalse(HardwareMonitorHardwareOptions.AreEquivalent(left, right));

            right.SmartUpdateCycleInterval = left.SmartUpdateCycleInterval;
            right.MissingSensorValueStaleThreshold = 4;

            Assert.IsFalse(HardwareMonitorHardwareOptions.AreEquivalent(left, right));
        }

        #endregion
    }
}
