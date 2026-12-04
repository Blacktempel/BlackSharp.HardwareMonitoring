// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitoring.Contracts.Telemetry;

namespace BlackSharp.HardwareMonitoring.Contracts.Protocol
{
    /// <summary>
    /// Provides the hardware monitor delta applier implementation used by the hardware monitoring system.
    /// </summary>
    public static class HardwareMonitorDeltaApplier
    {
        #region Public

        /// <summary>
        /// Applies delta.
        /// </summary>
        /// <param name="snapshot">The snapshot used by the operation.</param>
        /// <param name="delta">The delta used by the operation.</param>
        /// <returns>The value produced by apply delta.</returns>
        /// <exception cref="ArgumentNullException">
        /// Thrown when <paramref name="snapshot"/> is <see langword="null"/>.
        /// </exception>
        public static HardwareMonitorSnapshot ApplyDelta(HardwareMonitorSnapshot snapshot, HardwareMonitorDelta delta)
        {
            if (snapshot == null)
            {
                throw new ArgumentNullException(nameof(snapshot));
            }

            if (delta == null)
            {
                throw new ArgumentNullException(nameof(delta));
            }

            var context  = new DeltaContext(delta);

            // Index the wire-format updates once, then apply them recursively while preserving unchanged model instances.
            var hardware = ApplyHardwareUpdates(snapshot.Hardware, context);

            return new HardwareMonitorSnapshot
            {
                SnapshotRevision                 = delta.SnapshotRevision,
                SensorUpdateDurationMilliseconds = delta.SensorUpdateDurationMilliseconds,
                Hardware                         = hardware,
                DriverError                      = delta.DriverError,
                DriverAssemblyVersion            = delta.DriverAssemblyVersion,
                DriverHash                       = delta.DriverHash,
                SMBusCandidates                  = delta.SMBusCandidates,
                ProviderDiagnostics              = delta.ProviderDiagnostics ?? snapshot.ProviderDiagnostics,
                TimestampUtc                     = delta.TimestampUtc,
            };
        }

        #endregion

        #region Private

        /// <summary>
        /// Applies hardware updates.
        /// </summary>
        /// <param name="hardware">The hardware used by the operation.</param>
        /// <param name="context">The context used by the operation.</param>
        /// <returns>The apply hardware updates entries.</returns>
        private static IReadOnlyList<HardwareModel> ApplyHardwareUpdates(
            IReadOnlyList<HardwareModel> hardware,
            DeltaContext context)
        {
            hardware ??= Array.Empty<HardwareModel>();

            HardwareModel[] result = null;

            // Copy on first change so a no-op delta returns the original collection by reference.
            for (int index = 0; index < hardware.Count; ++index)
            {
                var current = hardware[index];
                var updated = ApplyDeltaToHardware(current, context);

                if (ReferenceEquals(current, updated))
                {
                    continue;
                }

                result ??= hardware.ToArray();
                result[index] = updated;
            }

            return result ?? hardware;
        }

