// SPDX-License-Identifier: MPL-2.0

using BlackSharp.Hardware.Abstractions;
using BlackSharp.Hardware.Abstractions.Interfaces;
using BlackSharp.Hardware.Models;
using BlackSharp.HardwareMonitoring.Contracts.Telemetry;
using System.Runtime.CompilerServices;
using HardwareInformationKind = BlackSharp.Hardware.Abstractions.Enums.HardwareInformationKind;
using HardwareType = BlackSharp.Hardware.Abstractions.Enums.HardwareType;
using MonitorHardwareInformationKind = BlackSharp.HardwareMonitoring.Contracts.Telemetry.HardwareInformationKind;
using MonitorHardwareKind = BlackSharp.HardwareMonitoring.Contracts.Telemetry.HardwareKind;

namespace BlackSharp.HardwareMonitoring.Backend.BlackSharp.Mapping
{
    /// <summary>
    /// Maps live hardware objects to transport models while reusing unchanged snapshot data.
    /// </summary>
    internal sealed class BlackSharpHardwareMonitorModelMapper
    {
        #region Fields

        /// <summary>
        /// Retains stable metadata plus the last versioned mapping for each live hardware instance.
        /// </summary>
        private readonly ConditionalWeakTable<IHardware, CachedHardwareMetadata> _hardwareMetadataCache = new();

        #endregion

        #region Internal

        /// <summary>
        /// Creates fallback control ID.
        /// </summary>
        /// <param name="control">The control used by the operation.</param>
        /// <returns>A new fallback control ID instance.</returns>
        internal static string CreateFallbackControlID(IControl control)
        {
            if (control is IFanControl fanControl)
            {
                return HardwareIDUtilities.CombineSegments(control.ControlType.ToString(), control.Name, fanControl.SensorID);
            }

            return HardwareIDUtilities.CombineSegments(control.ControlType.ToString(), control.Name);
        }

        /// <summary>
        /// Creates fallback hardware ID.
        /// </summary>
        /// <param name="hardware">The hardware used by the operation.</param>
        /// <returns>A new fallback hardware ID instance.</returns>
        internal static string CreateFallbackHardwareID(IHardware hardware)
        {
            return HardwareIDUtilities.CombineSegments(hardware.HardwareType.ToString(), hardware.Name);
        }

        /// <summary>
        /// Creates fallback sensor ID.
        /// </summary>
        /// <param name="sensor">The sensor used by the operation.</param>
        /// <returns>A new fallback sensor ID instance.</returns>
        internal static string CreateFallbackSensorID(ISensor sensor)
        {
            return HardwareIDUtilities.CombineSegments(sensor.SensorType.ToString(), sensor.Name);
        }

        /// <summary>
        /// Retrieves control ID.
        /// </summary>
        /// <param name="control">The control used by the operation.</param>
        /// <returns>The requested control ID.</returns>
        internal static string GetControlID(IControl control)
        {
            return string.IsNullOrWhiteSpace(control.ID)
                 ? CreateFallbackControlID(control)
                 : control.ID;
        }

        /// <summary>
        /// Retrieves hardware ID.
        /// </summary>
        /// <param name="hardware">The hardware used by the operation.</param>
        /// <returns>The requested hardware ID.</returns>
        internal static string GetHardwareID(IHardware hardware)
        {
            return string.IsNullOrWhiteSpace(hardware.ID)
                 ? CreateFallbackHardwareID(hardware)
                 : hardware.ID;
        }

        /// <summary>
        /// Retrieves sensor ID.
        /// </summary>
        /// <param name="sensor">The sensor used by the operation.</param>
        /// <returns>The requested sensor ID.</returns>
        internal static string GetSensorID(ISensor sensor)
        {
            return string.IsNullOrWhiteSpace(sensor.ID)
                 ? CreateFallbackSensorID(sensor)
                 : sensor.ID;
        }

        /// <summary>
        /// Maps a live hardware branch to its transport model.
        /// </summary>
        /// <param name="hardware">The live hardware object.</param>
        /// <param name="timestampUtc">The timestamp used for updated sensor values.</param>
        /// <param name="previous">The previous model, or <see langword="null"/> if none exists.</param>
        /// <param name="missingValueStaleThreshold">The configured missing-value stale threshold.</param>
        /// <returns>The mapped hardware branch.</returns>
        internal HardwareModel MapHardware(IHardware hardware, DateTime timestampUtc, HardwareModel previous, int missingValueStaleThreshold)
        {
            var metadata = _hardwareMetadataCache.GetValue(hardware, static item => new CachedHardwareMetadata(item));

            return MapHardware(hardware, metadata, timestampUtc, previous, missingValueStaleThreshold);
        }

