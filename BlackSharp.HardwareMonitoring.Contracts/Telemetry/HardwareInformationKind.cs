// SPDX-License-Identifier: MPL-2.0

namespace BlackSharp.HardwareMonitoring.Contracts.Telemetry
{
    /// <summary>
    /// Defines the supported hardware information kind values.
    /// </summary>
    public enum HardwareInformationKind
    {
        /// <summary>
        /// Indicates that the hardware information kind value could not be determined.
        /// </summary>
        Unknown     = 0,

        /// <summary>
        /// Identifies the text hardware information kind option.
        /// </summary>
        Text        = 1,

        /// <summary>
        /// Identifies the integer hardware information kind option.
        /// </summary>
        Integer     = 2,

        /// <summary>
        /// Identifies the number hardware information kind option.
        /// </summary>
        Number      = 3,

        /// <summary>
        /// Identifies the boolean hardware information kind option.
        /// </summary>
        Boolean     = 4,

        /// <summary>
        /// Identifies the version hardware information kind option.
        /// </summary>
        Version     = 5,

        /// <summary>
        /// Identifies the identifier hardware information kind option.
        /// </summary>
        Identifier  = 6,

        /// <summary>
        /// Identifies the handle hardware information kind option.
        /// </summary>
        Handle      = 7,

        /// <summary>
        /// Identifies the enumeration hardware information kind option.
        /// </summary>
        Enumeration = 8,

        /// <summary>
        /// Identifies the flags hardware information kind option.
        /// </summary>
        Flags       = 9,

        /// <summary>
        /// Identifies the bytes hardware information kind option.
        /// </summary>
        Bytes       = 10,

        /// <summary>
        /// Identifies the date time hardware information kind option.
        /// </summary>
        DateTime    = 11,

        /// <summary>
        /// Identifies the list hardware information kind option.
        /// </summary>
        List        = 12,

        /// <summary>
        /// Identifies the other hardware information kind option.
        /// </summary>
        Other       = 255,
    }
}
