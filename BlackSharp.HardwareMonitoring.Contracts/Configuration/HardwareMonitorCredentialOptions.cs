// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitoring.Contracts.Protocol;

namespace BlackSharp.HardwareMonitoring.Contracts.Configuration
{
    /// <summary>
    /// Specifies configuration used by the hardware monitor credential component.
    /// </summary>
    public sealed class HardwareMonitorCredentialOptions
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
        /// Gets or sets the token hash.
        /// </summary>
        public string TokenHash { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the role.
        /// </summary>
        public HardwareMonitorAccessRole Role { get; set; } = HardwareMonitorAccessRole.User;

        /// <summary>
        /// Gets or sets the enabled.
        /// </summary>
        public bool Enabled { get; set; } = true;

        #endregion
    }
}