        /// <summary>
        /// Maps a collection of hardware objects.
        /// </summary>
        /// <param name="hardware">The hardware objects to map.</param>
        /// <param name="timestampUtc">The timestamp used for updated sensor values.</param>
        /// <param name="previous">The corresponding collection from the previous snapshot.</param>
        /// <param name="missingValueStaleThreshold">The configured missing-value stale threshold.</param>
        /// <returns>The current hardware models.</returns>
        internal IReadOnlyList<HardwareModel> MapHardwareCollection(
            IReadOnlyList<IHardware> hardware,
            DateTime timestampUtc,
            IReadOnlyList<HardwareModel> previous,
            int missingValueStaleThreshold)
        {
            return MapHardwareCollection(hardware, null, timestampUtc, previous, missingValueStaleThreshold, true);
        }

        /// <summary>
        /// Maps top-level hardware, reusing the entire branch when the monitor has not refreshed it.
        /// </summary>
        /// <param name="hardware">The live hardware instances with their latest refresh revisions.</param>
        /// <param name="timestampUtc">The timestamp used for updated sensor values.</param>
        /// <param name="previous">The corresponding collection from the previous snapshot.</param>
        /// <param name="missingValueStaleThreshold">The configured missing-value stale threshold.</param>
        /// <param name="forceFullMapping">Whether to read every branch regardless of revision.</param>
        /// <returns>The current top-level hardware models.</returns>
        internal IReadOnlyList<HardwareModel> MapVersionedHardwareCollection(
            IReadOnlyList<HardwareRefreshEntry> hardware,
            DateTime timestampUtc,
            IReadOnlyList<HardwareModel> previous,
            int missingValueStaleThreshold,
            bool forceFullMapping = false)
        {
            return MapHardwareCollection(null, hardware, timestampUtc, previous, missingValueStaleThreshold, forceFullMapping);
        }

        /// <summary>
        /// Copies hardware prefix.
        /// </summary>
        /// <param name="hardware">The hardware used by the operation.</param>
        /// <param name="count">The number of entries to process.</param>
        /// <param name="capacity">The capacity used by the operation.</param>
        /// <returns>The copy hardware prefix entries.</returns>
        internal static List<HardwareModel> CopyHardwarePrefix(IReadOnlyList<HardwareModel> hardware, int count, int capacity)
        {
            var result = new List<HardwareModel>(capacity);

            for (int index = 0; index < Math.Min(count, hardware.Count); ++index)
            {
                result.Add(hardware[index]);
            }

            return result;
        }

        /// <summary>
        /// Processes find previous hardware for the black sharp hardware monitor backend component.
        /// </summary>
        /// <param name="hardware">The hardware used by the operation.</param>
        /// <param name="hardwareID">The hardware identifier.</param>
        /// <param name="preferredIndex">The preferred index used by the operation.</param>
        /// <returns>The value produced by find previous hardware.</returns>
        internal static HardwareModel FindPreviousHardware(
            IReadOnlyList<HardwareModel> hardware,
            string hardwareID,
            int preferredIndex)
        {
            if (preferredIndex < hardware.Count
             && StringComparer.OrdinalIgnoreCase.Equals(hardware[preferredIndex].HardwareID, hardwareID))
            {
                return hardware[preferredIndex];
            }

            foreach (var item in hardware)
            {
                if (StringComparer.OrdinalIgnoreCase.Equals(item.HardwareID, hardwareID))
                {
                    return item;
                }
            }

            return null;
        }

