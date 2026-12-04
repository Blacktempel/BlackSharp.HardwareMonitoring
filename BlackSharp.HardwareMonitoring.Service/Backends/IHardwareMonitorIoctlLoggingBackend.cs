// SPDX-License-Identifier: MPL-2.0

namespace BlackSharp.HardwareMonitoring.Service.Backends
{
    /// <summary>
    /// Allows a backend with driver I/O controls to change their dedicated failure logging at runtime.
    /// </summary>
    public interface IHardwareMonitorIoctlLoggingBackend
    {
        #region Public

        /// <summary>
        /// Enables or disables the separate I/O control failure log.
        /// </summary>
        /// <param name="enabled">Whether the failures should be written to disk.</param>
        void SetIoctlLoggingEnabled(bool enabled);

        #endregion
    }
}
