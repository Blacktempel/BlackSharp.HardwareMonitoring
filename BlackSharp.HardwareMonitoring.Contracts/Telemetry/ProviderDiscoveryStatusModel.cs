// SPDX-License-Identifier: MPL-2.0

namespace BlackSharp.HardwareMonitoring.Contracts.Telemetry
{
    /// <summary>
    /// Carries a provider's latest initialization and discovery result to clients.
    /// </summary>
    public sealed class ProviderDiscoveryStatusModel : IEquatable<ProviderDiscoveryStatusModel>
    {
        #region Properties

        /// <summary>
        /// Gets the registered provider name.
        /// </summary>
        public string Name { get; init; } = string.Empty;

        /// <summary>
        /// Gets whether initialization was skipped.
        /// </summary>
        public bool WasSkipped { get; init; }

        /// <summary>
        /// Gets whether this hardware category was disabled.
        /// </summary>
        public bool IsDisabled { get; init; }

        /// <summary>
        /// Gets whether initialization succeeded, or <see langword="null"/> before an attempt.
        /// </summary>
        public bool? InitializationSucceeded { get; init; }

        /// <summary>
        /// Gets whether discovery succeeded, or <see langword="null"/> before discovery.
        /// </summary>
        public bool? DiscoverySucceeded { get; init; }

        /// <summary>
        /// Gets the count from the latest successful discovery.
        /// </summary>
        public int HardwareCount { get; init; }

        /// <summary>
        /// Gets the latest initialization or discovery error.
        /// </summary>
        public string Error { get; init; } = string.Empty;

        /// <summary>
        /// Gets the UTC timestamp of the latest attempt.
        /// </summary>
        public DateTime? LastAttemptUtc { get; init; }

        #endregion

        #region Public

        /// <summary>
        /// Compares all provider detection values with another result.
        /// </summary>
        /// <param name="other">The result to compare.</param>
        /// <returns><see langword="true"/> when all values match; otherwise, <see langword="false"/>.</returns>
        public bool Equals(ProviderDiscoveryStatusModel other)
        {
            if (ReferenceEquals(this, other))
            {
                return true;
            }

            if (other is null)
            {
                return false;
            }

            return string.Equals(Name, other.Name, StringComparison.Ordinal)
                && WasSkipped              == other.WasSkipped
                && IsDisabled              == other.IsDisabled
                && InitializationSucceeded == other.InitializationSucceeded
                && DiscoverySucceeded      == other.DiscoverySucceeded
                && HardwareCount           == other.HardwareCount
                && string.Equals(Error, other.Error, StringComparison.Ordinal)
                && LastAttemptUtc          == other.LastAttemptUtc;
        }

        /// <inheritdoc/>
        public override bool Equals(object obj)
        {
            return Equals(obj as ProviderDiscoveryStatusModel);
        }

        /// <inheritdoc/>
        public override int GetHashCode()
        {
            unchecked
            {
                int hash = 17;

                hash = hash * 31 + StringComparer.Ordinal.GetHashCode(Name ?? string.Empty);
                hash = hash * 31 + WasSkipped.GetHashCode();
                hash = hash * 31 + IsDisabled.GetHashCode();
                hash = hash * 31 + InitializationSucceeded.GetHashCode();
                hash = hash * 31 + DiscoverySucceeded.GetHashCode();
                hash = hash * 31 + HardwareCount.GetHashCode();
                hash = hash * 31 + StringComparer.Ordinal.GetHashCode(Error ?? string.Empty);
                hash = hash * 31 + LastAttemptUtc.GetHashCode();

                return hash;
            }
        }

        /// <summary>
        /// Compares all provider detection values of two results.
        /// </summary>
        /// <param name="left">The first result.</param>
        /// <param name="right">The second result.</param>
        /// <returns><see langword="true"/> when both results are equal; otherwise, <see langword="false"/>.</returns>
        public static bool operator ==(ProviderDiscoveryStatusModel left, ProviderDiscoveryStatusModel right)
        {
            return ReferenceEquals(left, right) || left is not null && left.Equals(right);
        }

        /// <summary>
        /// Compares all provider detection values of two results for inequality.
        /// </summary>
        /// <param name="left">The first result.</param>
        /// <param name="right">The second result.</param>
        /// <returns><see langword="true"/> when the results differ; otherwise, <see langword="false"/>.</returns>
        public static bool operator !=(ProviderDiscoveryStatusModel left, ProviderDiscoveryStatusModel right)
        {
            return !(left == right);
        }

        #endregion
    }
}
