// SPDX-License-Identifier: MPL-2.0

using BlackSharp.Hardware.Reporting;
using BlackSharp.HardwareMonitoring.Contracts.Protocol;
using BlackSharp.HardwareMonitoring.Contracts.Telemetry;

namespace BlackSharp.HardwareMonitoring.Backend.BlackSharp.Backends
{
    /// <summary>
    /// Applies the report scope to the exported snapshot.
    /// </summary>
    internal static class HardwareReportSnapshot
    {
        #region Internal

        /// <summary>
        /// Selects the report data.
        /// </summary>
        /// <param name="snapshot">The complete monitor snapshot.</param>
        /// <param name="options">The validated report selection.</param>
        /// <param name="reportOptions">The native report settings.</param>
        /// <returns>The snapshot for the report.</returns>
        internal static HardwareMonitorSnapshot Select(
            HardwareMonitorSnapshot snapshot,
            HardwareMonitorReportOptions options,
            HardwareReportOptions reportOptions)
        {
            var diagnostics = options.IncludesAllCategories
                ? snapshot.ProviderDiagnostics
                : Array.Empty<ProviderDiscoveryStatusModel>();

            var error = reportOptions.MaskIdentities(snapshot.DriverError);

            if (options.IncludesAllCategories && error == snapshot.DriverError
             && diagnostics.All(item => reportOptions.MaskIdentities(item.Error) == item.Error))
            {
                return snapshot;
            }

            return new HardwareMonitorSnapshot
            {
                SnapshotRevision                 = snapshot.SnapshotRevision,
                TimestampUtc                     = snapshot.TimestampUtc,
                SensorUpdateDurationMilliseconds = snapshot.SensorUpdateDurationMilliseconds,
                DriverAssemblyVersion            = snapshot.DriverAssemblyVersion,
                DriverHash                       = snapshot.DriverHash,
                DriverError                      = error,
                Hardware                         = options.IncludesAllCategories
                                                 ? snapshot.Hardware
                                                 : SelectHardware(snapshot.Hardware, options.Categories),
                SMBusCandidates                  = reportOptions.IncludeSMBusDiagnostics
                                                 ? snapshot.SMBusCandidates
                                                 : Array.Empty<SMBusCandidateModel>(),
                ProviderDiagnostics              = diagnostics.Select(item => new ProviderDiscoveryStatusModel
                {
                    Name                    = item.Name,
                    WasSkipped              = item.WasSkipped,
                    IsDisabled              = item.IsDisabled,
                    InitializationSucceeded = item.InitializationSucceeded,
                    DiscoverySucceeded      = item.DiscoverySucceeded,
                    HardwareCount           = item.HardwareCount,
                    Error                   = reportOptions.MaskIdentities(item.Error),
                    LastAttemptUtc          = item.LastAttemptUtc,
                }).ToArray(),
            };
        }

        #endregion

        #region Private

        /// <summary>
        /// Selects the hardware devices at the current level and their children that match the selected categories.
        /// </summary>
        /// <param name="devices">The devices at the current level.</param>
        /// <param name="categories">The selected categories.</param>
        /// <returns>The selected devices at this level.</returns>
        private static IReadOnlyList<HardwareModel> SelectHardware(IReadOnlyList<HardwareModel> devices, HardwareKind[] categories)
        {
            var selected = new List<HardwareModel>();

            // Retain selected devices and their matching children.
            foreach (var device in devices)
            {
                var children = SelectHardware(device.SubHardware, categories);

                if (!categories.Contains(device.HardwareKind))
                {
                    selected.AddRange(children);
                    continue;
                }

                selected.Add(new HardwareModel
                {
                    HardwareID   = device.HardwareID,
                    HardwareKind = device.HardwareKind,
                    Name         = device.Name,
                    Manufacturer = device.Manufacturer,
                    Model        = device.Model,
                    SerialNumber = device.SerialNumber,
                    Information  = device.Information,
                    State        = device.State,
                    Sensors      = device.Sensors,
                    Controls     = device.Controls,
                    SubHardware  = children,
                });
            }

            return selected;
        }

        #endregion
    }
}
