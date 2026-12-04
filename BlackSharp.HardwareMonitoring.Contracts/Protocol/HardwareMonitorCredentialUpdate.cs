// SPDX-License-Identifier: MPL-2.0

namespace BlackSharp.HardwareMonitoring.Contracts.Protocol
{
    /// <summary>
    /// Describes changes to an existing hardware-monitoring credential.
    /// </summary>
    public sealed class HardwareMonitorCredentialUpdate
    {
        #region Properties

        /// <summary>
        /// Gets or sets the stable identifier associated with this instance.
        /// </summary>
        public string ID { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the name.
        /// </summary>
        public string Name { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the role.
        /// </summary>
        public HardwareMonitorAccessRole Role { get; set; } = HardwareMonitorAccessRole.User;

        /// <summary>
        /// Gets or sets the enabled.
        /// </summary>
        public bool Enabled { get; set; } = true;

        /// <summary>
        /// Gets or sets the replacement authentication token, or an empty string to preserve the existing token.
        /// </summary>
        /// <remarks>A token is required when the update creates a new credential.</remarks>
        public string AuthenticationToken { get; set; } = string.Empty;

        #endregion
    }
}