        /// <summary>
        /// Applies delta to hardware.
        /// </summary>
        /// <param name="hardware">The hardware used by the operation.</param>
        /// <param name="context">The context used by the operation.</param>
        /// <returns>The value produced by apply delta to hardware.</returns>
        private static HardwareModel ApplyDeltaToHardware(HardwareModel hardware, DeltaContext context)
        {
            // Group updates and removals by hardware ID before walking the tree; each node can then consume only its own
            // changes without repeatedly scanning the complete delta.
            var hardwareID = hardware.HardwareID ?? string.Empty;

            List<SensorModel> sensorUpdates               = null;
            List<ControlModel> controlUpdates             = null;
            IReadOnlyList<HardwareStateModel> stateUpdate = null;
            HashSet<string> removedSensors                = null;
            HashSet<string> removedControls               = null;

            context.ChangedSensors ?.TryGetValue(hardwareID, out sensorUpdates  );
            context.ChangedControls?.TryGetValue(hardwareID, out controlUpdates );
            context.ChangedStates  ?.TryGetValue(hardwareID, out stateUpdate    );
            context.RemovedSensors ?.TryGetValue(hardwareID, out removedSensors );
            context.RemovedControls?.TryGetValue(hardwareID, out removedControls);

            var sensors = ApplyItemUpdates(hardware.Sensors, sensorUpdates, removedSensors, sensor => sensor.SensorID);

            var controls = ApplyItemUpdates(
                hardware.Controls,
                controlUpdates,
                removedControls,
                control => control.ControlID);

            var state       = stateUpdate ?? hardware.State;
            var subHardware = ApplyHardwareUpdates(hardware.SubHardware, context);

            if (ReferenceEquals(sensors    , hardware.Sensors    )
             && ReferenceEquals(controls   , hardware.Controls   )
             && ReferenceEquals(state      , hardware.State      )
             && ReferenceEquals(subHardware, hardware.SubHardware))
            {
                return hardware;
            }

            return new HardwareModel
            {
                HardwareID   = hardware.HardwareID,
                Name         = hardware.Name,
                HardwareKind = hardware.HardwareKind,
                Manufacturer = hardware.Manufacturer,
                Model        = hardware.Model,
                SerialNumber = hardware.SerialNumber,
                Information  = hardware.Information,
                State        = state,
                Sensors      = sensors,
                Controls     = controls,
                SubHardware  = subHardware,
            };
        }

        /// <summary>
        /// Applies item updates.
        /// </summary>
        /// <typeparam name="TItem">The item type.</typeparam>
        /// <param name="items">The items used by the operation.</param>
        /// <param name="updates">The updates used by the operation.</param>
        /// <param name="removedIDs">The removed IDs used by the operation.</param>
        /// <param name="getItemID">The get item identifier.</param>
        /// <returns>The apply item updates entries.</returns>
        private static IReadOnlyList<TItem> ApplyItemUpdates<TItem>(
            IReadOnlyList<TItem> items,
            IReadOnlyList<TItem> updates,
            ISet<string> removedIDs,
            Func<TItem, string> getItemID)
        {
            items      ??= Array.Empty<TItem>();
            updates    ??= Array.Empty<TItem>();

            if (updates.Count == 0 && (removedIDs == null || removedIDs.Count == 0))
            {
                return items;
            }

            var replacements = new Dictionary<string, TItem>(updates.Count, StringComparer.OrdinalIgnoreCase);

            // Index updates by stable ID so replacements retain the original item order while removals are filtered.
            foreach (var update in updates)
            {
                replacements[getItemID(update) ?? string.Empty] = update;
            }

            var result   = new List<TItem>(items.Count + replacements.Count);
            var addedIDs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            // Preserve original order while applying replacements and filtering explicit removals.
            foreach (var item in items)
            {
                var itemID = getItemID(item) ?? string.Empty;

                if (removedIDs?.Contains(itemID) == true)
                {
                    continue;
                }

                result.Add(replacements.TryGetValue(itemID, out var replacement)
                    ? replacement
                    : item);

                addedIDs.Add(itemID);
            }

            foreach (var update in updates)
            {
                var itemID = getItemID(update) ?? string.Empty;

                if (removedIDs?.Contains(itemID) != true && addedIDs.Add(itemID))
                {
                    result.Add(replacements[itemID]);
                }
            }

            if (result.Count == items.Count)
            {
                bool unchanged = true;

                for (int index = 0; index < result.Count; ++index)
                {
                    if (!ReferenceEquals(result[index], items[index]))
                    {
                        unchanged = false;
                        break;
                    }
                }

                if (unchanged)
                {
                    return items;
                }
            }

            return result;
        }

