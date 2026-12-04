// SPDX-License-Identifier: MPL-2.0

namespace BlackSharp.HardwareMonitoring.Contracts.Protocol
{
    /// <summary>
    /// Provides the hardware monitor command result implementation used by the hardware monitoring system.
    /// </summary>
    public sealed class HardwareMonitorCommandResult
    {
        #region Properties

        /// <summary>
        /// Gets or sets a value indicating whether the success condition is present.
        /// </summary>
        public bool IsSuccess { get; init; }

        /// <summary>
        /// Gets or sets the message.
        /// </summary>
        public string Message { get; init; } = string.Empty;

        #endregion

        #region Public

        /// <summary>
        /// Processes failed for the hardware monitor command result component.
        /// </summary>
        /// <param name="message">The message used by the operation.</param>
        /// <returns>The value produced by failed.</returns>
        public static HardwareMonitorCommandResult Failed(string message)
        {
            return new HardwareMonitorCommandResult
            {
                IsSuccess = false,
                Message   = message ?? string.Empty,
            };
        }

        /// <summary>
        /// Processes successful for the hardware monitor command result component.
        /// </summary>
        /// <param name="message">The message used by the operation.</param>
        /// <returns>The value produced by successful.</returns>
        public static HardwareMonitorCommandResult Successful(string message = "")
        {
            return new HardwareMonitorCommandResult
            {
                IsSuccess = true,
                Message   = message ?? string.Empty,
            };
        }

        #endregion
    }
}
