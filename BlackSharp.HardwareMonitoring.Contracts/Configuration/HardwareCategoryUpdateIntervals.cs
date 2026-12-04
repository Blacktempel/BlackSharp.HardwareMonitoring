// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitoring.Contracts.Telemetry;
using System.Text.Json.Serialization;

namespace BlackSharp.HardwareMonitoring.Contracts.Configuration
{
    /// <summary>
    /// Defines optional hardware-category update intervals which override the service default interval.
    /// </summary>
    public sealed class HardwareCategoryUpdateIntervals
    {
        #region Fields

        private static readonly HardwareKind[] s_hardwareKinds =
        {
            HardwareKind.ACPI,
            HardwareKind.AuxiliaryController,
            HardwareKind.Battery,
            HardwareKind.Chipset,
            HardwareKind.Cooling,
            HardwareKind.CPU,
            HardwareKind.Display,
            HardwareKind.EmbeddedController,
            HardwareKind.Firmware,
            HardwareKind.GPU,
            HardwareKind.Memory,
            HardwareKind.Network,
            HardwareKind.PowerMonitor,
            HardwareKind.PSU,
            HardwareKind.Storage,
            HardwareKind.SuperIO,
            HardwareKind.UPS,
            HardwareKind.Other,
        };

        #endregion

        #region Properties

        /// <summary>
        /// Gets the hardware kinds that support an individual update interval.
        /// </summary>
        public static IReadOnlyList<HardwareKind> HardwareKinds { get; } = Array.AsReadOnly(s_hardwareKinds);

        /// <summary>
        /// Gets or sets the ACPI update interval, or <see langword="null"/> to use the service default.
        /// </summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public TimeSpan? ACPI { get; set; }

        /// <summary>
        /// Gets or sets the auxiliary-controller update interval, or <see langword="null"/> to use the service default.
        /// </summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public TimeSpan? AuxiliaryController { get; set; }

        /// <summary>
        /// Gets or sets the battery update interval, or <see langword="null"/> to use the service default.
        /// </summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public TimeSpan? Battery { get; set; }

        /// <summary>
        /// Gets or sets the chipset update interval, or <see langword="null"/> to use the service default.
        /// </summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public TimeSpan? Chipset { get; set; }

        /// <summary>
        /// Gets or sets the cooling-device update interval, or <see langword="null"/> to use the service default.
        /// </summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public TimeSpan? Cooling { get; set; }

        /// <summary>
        /// Gets or sets the CPU update interval, or <see langword="null"/> to use the service default.
        /// </summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public TimeSpan? CPU { get; set; }

        /// <summary>
        /// Gets or sets the display update interval, or <see langword="null"/> to use the service default.
        /// </summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public TimeSpan? Display { get; set; }

        /// <summary>
        /// Gets or sets the embedded-controller update interval, or <see langword="null"/> to use the service default.
        /// </summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public TimeSpan? EmbeddedController { get; set; }

        /// <summary>
        /// Gets or sets the firmware update interval, or <see langword="null"/> to use the service default.
        /// </summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public TimeSpan? Firmware { get; set; }

        /// <summary>
        /// Gets or sets the GPU update interval, or <see langword="null"/> to use the service default.
        /// </summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public TimeSpan? GPU { get; set; }

        /// <summary>
        /// Gets or sets the memory update interval, or <see langword="null"/> to use the service default.
        /// </summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public TimeSpan? Memory { get; set; }

        /// <summary>
        /// Gets or sets the network update interval, or <see langword="null"/> to use the service default.
        /// </summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public TimeSpan? Network { get; set; }

        /// <summary>
        /// Gets or sets the update interval for uncategorized hardware, or <see langword="null"/> to use the service default.
        /// </summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public TimeSpan? Other { get; set; }

        /// <summary>
        /// Gets or sets the power-monitor update interval, or <see langword="null"/> to use the service default.
        /// </summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public TimeSpan? PowerMonitor { get; set; }

        /// <summary>
        /// Gets or sets the PSU update interval, or <see langword="null"/> to use the service default.
        /// </summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public TimeSpan? PSU { get; set; }

        /// <summary>
        /// Gets or sets the storage update interval, or <see langword="null"/> to use the service default.
        /// </summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public TimeSpan? Storage { get; set; }

        /// <summary>
        /// Gets or sets the Super I/O update interval, or <see langword="null"/> to use the service default.
        /// </summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public TimeSpan? SuperIO { get; set; }

        /// <summary>
        /// Gets or sets the UPS update interval, or <see langword="null"/> to use the service default.
        /// </summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public TimeSpan? UPS { get; set; }

        #endregion

        #region Public

        /// <summary>
        /// Creates an independent copy of the configured category intervals.
        /// </summary>
        /// <returns>A copied category-interval configuration.</returns>
        public HardwareCategoryUpdateIntervals Clone()
        {
            return new HardwareCategoryUpdateIntervals
            {
                ACPI                = ACPI,
                AuxiliaryController = AuxiliaryController,
                Battery             = Battery,
                Chipset             = Chipset,
                Cooling             = Cooling,
                CPU                 = CPU,
                Display             = Display,
                EmbeddedController  = EmbeddedController,
                Firmware            = Firmware,
                GPU                 = GPU,
                Memory              = Memory,
                Network             = Network,
                Other               = Other,
                PowerMonitor        = PowerMonitor,
                PSU                 = PSU,
                Storage             = Storage,
                SuperIO             = SuperIO,
                UPS                 = UPS,
            };
        }

