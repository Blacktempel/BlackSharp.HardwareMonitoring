// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitoring.Contracts.Telemetry;
using System.Text.Json.Serialization;

namespace BlackSharp.HardwareMonitoring.Contracts.Protocol
{
    /// <summary>
    /// Defines the scope of a hardware report on the monitored system.
    /// </summary>
    public sealed class HardwareMonitorReportOptions
    {
        #region Fields

        /// <summary>
        /// Lists the categories available for export.
        /// </summary>
        private static readonly HardwareKind[] s_categories
            = Enum.GetValues(typeof(HardwareKind))
                  .Cast<HardwareKind>()
                  .Where(kind => kind != HardwareKind.Unknown)
                  .ToArray();

        #endregion

        #region Properties

        /// <summary>
        /// Gets the requested report detail level.
        /// </summary>
        public HardwareMonitorReportKind ReportKind { get; init; } = HardwareMonitorReportKind.Standard;

        /// <summary>
        /// Gets the selected hardware categories.
        /// </summary>
        public HardwareKind[] Categories { get; init; } = s_categories.ToArray();

        /// <summary>
        /// Gets whether the report includes the user name.
        /// </summary>
        public bool IncludeUserName { get; init; } = false;

        /// <summary>
        /// Gets whether the report includes the computer name.
        /// </summary>
        public bool IncludeComputerName { get; init; } = false;

        /// <summary>
        /// Gets whether the validated selection covers every category.
        /// </summary>
        [JsonIgnore]
        public bool IncludesAllCategories => Categories.Length == s_categories.Length;

        #endregion

        #region Public

        /// <summary>
        /// Checks the report selection.
        /// </summary>
        /// <exception cref="ArgumentException">The report kind or category selection is invalid.</exception>
        public void Validate()
        {
            if (!Enum.IsDefined(typeof(HardwareMonitorReportKind), ReportKind))
            {
                throw new ArgumentException("Invalid hardware report kind.", nameof(ReportKind));
            }

            if (Categories == null
             || Categories.Length == 0
             || Categories.Length > s_categories.Length
             || Categories.Except(s_categories).Any()
             || Categories.Distinct().Count() != Categories.Length)
            {
                throw new ArgumentException("Select one or more distinct hardware categories.", nameof(Categories));
            }
        }

        #endregion
    }
}
