// SPDX-License-Identifier: MPL-2.0

using BlackSharp.Core.Logging;

namespace BlackSharp.HardwareMonitoring.Service.Backends
{
    /// <summary>
    /// Allows a hardware backend to apply a changed diagnostic severity at runtime.
    /// </summary>
    public interface IHardwareMonitorLoggingBackend
    {
        #region Public

        /// <summary>
        /// Sets the minimum severity for the backend and its hardware providers.
        /// </summary>
        /// <param name="level">The minimum severity to record.</param>
        /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="level"/> is not defined.</exception>
        void SetLogLevel(LogLevel level);

        #endregion
    }
}
