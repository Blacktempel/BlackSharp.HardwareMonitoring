// SPDX-License-Identifier: MPL-2.0

namespace BlackSharp.HardwareMonitoring.Contracts.Configuration
{
    /// <summary>
    /// Specifies configuration used by the hardware monitor hardware component.
    /// </summary>
    public sealed class HardwareMonitorHardwareOptions
    {
        #region Fields

        /// <summary>
        /// Defines the default SMART update cycle interval.
        /// </summary>
        public const int DefaultSmartUpdateCycleInterval = 10;

        /// <summary>
        /// Default threshold count of missing sensor values that triggers removal of a sensor.
        /// </summary>
        public const int DefaultMissingSensorValueRemovalThreshold = 50;

        /// <summary>
        /// Default threshold count of missing sensor values that marks a sensor as stale.
        /// </summary>
        public const int DefaultMissingSensorValueStaleThreshold = 5;

        #endregion

        #region Properties

        /// <summary>
        /// Gets or sets whether ACPI tables are monitored.
        /// </summary>
        public bool IncludeACPI { get; set; } = true;

        /// <summary>
        /// Gets or sets the include auxiliary controllers.
        /// </summary>
        public bool IncludeAuxiliaryControllers { get; set; } = true;

        /// <summary>
        /// Gets or sets the include battery.
        /// </summary>
        public bool IncludeBattery { get; set; } = true;

        /// <summary>
        /// Gets or sets whether Intel PCH chipset telemetry is discovered.
        /// </summary>
        public bool IncludeChipset { get; set; } = true;

        /// <summary>
        /// Gets or sets the include cooler.
        /// </summary>
        public bool IncludeCooler { get; set; } = true;

        /// <summary>
        /// Gets or sets the include CPU.
        /// </summary>
        public bool IncludeCPU { get; set; } = true;

        /// <summary>
        /// Gets or sets the include display.
        /// </summary>
        public bool IncludeDisplay { get; set; } = true;

        /// <summary>
        /// Gets or sets whether optional DDC/CI VCP monitor values are read during display discovery.
        /// </summary>
        public bool IncludeDisplayVCPValues { get; set; }

        /// <summary>
        /// Gets or sets the include embedded controller.
        /// </summary>
        public bool IncludeEmbeddedController { get; set; } = true;

        /// <summary>
        /// Gets or sets the include GPU.
        /// </summary>
        public bool IncludeGPU { get; set; } = true;

        /// <summary>
        /// Gets or sets the include memory.
        /// </summary>
        public bool IncludeMemory { get; set; } = true;

        /// <summary>
        /// Gets or sets whether memory discovery may probe SMBus controllers absent from the verified controller list.
        /// </summary>
        public bool ProbeUnknownMemorySMBusControllers { get; set; }

        /// <summary>
        /// Gets or sets the include storage.
        /// </summary>
        public bool IncludeStorage { get; set; } = true;

        /// <summary>
        /// Gets or sets whether Microsoft Storage Spaces pools and virtual disks are monitored.
        /// </summary>
        /// <remarks>
        /// Disabled by default because not all Spaceport driver versions have been tested.
        /// </remarks>
        public bool IncludeStorageSpaces { get; set; } = false;

        /// <summary>
        /// Gets or sets whether USB storage devices are excluded from discovery, updates and wake-up.
        /// </summary>
        /// <remarks>Disabled by default. Windows volume mapping and Storage Spaces fallback scans are also skipped while enabled.</remarks>
        public bool ExcludeUsbDevices { get; set; } = false;

        /// <summary>
        /// Gets or sets the include network.
        /// </summary>
        public bool IncludeNetwork { get; set; } = true;

        /// <summary>
        /// Gets or sets the include other hardware.
        /// </summary>
        public bool IncludeOther { get; set; } = true;

        /// <summary>
        /// Gets or sets the exclude inactive network adapters.
        /// </summary>
        public bool ExcludeInactiveNetworkAdapters { get; set; } = true;

        /// <summary>
        /// Gets or sets the exclude virtual network adapters.
        /// </summary>
        public bool ExcludeVirtualNetworkAdapters { get; set; } = true;

        /// <summary>
        /// Gets or sets whether hidden network adapters and filter interfaces are excluded.
        /// </summary>
        public bool ExcludeHiddenOrFilterNetworkAdapters { get; set; } = true;

        /// <summary>
        /// Gets or sets the force storage wakeup.
        /// </summary>
        public bool ForceStorageWakeup { get; set; } = false;

