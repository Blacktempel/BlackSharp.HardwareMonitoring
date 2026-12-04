// SPDX-License-Identifier: MPL-2.0

namespace BlackSharp.HardwareMonitoring.Service.Hosting
{
    /// <summary>
    /// Defines how the service host applies a language preference.
    /// </summary>
    public interface IHardwareMonitorServiceLanguagePolicy
    {
        #region Public

        /// <summary>
        /// Applies the effective culture for the requested service language.
        /// </summary>
        /// <param name="language">The requested language. An empty value selects the host's default behavior.</param>
        /// <returns>The language preference to persist. An empty value retains the host's default behavior.</returns>
        string ApplyLanguage(string language);

        #endregion
    }
}