        /// <summary>
        /// Adds changed item.
        /// </summary>
        /// <typeparam name="TItem">The item type.</typeparam>
        /// <param name="updates">The updates used by the operation.</param>
        /// <param name="hardwareID">The hardware identifier.</param>
        /// <param name="item">The item used by the operation.</param>
        /// <returns>The add changed item entries.</returns>
        private static Dictionary<string, List<TItem>> AddChangedItem<TItem>(
            Dictionary<string, List<TItem>> updates,
            string hardwareID,
            TItem item)
            where TItem : class
        {
            if (item == null)
            {
                return updates;
            }

            hardwareID ??= string.Empty;
            updates ??= new Dictionary<string, List<TItem>>(StringComparer.OrdinalIgnoreCase);

            if (!updates.TryGetValue(hardwareID, out var items))
            {
                items = new List<TItem>();

                updates.Add(hardwareID, items);
            }

            items.Add(item);

            return updates;
        }

        /// <summary>
        /// Adds removal.
        /// </summary>
        /// <param name="removals">The removals used by the operation.</param>
        /// <param name="removal">The removal used by the operation.</param>
        /// <returns>The value produced by add removal.</returns>
        private static Dictionary<string, HashSet<string>> AddRemoval(
            Dictionary<string, HashSet<string>> removals,
            HardwareItemRemovalModel removal)
        {
            if (removal == null)
            {
                return removals;
            }

            var hardwareID = removal.HardwareID ?? string.Empty;

            removals ??= new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase);

            if (!removals.TryGetValue(hardwareID, out var itemIDs))
            {
                itemIDs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

                removals.Add(hardwareID, itemIDs);
            }

            itemIDs.Add(removal.ItemID ?? string.Empty);

            return removals;
        }

        #endregion

        #region Nested Types

        /// <summary>
        /// Provides the delta context implementation used by the hardware monitoring system.
        /// </summary>
        sealed class DeltaContext
        {
            #region Constructor

            /// <summary>
            /// Initializes a new instance of the <see cref="DeltaContext"/> class.
            /// </summary>
            /// <param name="delta">The delta used by the operation.</param>
            public DeltaContext(HardwareMonitorDelta delta)
            {
                // Convert transport-oriented flat lists into lookup structures optimized for recursive application.
                foreach (var update in delta.ChangedSensors ?? Array.Empty<SensorUpdateModel>())
                {
                    ChangedSensors = AddChangedItem(ChangedSensors, update?.HardwareID, update?.Sensor);
                }

                foreach (var update in delta.ChangedControls ?? Array.Empty<ControlUpdateModel>())
                {
                    ChangedControls = AddChangedItem(ChangedControls, update?.HardwareID, update?.Control);
                }

                foreach (var update in delta.ChangedStates ?? Array.Empty<HardwareStateUpdateModel>())
                {
                    if (update != null)
                    {
                        ChangedStates ??= new Dictionary<string, IReadOnlyList<HardwareStateModel>>(StringComparer.OrdinalIgnoreCase);

                        ChangedStates[update.HardwareID ?? string.Empty] = update.State;
                    }
                }

                foreach (var removal in delta.RemovedSensors ?? Array.Empty<HardwareItemRemovalModel>())
                {
                    RemovedSensors = AddRemoval(RemovedSensors, removal);
                }

                foreach (var removal in delta.RemovedControls ?? Array.Empty<HardwareItemRemovalModel>())
                {
                    RemovedControls = AddRemoval(RemovedControls, removal);
                }
            }

            #endregion

            #region Properties

            /// <summary>
            /// Gets or sets the changed sensors associated with this instance.
            /// </summary>
            public Dictionary<string, List<SensorModel>> ChangedSensors { get; private set; }

            /// <summary>
            /// Gets or sets the changed controls associated with this instance.
            /// </summary>
            public Dictionary<string, List<ControlModel>> ChangedControls { get; private set; }

            /// <summary>
            /// Gets or sets the changed states associated with this instance.
            /// </summary>
            public Dictionary<string, IReadOnlyList<HardwareStateModel>> ChangedStates { get; private set; }

            /// <summary>
            /// Gets or sets the removed sensors.
            /// </summary>
            public Dictionary<string, HashSet<string>> RemovedSensors { get; private set; }

            /// <summary>
            /// Gets or sets the removed controls.
            /// </summary>
            public Dictionary<string, HashSet<string>> RemovedControls { get; private set; }

            #endregion
        }

        #endregion
    }
}