        /// <summary>
        /// Maps hardware kind.
        /// </summary>
        /// <param name="hardwareKind">The hardware kind used by the operation.</param>
        /// <returns>The value produced by map hardware kind.</returns>
        internal static MonitorHardwareKind MapHardwareKind(HardwareType hardwareKind)
        {
            return hardwareKind switch
            {
                HardwareType.ACPI                => MonitorHardwareKind.ACPI,
                HardwareType.AuxiliaryController => MonitorHardwareKind.AuxiliaryController,
                HardwareType.Battery             => MonitorHardwareKind.Battery,
                HardwareType.Chipset             => MonitorHardwareKind.Chipset,
                HardwareType.Cooling             => MonitorHardwareKind.Cooling,
                HardwareType.CPU                 => MonitorHardwareKind.CPU,
                HardwareType.Display             => MonitorHardwareKind.Display,
                HardwareType.EmbeddedController  => MonitorHardwareKind.EmbeddedController,
                HardwareType.Firmware            => MonitorHardwareKind.Firmware,
                HardwareType.GPU                 => MonitorHardwareKind.GPU,
                HardwareType.Memory              => MonitorHardwareKind.Memory,
                HardwareType.Network             => MonitorHardwareKind.Network,
                HardwareType.PowerMonitor        => MonitorHardwareKind.PowerMonitor,
                HardwareType.PSU                 => MonitorHardwareKind.PSU,
                HardwareType.Storage             => MonitorHardwareKind.Storage,
                HardwareType.SuperIO             => MonitorHardwareKind.SuperIO,
                HardwareType.UPS                 => MonitorHardwareKind.UPS,
                HardwareType.Other               => MonitorHardwareKind.Other,
                _                                => MonitorHardwareKind.Unknown,
            };
        }

        /// <summary>
        /// Maps a transport hardware category to the corresponding BlackSharp hardware type.
        /// </summary>
        /// <param name="hardwareKind">The transport hardware category.</param>
        /// <returns>The corresponding BlackSharp hardware type.</returns>
        internal static HardwareType MapHardwareType(MonitorHardwareKind hardwareKind)
        {
            return hardwareKind switch
            {
                MonitorHardwareKind.ACPI                => HardwareType.ACPI,
                MonitorHardwareKind.AuxiliaryController => HardwareType.AuxiliaryController,
                MonitorHardwareKind.Battery             => HardwareType.Battery,
                MonitorHardwareKind.Chipset             => HardwareType.Chipset,
                MonitorHardwareKind.Cooling             => HardwareType.Cooling,
                MonitorHardwareKind.CPU                 => HardwareType.CPU,
                MonitorHardwareKind.Display             => HardwareType.Display,
                MonitorHardwareKind.EmbeddedController  => HardwareType.EmbeddedController,
                MonitorHardwareKind.Firmware            => HardwareType.Firmware,
                MonitorHardwareKind.GPU                 => HardwareType.GPU,
                MonitorHardwareKind.Memory              => HardwareType.Memory,
                MonitorHardwareKind.Network             => HardwareType.Network,
                MonitorHardwareKind.PowerMonitor        => HardwareType.PowerMonitor,
                MonitorHardwareKind.PSU                 => HardwareType.PSU,
                MonitorHardwareKind.Storage             => HardwareType.Storage,
                MonitorHardwareKind.SuperIO             => HardwareType.SuperIO,
                MonitorHardwareKind.UPS                 => HardwareType.UPS,
                MonitorHardwareKind.Other               => HardwareType.Other,
                _                                       => HardwareType.Unknown,
            };
        }

        /// <summary>
        /// Maps information.
        /// </summary>
        /// <param name="information">The information used by the operation.</param>
        /// <returns>The value produced by map information.</returns>
        internal static InformationModel MapInformation(IHardwareInformation information)
        {
            return new InformationModel
            {
                InformationID   = information.ID ?? string.Empty,
                Name            = information.Name ?? string.Empty,
                Category        = information.Category ?? string.Empty,
                InformationKind = MapInformationKind(information.InformationKind),
                Value           = information.Value ?? string.Empty,
                RawValue        = information.RawValue ?? string.Empty,
                Children        = (information.Children ?? Array.Empty<IHardwareInformation>())
                    .Where(child => child != null)
                    .Select(MapInformation)
                    .ToArray(),
            };
        }

        /// <summary>
        /// Maps information kind.
        /// </summary>
        /// <param name="informationKind">The information kind used by the operation.</param>
        /// <returns>The value produced by map information kind.</returns>
        internal static MonitorHardwareInformationKind MapInformationKind(HardwareInformationKind informationKind)
        {
            return informationKind switch
            {
                HardwareInformationKind.Boolean     => MonitorHardwareInformationKind.Boolean,
                HardwareInformationKind.Bytes       => MonitorHardwareInformationKind.Bytes,
                HardwareInformationKind.DateTime    => MonitorHardwareInformationKind.DateTime,
                HardwareInformationKind.Enumeration => MonitorHardwareInformationKind.Enumeration,
                HardwareInformationKind.Flags       => MonitorHardwareInformationKind.Flags,
                HardwareInformationKind.Handle      => MonitorHardwareInformationKind.Handle,
                HardwareInformationKind.Identifier  => MonitorHardwareInformationKind.Identifier,
                HardwareInformationKind.Integer     => MonitorHardwareInformationKind.Integer,
                HardwareInformationKind.List        => MonitorHardwareInformationKind.List,
                HardwareInformationKind.Number      => MonitorHardwareInformationKind.Number,
                HardwareInformationKind.Text        => MonitorHardwareInformationKind.Text,
                HardwareInformationKind.Version     => MonitorHardwareInformationKind.Version,
                HardwareInformationKind.Other       => MonitorHardwareInformationKind.Other,
                _                                   => MonitorHardwareInformationKind.Unknown,
            };
        }

