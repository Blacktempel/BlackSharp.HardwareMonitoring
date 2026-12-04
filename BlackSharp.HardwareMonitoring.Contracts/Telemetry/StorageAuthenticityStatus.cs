// SPDX-License-Identifier: MPL-2.0

namespace BlackSharp.HardwareMonitoring.Contracts.Telemetry
{
    /// <summary>
    /// Identifies the strongest finding reported by a storage authenticity check.
    /// </summary>
    public enum StorageAuthenticityStatus
    {
        /// <summary>
        /// No supported comparison or firmware signature check was possible.
        /// </summary>
        Unavailable        = 0,

        /// <summary>
        /// The available checks found no discrepancy.
        /// </summary>
        NoDiscrepancy      = 1,

        /// <summary>
        /// The observed PCI controller vendor differs from the expected vendor.
        /// </summary>
        ControllerMismatch = 2,

        /// <summary>
        /// The reported drive identity and the reliability log disagree.
        /// </summary>
        IdentityMismatch   = 3,

        /// <summary>
        /// The reported model and firmware match a documented counterfeit sample.
        /// </summary>
        KnownFirmware      = 4,
    }
}
