// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitoring.ApplicationUpdates.Security;

namespace BlackSharp.HardwareMonitoring.ApplicationUpdates.Packages
{
    /// <summary>
    /// Specifies configuration used by the update package component.
    /// </summary>
    public sealed class UpdatePackageOptions
    {
        #region Properties

        /// <summary>
        /// Gets or sets the remove backup after apply.
        /// </summary>
        public bool RemoveBackupAfterApply { get; init; } = true;

        /// <summary>
        /// Gets or sets the remove package after apply.
        /// </summary>
        public bool RemovePackageAfterApply { get; init; } = true;

        /// <summary>
        /// Gets or sets the required application files associated with this instance.
        /// </summary>
        public IReadOnlyList<string> RequiredApplicationFiles { get; init; } = Array.Empty<string>();

        /// <summary>
        /// Gets directory names inside the installation that must survive package replacement and rollback.
        /// </summary>
        public IReadOnlyList<string> PreservedDirectoryNames { get; init; } = Array.Empty<string>();

        /// <summary>
        /// Gets or sets the signature verification.
        /// </summary>
        public SignatureVerificationOptions SignatureVerification { get; init; } = new();

        /// <summary>
        /// Gets or sets the target directory.
        /// </summary>
        public string TargetDirectory { get; init; } = string.Empty;

        #endregion
    }
}