        #endregion

        #region Private

        /// <summary>
        /// Maps a hardware branch using metadata already retrieved for its root.
        /// </summary>
        /// <param name="hardware">The live hardware object.</param>
        /// <param name="metadata">The cached metadata for this instance.</param>
        /// <param name="timestampUtc">The timestamp used for updated sensor values.</param>
        /// <param name="previous">The corresponding model from the previous snapshot.</param>
        /// <param name="missingValueStaleThreshold">The configured missing-value stale threshold.</param>
        /// <returns>The mapped hardware branch.</returns>
        private HardwareModel MapHardware(
            IHardware hardware,
            CachedHardwareMetadata metadata,
            DateTime timestampUtc,
            HardwareModel previous,
            int missingValueStaleThreshold)
        {
            var state = hardware is IHardwareStateProvider stateProvider
                ? BlackSharpHardwareMonitorStateMapper.MapStateCollection(stateProvider.State, previous?.State)
                : Array.Empty<HardwareStateModel>();

            var sensors = BlackSharpHardwareMonitorSensorMapper.MapSensorCollection(
                hardware.Sensors, timestampUtc, previous?.Sensors, missingValueStaleThreshold);

            var controls = BlackSharpHardwareMonitorControlMapper.MapControlCollection(
                hardware.Controls, previous?.Controls);

            var subHardware = MapHardwareCollection(hardware.SubHardware, timestampUtc, previous?.SubHardware, missingValueStaleThreshold);

            if (previous != null
             && previous.HardwareID   == metadata.HardwareID
             && previous.Name         == metadata.Name
             && previous.HardwareKind == metadata.HardwareKind
             && previous.Manufacturer == metadata.Manufacturer
             && previous.Model        == metadata.Model
             && previous.SerialNumber == metadata.SerialNumber
             && ReferenceEquals(previous.Information, metadata.Information)
             && ReferenceEquals(previous.State      , state               )
             && ReferenceEquals(previous.Sensors    , sensors             )
             && ReferenceEquals(previous.Controls   , controls            )
             && ReferenceEquals(previous.SubHardware, subHardware         ))
            {
                return previous;
            }

            return new HardwareModel
            {
                HardwareID   = metadata.HardwareID,
                Name         = metadata.Name,
                HardwareKind = metadata.HardwareKind,
                Manufacturer = metadata.Manufacturer,
                Model        = metadata.Model,
                SerialNumber = metadata.SerialNumber,
                Information  = metadata.Information,
                State        = state,
                Sensors      = sensors,
                Controls     = controls,
                SubHardware  = subHardware,
            };
        }