        /// <summary>
        /// Gets or sets the include power monitor.
        /// </summary>
        public bool IncludePowerMonitor { get; set; } = true;

        /// <summary>
        /// Gets or sets the include PSU.
        /// </summary>
        public bool IncludePSU { get; set; } = true;

        /// <summary>
        /// Gets or sets the include SMBIOS.
        /// </summary>
        public bool IncludeSMBIOS { get; set; } = true;

        /// <summary>
        /// Gets or sets the include super I/O.
        /// </summary>
        public bool IncludeSuperIO { get; set; } = true;

        /// <summary>
        /// Gets or sets whether read-only UPS discovery through a local NUT server is enabled.
        /// </summary>
        public bool IncludeUPS { get; set; } = false;

        /// <summary>
        /// Gets or sets the number of consecutive missing values before a published sensor is removed.
        /// </summary>
        /// <remarks>Zero retains published sensors indefinitely.</remarks>
        public int MissingSensorValueRemovalThreshold { get; set; } = DefaultMissingSensorValueRemovalThreshold;

        /// <summary>
        /// Gets or sets the number of consecutive missing values before a published sensor becomes stale.
        /// </summary>
        /// <remarks>Zero disables stale marking.</remarks>
        public int MissingSensorValueStaleThreshold { get; set; } = DefaultMissingSensorValueStaleThreshold;

        /// <summary>
        /// Gets or sets the SMART update cycle interval.
        /// </summary>
        public int SmartUpdateCycleInterval { get; set; } = DefaultSmartUpdateCycleInterval;

        /// <summary>
        /// Gets or sets the periodic rediscovery overrides for individual providers.
        /// </summary>
        public HardwareProviderRediscoveryIntervals ProviderRediscoveryIntervals { get; set; } = new();

        #endregion

        #region Public

        /// <summary>
        /// Processes clone for the hardware monitor hardware component.
        /// </summary>
        /// <returns>The value produced by clone.</returns>
        public HardwareMonitorHardwareOptions Clone()
        {
            return new HardwareMonitorHardwareOptions
            {
                IncludeACPI                          = IncludeACPI,
                IncludeAuxiliaryControllers          = IncludeAuxiliaryControllers,
                IncludeBattery                       = IncludeBattery,
                IncludeChipset                       = IncludeChipset,
                IncludeCooler                        = IncludeCooler,
                IncludeCPU                           = IncludeCPU,
                IncludeDisplay                       = IncludeDisplay,
                IncludeDisplayVCPValues              = IncludeDisplayVCPValues,
                IncludeEmbeddedController            = IncludeEmbeddedController,
                IncludeGPU                           = IncludeGPU,
                IncludeMemory                        = IncludeMemory,
                ProbeUnknownMemorySMBusControllers   = ProbeUnknownMemorySMBusControllers,
                IncludeStorage                       = IncludeStorage,
                IncludeStorageSpaces                 = IncludeStorageSpaces,
                ExcludeUsbDevices                    = ExcludeUsbDevices,
                IncludeNetwork                       = IncludeNetwork,
                IncludeOther                         = IncludeOther,
                ExcludeInactiveNetworkAdapters       = ExcludeInactiveNetworkAdapters,
                ExcludeVirtualNetworkAdapters        = ExcludeVirtualNetworkAdapters,
                ExcludeHiddenOrFilterNetworkAdapters = ExcludeHiddenOrFilterNetworkAdapters,
                ForceStorageWakeup                   = ForceStorageWakeup,
                IncludePowerMonitor                  = IncludePowerMonitor,
                IncludePSU                           = IncludePSU,
                IncludeSMBIOS                        = IncludeSMBIOS,
                IncludeSuperIO                       = IncludeSuperIO,
                IncludeUPS                           = IncludeUPS,
                MissingSensorValueRemovalThreshold   = MissingSensorValueRemovalThreshold,
                MissingSensorValueStaleThreshold     = MissingSensorValueStaleThreshold,
                SmartUpdateCycleInterval             = SmartUpdateCycleInterval,
                ProviderRediscoveryIntervals         = ProviderRediscoveryIntervals?.Clone() ?? new(),
            };
        }

        /// <summary>
        /// Processes clone or default for the hardware monitor hardware component.
        /// </summary>
        /// <param name="options">The options that control the operation.</param>
        /// <returns>The value produced by clone or default.</returns>
        public static HardwareMonitorHardwareOptions CloneOrDefault(HardwareMonitorHardwareOptions options)
        {
            return options?.Clone() ?? new HardwareMonitorHardwareOptions();
        }