        /// <summary>
        /// Returns the configured override for one hardware kind.
        /// </summary>
        /// <param name="hardwareKind">The hardware category to query.</param>
        /// <returns>The configured interval, or <see langword="null"/> when the category follows the service default.</returns>
        /// <exception cref="ArgumentOutOfRangeException">Thrown when the hardware kind cannot be configured.</exception>
        public TimeSpan? GetInterval(HardwareKind hardwareKind)
        {
            return hardwareKind switch
            {
                HardwareKind.ACPI                => ACPI,
                HardwareKind.AuxiliaryController => AuxiliaryController,
                HardwareKind.Battery             => Battery,
                HardwareKind.Chipset             => Chipset,
                HardwareKind.Cooling             => Cooling,
                HardwareKind.CPU                 => CPU,
                HardwareKind.Display             => Display,
                HardwareKind.EmbeddedController  => EmbeddedController,
                HardwareKind.Firmware            => Firmware,
                HardwareKind.GPU                 => GPU,
                HardwareKind.Memory              => Memory,
                HardwareKind.Network             => Network,
                HardwareKind.PowerMonitor        => PowerMonitor,
                HardwareKind.PSU                 => PSU,
                HardwareKind.Storage             => Storage,
                HardwareKind.SuperIO             => SuperIO,
                HardwareKind.UPS                 => UPS,
                HardwareKind.Other               => Other,
                _                                => throw new ArgumentOutOfRangeException(nameof(hardwareKind)),
            };
        }

        /// <summary>
        /// Returns the shortest configured override or the supplied service default when it is shorter.
        /// </summary>
        /// <param name="defaultInterval">The default service update interval.</param>
        /// <returns>The shortest interval at which the service may produce a hardware update.</returns>
        public TimeSpan GetMinimumInterval(TimeSpan defaultInterval)
        {
            var minimum = defaultInterval;

            foreach (var hardwareKind in HardwareKinds)
            {
                if (GetInterval(hardwareKind) is { } interval && interval < minimum)
                {
                    minimum = interval;
                }
            }

            return minimum;
        }

        /// <summary>
        /// Sets the configured override for one hardware kind.
        /// </summary>
        /// <param name="hardwareKind">The hardware category to update.</param>
        /// <param name="interval">The interval to use, or <see langword="null"/> to follow the service default.</param>
        /// <exception cref="ArgumentOutOfRangeException">Thrown when the hardware kind cannot be configured.</exception>
        public void SetInterval(HardwareKind hardwareKind, TimeSpan? interval)
        {
            switch (hardwareKind)
            {
                case HardwareKind.ACPI:                ACPI                = interval; break;
                case HardwareKind.AuxiliaryController: AuxiliaryController = interval; break;
                case HardwareKind.Battery:             Battery             = interval; break;
                case HardwareKind.Chipset:             Chipset             = interval; break;
                case HardwareKind.Cooling:             Cooling             = interval; break;
                case HardwareKind.CPU:                 CPU                 = interval; break;
                case HardwareKind.Display:             Display             = interval; break;
                case HardwareKind.EmbeddedController:  EmbeddedController  = interval; break;
                case HardwareKind.Firmware:            Firmware            = interval; break;
                case HardwareKind.GPU:                 GPU                 = interval; break;
                case HardwareKind.Memory:              Memory              = interval; break;
                case HardwareKind.Network:             Network             = interval; break;
                case HardwareKind.PowerMonitor:        PowerMonitor        = interval; break;
                case HardwareKind.PSU:                 PSU                 = interval; break;
                case HardwareKind.Storage:             Storage             = interval; break;
                case HardwareKind.SuperIO:             SuperIO             = interval; break;
                case HardwareKind.UPS:                 UPS                 = interval; break;
                case HardwareKind.Other:               Other               = interval; break;
                default: throw new ArgumentOutOfRangeException(nameof(hardwareKind));
            }
        }

        /// <summary>
        /// Creates a copy of the supplied intervals or an empty default configuration.
        /// </summary>
        /// <param name="intervals">The intervals to copy.</param>
        /// <returns>An independent non-null category-interval configuration.</returns>
        public static HardwareCategoryUpdateIntervals CloneOrDefault(HardwareCategoryUpdateIntervals intervals)
        {
            return intervals?.Clone() ?? new HardwareCategoryUpdateIntervals();
        }

        /// <summary>
        /// Determines whether two category-interval configurations contain the same effective overrides.
        /// </summary>
        /// <param name="left">The first configuration.</param>
        /// <param name="right">The second configuration.</param>
        /// <returns><see langword="true"/> when every category override is equal; otherwise, <see langword="false"/>.</returns>
        public static bool AreEquivalent(HardwareCategoryUpdateIntervals left, HardwareCategoryUpdateIntervals right)
        {
            left  = CloneOrDefault(left);
            right = CloneOrDefault(right);

            return HardwareKinds.All(hardwareKind => left.GetInterval(hardwareKind) == right.GetInterval(hardwareKind));
        }

        #endregion
    }
}
