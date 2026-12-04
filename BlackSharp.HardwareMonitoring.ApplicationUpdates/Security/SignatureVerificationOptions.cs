// SPDX-License-Identifier: MPL-2.0

namespace BlackSharp.HardwareMonitoring.ApplicationUpdates.Security
{
    /// <summary>
    /// Specifies configuration used by the signature verification component.
    /// </summary>
    public sealed class SignatureVerificationOptions
    {
        #region Properties

        /// <summary>
        /// Gets or sets the enabled.
        /// </summary>
        public bool Enabled { get; init; }

        /// <summary>
        /// Gets or sets the trusted publisher subject.
        /// </summary>
        public string TrustedPublisherSubject { get; init; } = string.Empty;

        /// <summary>
        /// Gets or sets the trusted thumbprints associated with this instance.
        /// </summary>
        public IReadOnlyList<string> TrustedThumbprints { get; init; } = Array.Empty<string>();

        #endregion
    }
}