        /// <summary>
        /// Maps either child hardware or versioned roots and preserves the current live order.
        /// </summary>
        /// <param name="hardware">The unversioned collection, if supplied.</param>
        /// <param name="entries">The versioned collection, if supplied.</param>
        /// <param name="timestampUtc">The timestamp used for updated sensor values.</param>
        /// <param name="previous">The corresponding collection from the previous snapshot.</param>
        /// <param name="missingValueStaleThreshold">The configured missing-value stale threshold.</param>
        /// <param name="forceFullMapping">Whether to bypass revision-based reuse.</param>
        /// <returns>The current hardware models.</returns>
        private IReadOnlyList<HardwareModel> MapHardwareCollection(
            IReadOnlyList<IHardware> hardware,
            IReadOnlyList<HardwareRefreshEntry> entries,
            DateTime timestampUtc,
            IReadOnlyList<HardwareModel> previous,
            int missingValueStaleThreshold,
            bool forceFullMapping)
        {
            previous ??= Array.Empty<HardwareModel>();

            var count = entries?.Count ?? hardware?.Count ?? 0;
            List<HardwareModel> result = null;

            // Follow the current topology so removed or reordered roots cannot survive from the old snapshot.
            for (int index = 0; index < count; ++index)
            {
                var entry = entries != null ? entries[index] : default;
                var item  = entries != null ? entry.Hardware : hardware[index];

                if (item == null)
                {
                    result ??= CopyHardwarePrefix(previous, index, count);
                    continue;
                }

                try
                {
                    var metadata     = _hardwareMetadataCache.GetValue(item, static key => new CachedHardwareMetadata(key));
                    var previousItem = FindPreviousHardware(previous, metadata.HardwareID, index);

                    HardwareModel mapped;

                    // A matching ID alone is not enough: rediscovery can replace the underlying instance.
                    if (!forceFullMapping
                     && metadata.MappedModel != null
                     && ReferenceEquals(previousItem, metadata.MappedModel)
                     && metadata.MappedRevision == entry.Revision
                     && metadata.MappedMissingValueStaleThreshold == missingValueStaleThreshold)
                    {
                        mapped = previousItem;
                    }
                    else
                    {
                        mapped = MapHardware(item, metadata, timestampUtc, previousItem, missingValueStaleThreshold);

                        if (entries != null)
                        {
                            metadata.MappedModel                      = mapped;
                            metadata.MappedRevision                   = entry.Revision;
                            metadata.MappedMissingValueStaleThreshold = missingValueStaleThreshold;
                        }
                    }

                    if (result != null)
                    {
                        result.Add(mapped);
                    }
                    else if (index >= previous.Count
                          || !ReferenceEquals(previous[index], mapped))
                    {
                        result = CopyHardwarePrefix(previous, index, count);
                        result.Add(mapped);
                    }
                }
                catch
                {
                    // A malformed or disappearing device must not hide healthy hardware.
                    result ??= CopyHardwarePrefix(previous, index, count);
                }
            }

            if (result == null)
            {
                if (count == previous.Count)
                {
                    return previous;
                }

                result = CopyHardwarePrefix(previous, count, count);
            }

            return result.ToArray();
        }

        #endregion

        #region Nested Types

        /// <summary>
        /// Stores stable metadata plus the latest versioned mapping for a live hardware instance.
        /// </summary>
        private sealed class CachedHardwareMetadata
        {
            #region Constructor

            /// <summary>
            /// Initializes a new instance of the <see cref="CachedHardwareMetadata"/> class.
            /// </summary>
            /// <param name="hardware">The hardware used by the operation.</param>
            public CachedHardwareMetadata(IHardware hardware)
            {
                HardwareID   = GetHardwareID(hardware);
                Name         = hardware.Name ?? string.Empty;
                HardwareKind = MapHardwareKind(hardware.HardwareType);
                Manufacturer = hardware.Manufacturer ?? string.Empty;
                Model        = hardware.Model ?? string.Empty;
                SerialNumber = hardware.SerialNumber ?? string.Empty;

                Information  = (hardware.Information ?? Array.Empty<IHardwareInformation>())
                    .Where(item => item != null)
                    .Select(MapInformation)
                    .ToArray();
            }

            #endregion

            #region Properties

            /// <summary>
            /// Gets the hardware identifier.
            /// </summary>
            public string HardwareID { get; }

            /// <summary>
            /// Gets the name.
            /// </summary>
            public string Name { get; }

            /// <summary>
            /// Gets the hardware kind.
            /// </summary>
            public MonitorHardwareKind HardwareKind { get; }

            /// <summary>
            /// Gets the manufacturer.
            /// </summary>
            public string Manufacturer { get; }

            /// <summary>
            /// Gets the model.
            /// </summary>
            public string Model { get; }

            /// <summary>
            /// Gets the serial number.
            /// </summary>
            public string SerialNumber { get; }

            /// <summary>
            /// Gets the information associated with this instance.
            /// </summary>
            public IReadOnlyList<InformationModel> Information { get; }

            /// <summary>
            /// Gets or sets the model produced by the last versioned mapping of this root.
            /// </summary>
            public HardwareModel MappedModel { get; set; }

            /// <summary>
            /// Gets or sets the refresh revision consumed by the last versioned mapping.
            /// </summary>
            public long MappedRevision { get; set; }

            /// <summary>
            /// Gets or sets the missing-value threshold used for the cached model.
            /// </summary>
            public int MappedMissingValueStaleThreshold { get; set; }

            #endregion
        }

        #endregion
    }
}
