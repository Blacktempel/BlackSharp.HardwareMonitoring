// SPDX-License-Identifier: MPL-2.0

namespace BlackSharp.HardwareMonitoring.Contracts.Telemetry
{
    /// <summary>
    /// Defines the supported hardware kind values.
    /// </summary>
    public enum HardwareKind
    {
        /// <summary>
        /// Indicates that the hardware kind value could not be determined.
        /// </summary>
        Unknown             = 0,

        /// <summary>
        /// Identifies ACPI thermal-zone hardware.
        /// </summary>
        ACPI                = 1,

        /// <summary>
        /// Identifies the auxiliary controller hardware kind option.
        /// </summary>
        AuxiliaryController = 2,

        /// <summary>
        /// Identifies the battery hardware kind option.
        /// </summary>
        Battery             = 3,

        /// <summary>
        /// Identifies independent chipset telemetry.
        /// </summary>
        Chipset             = 4,

        /// <summary>
        /// Identifies the cooling hardware kind option.
        /// </summary>
        Cooling             = 5,

        /// <summary>
        /// Identifies the CPU hardware kind option.
        /// </summary>
        CPU                 = 6,

        /// <summary>
        /// Identifies the display hardware kind option.
        /// </summary>
        Display             = 7,

        /// <summary>
        /// Identifies the embedded controller hardware kind option.
        /// </summary>
        EmbeddedController  = 8,

        /// <summary>
        /// Identifies the firmware hardware kind option.
        /// </summary>
        Firmware            = 9,

        /// <summary>
        /// Identifies the GPU hardware kind option.
        /// </summary>
        GPU                 = 10,

        /// <summary>
        /// Identifies the memory hardware kind option.
        /// </summary>
        Memory              = 11,

        /// <summary>
        /// Identifies the network hardware kind option.
        /// </summary>
        Network             = 12,

        /// <summary>
        /// Identifies the power monitor hardware kind option.
        /// </summary>
        PowerMonitor        = 13,

        /// <summary>
        /// Identifies the PSU hardware kind option.
        /// </summary>
        PSU                 = 14,

        /// <summary>
        /// Identifies the storage hardware kind option.
        /// </summary>
        Storage             = 15,

        /// <summary>
        /// Identifies the super I/O hardware kind option.
        /// </summary>
        SuperIO             = 16,

        /// <summary>
        /// Identifies an uninterruptible power supply.
        /// </summary>
        UPS                 = 17,

        /// <summary>
        /// Identifies the other hardware kind option.
        /// </summary>
        Other               = 255,
    }
}
