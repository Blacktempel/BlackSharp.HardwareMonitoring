// SPDX-License-Identifier: MPL-2.0

namespace BlackSharp.HardwareMonitoring.Contracts.Protocol
{
    /// <summary>
    /// Describes a passively discovered PCI SMBus function.
    /// </summary>
    public sealed class SMBusCandidateModel
    {
        #region Properties

        /// <summary>
        /// Gets or sets the PCI vendor identifier.
        /// </summary>
        public ushort VendorID { get; init; }

        /// <summary>
        /// Gets or sets the PCI device identifier.
        /// </summary>
        public ushort DeviceID { get; init; }

        /// <summary>
        /// Gets or sets the packed PCI bus/device/function address.
        /// </summary>
        public uint PCIAddress { get; init; }

        /// <summary>
        /// Gets or sets whether the identity occurs in the verified SMBus descriptor table.
        /// </summary>
        public bool IsVerified { get; init; }

        #endregion
    }
}
