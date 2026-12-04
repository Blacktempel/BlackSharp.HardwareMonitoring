// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitoring.Contracts.Telemetry;
using System.Text.Json.Serialization;

namespace BlackSharp.HardwareMonitoring.Contracts.Configuration
{
    /// <summary>
    /// Defines periodic rediscovery overrides for providers that support scheduled discovery.
    /// </summary>
    public sealed class HardwareProviderRediscoveryIntervals
    {
        #region Properties

        /// <summary>
        /// Gets the shortest custom provider interval.
        /// </summary>
        public static TimeSpan MinimumInterval { get; } = TimeSpan.FromMilliseconds(100);

        /// <summary>
        /// Gets the longest custom provider interval.
        /// </summary>
        public static TimeSpan MaximumInterval { get; } = TimeSpan.FromDays(1);

        /// <summary>
        /// Gets the hardware kinds backed by periodically discoverable providers.
        /// </summary>
        public static IReadOnlyList<HardwareKind> HardwareKinds { get; } = Array.AsReadOnly(new[]
        {
            HardwareKind.Battery,
            HardwareKind.Chipset,
            HardwareKind.GPU,
            HardwareKind.Memory,
            HardwareKind.PowerMonitor,
            HardwareKind.UPS,
        });

        /// <summary>
        /// Gets or sets the battery provider interval override.
        /// </summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public TimeSpan? Battery { get; set; }

        /// <summary>
        /// Gets or sets the chipset provider interval override.
        /// </summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public TimeSpan? Chipset { get; set; }

        /// <summary>
        /// Gets or sets the GPU provider interval override.
        /// </summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public TimeSpan? GPU { get; set; }

        /// <summary>
        /// Gets or sets the memory provider interval override.
        /// </summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public TimeSpan? Memory { get; set; }

        /// <summary>
        /// Gets or sets the power monitor provider interval override.
        /// </summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public TimeSpan? PowerMonitor { get; set; }

        /// <summary>
        /// Gets or sets the UPS provider interval override.
        /// </summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public TimeSpan? UPS { get; set; }

        #endregion

        #region Public

        /// <summary>
        /// Returns the default interval for a periodically discoverable provider.
        /// </summary>
        /// <param name="kind">The hardware kind associated with the provider.</param>
        /// <returns>The provider-specific default interval.</returns>
        /// <exception cref="ArgumentOutOfRangeException">The kind does not support periodic rediscovery.</exception>
        public static TimeSpan GetDefaultInterval(HardwareKind kind)
        {
            return kind switch
            {
                HardwareKind.Battery      => TimeSpan.FromSeconds(6),
                HardwareKind.Chipset      => TimeSpan.FromSeconds(16),
                HardwareKind.GPU          => TimeSpan.FromSeconds(8),
                HardwareKind.Memory       => TimeSpan.FromSeconds(18),
                HardwareKind.PowerMonitor => TimeSpan.FromSeconds(12),
                HardwareKind.UPS          => TimeSpan.FromSeconds(20),
                _                         => throw new ArgumentOutOfRangeException(nameof(kind)),
            };
        }

        /// <summary>
        /// Returns the configured periodic rediscovery interval for a provider.
        /// </summary>
        /// <param name="kind">The hardware kind associated with the provider.</param>
        /// <returns>The override, or <see langword="null"/> when the kind has no override.</returns>
        public TimeSpan? GetInterval(HardwareKind kind)
        {
            return kind switch
            {
                HardwareKind.Battery      => Battery,
                HardwareKind.Chipset      => Chipset,
                HardwareKind.GPU          => GPU,
                HardwareKind.Memory       => Memory,
                HardwareKind.PowerMonitor => PowerMonitor,
                HardwareKind.UPS          => UPS,
                _                         => null,
            };
        }

        /// <summary>
        /// Sets the periodic rediscovery interval for a provider.
        /// </summary>
        /// <param name="kind">The hardware kind associated with the provider.</param>
        /// <param name="interval">The override, or <see langword="null"/> to use the applicable default.</param>
        /// <exception cref="ArgumentOutOfRangeException">The kind does not support an override.</exception>
        public void SetInterval(HardwareKind kind, TimeSpan? interval)
        {
            switch (kind)
            {
                case HardwareKind.Battery:
                    Battery = interval;
                    break;
                case HardwareKind.Chipset:
                    Chipset = interval;
                    break;
                case HardwareKind.GPU:
                    GPU = interval;
                    break;
                case HardwareKind.Memory:
                    Memory = interval;
                    break;
                case HardwareKind.PowerMonitor:
                    PowerMonitor = interval;
                    break;
                case HardwareKind.UPS:
                    UPS = interval;
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(kind));
            }
        }

        /// <summary>
        /// Copies the provider overrides.
        /// </summary>
        /// <returns>An independent set of overrides.</returns>
        public HardwareProviderRediscoveryIntervals Clone()
        {
            return (HardwareProviderRediscoveryIntervals)MemberwiseClone();
        }

        /// <summary>
        /// Compares the effective overrides of two configurations.
        /// </summary>
        /// <param name="left">The first configuration, or <see langword="null"/> for inherited intervals.</param>
        /// <param name="right">The second configuration, or <see langword="null"/> for inherited intervals.</param>
        /// <returns>Whether the overrides match.</returns>
        public static bool AreEquivalent(HardwareProviderRediscoveryIntervals left, HardwareProviderRediscoveryIntervals right)
        {
            // Compare the override of each supported provider, treating null configurations as inherited.
            foreach (var kind in HardwareKinds)
            {
                if (left?.GetInterval(kind) != right?.GetInterval(kind))
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>
        /// Checks whether an interval is within the supported custom range.
        /// </summary>
        /// <param name="interval">The proposed interval.</param>
        /// <returns>Whether the interval is within the inclusive range.</returns>
        public static bool IsValidInterval(TimeSpan interval)
        {
            return interval >= MinimumInterval && interval <= MaximumInterval;
        }

        /// <summary>
        /// Rejects custom intervals outside the supported range.
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException">A custom interval is outside the supported range.</exception>
        public void Validate()
        {
            // Check each configured override against the supported timer range.
            foreach (var kind in HardwareKinds)
            {
                if (GetInterval(kind) is { } interval && !IsValidInterval(interval))
                {
                    throw new ArgumentOutOfRangeException(nameof(interval), interval, $"The {kind} rediscovery interval is outside the supported range.");
                }
            }
        }

        #endregion
    }
}