        /// <summary>
        /// Copies the polling options for use by a running backend.
        /// </summary>
        /// <param name="options">The configured hardware options, or <see langword="null"/> for defaults.</param>
        /// <param name="rediscoveryInterval">The configured global interval, or <see langword="null"/> for automatic intervals.</param>
        /// <returns>A copy with provider defaults applied when no global interval is configured.</returns>
        public static HardwareMonitorHardwareOptions CloneWithProviderRediscoveryDefaults(
            HardwareMonitorHardwareOptions options,
            TimeSpan? rediscoveryInterval)
        {
            var clone = CloneOrDefault(options);

            if (rediscoveryInterval.HasValue)
            {
                return clone;
            }

            // Fill only missing values so manual overrides take precedence over automatic defaults.
            foreach (var kind in HardwareProviderRediscoveryIntervals.HardwareKinds)
            {
                if (!clone.ProviderRediscoveryIntervals.GetInterval(kind).HasValue)
                {
                    clone.ProviderRediscoveryIntervals.SetInterval(kind, HardwareProviderRediscoveryIntervals.GetDefaultInterval(kind));
                }
            }

            return clone;
        }

        /// <summary>
        /// Processes are equivalent for the hardware monitor hardware component.
        /// </summary>
        /// <param name="left">The left operand.</param>
        /// <param name="right">The right operand.</param>
        /// <returns>
        /// <see langword="true"/> when the requested condition is satisfied; otherwise, <see langword="false"/>.
        /// </returns>
        public static bool AreEquivalent(HardwareMonitorHardwareOptions left, HardwareMonitorHardwareOptions right)
        {
            // Normalize null operands to defaults so semantic equality matches the effective runtime configuration.
            left  = CloneOrDefault(left);
            right = CloneOrDefault(right);

            return left.IncludeACPI                          == right.IncludeACPI
                && left.IncludeAuxiliaryControllers          == right.IncludeAuxiliaryControllers
                && left.IncludeBattery                       == right.IncludeBattery
                && left.IncludeChipset                       == right.IncludeChipset
                && left.IncludeCooler                        == right.IncludeCooler
                && left.IncludeCPU                           == right.IncludeCPU
                && left.IncludeDisplay                       == right.IncludeDisplay
                && left.IncludeDisplayVCPValues              == right.IncludeDisplayVCPValues
                && left.IncludeEmbeddedController            == right.IncludeEmbeddedController
                && left.IncludeGPU                           == right.IncludeGPU
                && left.IncludeMemory                        == right.IncludeMemory
                && left.ProbeUnknownMemorySMBusControllers   == right.ProbeUnknownMemorySMBusControllers
                && left.IncludeStorage                       == right.IncludeStorage
                && left.IncludeStorageSpaces                 == right.IncludeStorageSpaces
                && left.ExcludeUsbDevices                    == right.ExcludeUsbDevices
                && left.IncludeNetwork                       == right.IncludeNetwork
                && left.IncludeOther                         == right.IncludeOther
                && left.ExcludeInactiveNetworkAdapters       == right.ExcludeInactiveNetworkAdapters
                && left.ExcludeVirtualNetworkAdapters        == right.ExcludeVirtualNetworkAdapters
                && left.ExcludeHiddenOrFilterNetworkAdapters == right.ExcludeHiddenOrFilterNetworkAdapters
                && left.ForceStorageWakeup                   == right.ForceStorageWakeup
                && left.IncludePowerMonitor                  == right.IncludePowerMonitor
                && left.IncludePSU                           == right.IncludePSU
                && left.IncludeSMBIOS                        == right.IncludeSMBIOS
                && left.IncludeSuperIO                       == right.IncludeSuperIO
                && left.IncludeUPS                           == right.IncludeUPS
                && left.MissingSensorValueRemovalThreshold   == right.MissingSensorValueRemovalThreshold
                && left.MissingSensorValueStaleThreshold     == right.MissingSensorValueStaleThreshold
                && left.SmartUpdateCycleInterval             == right.SmartUpdateCycleInterval
                && HardwareProviderRediscoveryIntervals.AreEquivalent(left.ProviderRediscoveryIntervals, right.ProviderRediscoveryIntervals);
        }                                                    

        #endregion
    }
}
