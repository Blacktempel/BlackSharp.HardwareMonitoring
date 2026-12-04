// SPDX-License-Identifier: MPL-2.0

using BlackSharp.Core.Globalization;
using System.Globalization;

namespace BlackSharp.HardwareMonitoring.Service.Hosting
{
    /// <summary>
    /// Provides the hardware monitoring culture implementation used by the hardware monitoring system.
    /// </summary>
    internal static class HardwareMonitoringCulture
    {
        #region Fields

        /// <summary>
        /// Defines the default culture name.
        /// </summary>
        public const string DefaultName = "en-US";

        #endregion

        #region Public

        /// <summary>
        /// Processes normalize for the hardware monitoring culture component.
        /// </summary>
        /// <param name="cultureName">The culture name used by the operation.</param>
        /// <returns>The value produced by normalize.</returns>
        public static string Normalize(string cultureName)
        {
            if (string.IsNullOrWhiteSpace(cultureName))
            {
                return DefaultName;
            }

            try
            {
                return CultureInfo.GetCultureInfo(cultureName).Name;
            }
            catch (CultureNotFoundException)
            {
                return DefaultName;
            }
        }

        /// <summary>
        /// Updates current.
        /// </summary>
        /// <param name="cultureName">The culture name used by the operation.</param>
        public static void SetCurrent(string cultureName)
        {
            var culture = CultureInfo.GetCultureInfo(Normalize(cultureName));

            CultureUtilities.SetCurrent(culture);
        }

        #endregion
    }
}
