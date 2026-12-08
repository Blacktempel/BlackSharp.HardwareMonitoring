// SPDX-License-Identifier: MPL-2.0

using System.Globalization;

namespace BlackSharp.HardwareMonitoring.Service.Backends
{
    /// <summary>
    /// Receives the service culture used for backend presentation data.
    /// </summary>
    public interface IHardwareMonitorCultureBackend
    {
        #region Public

        /// <summary>
        /// Sets the culture for the backend's localized presentation data.
        /// </summary>
        /// <param name="culture">The effective service culture.</param>
        void SetCulture(CultureInfo culture);

        #endregion
    }
}
