// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitoring.Contracts.Telemetry;

namespace BlackSharp.HardwareMonitoring.Contracts.Protocol
{
    /// <summary>
    /// Provides the hardware monitor delta builder implementation used by the hardware monitoring system.
    /// </summary>
    public static class HardwareMonitorDeltaBuilder
    {
        #region Public

        /// <summary>
        /// Attempts to build delta.
        /// </summary>
        /// <param name="previous">The previous used by the operation.</param>
        /// <param name="current">The current used by the operation.</param>
        /// <param name="delta">When this method returns, contains the delta result.</param>
        /// <returns><see langword="true"/> when the operation succeeds; otherwise, <see langword="false"/>.</returns>
        /// <exception cref="ArgumentNullException">
        /// Thrown when <paramref name="previous"/> is <see langword="null"/>.
        /// </exception>
        public static bool TryBuildDelta(
            HardwareMonitorSnapshot previous,
            HardwareMonitorSnapshot current,
            out HardwareMonitorDelta delta)
        {
            if (previous == null)
            {
                throw new ArgumentNullException(nameof(previous));
            }

            if (current == null)
            {
                throw new ArgumentNullException(nameof(current));
            }

            var changedSensors  = new List<SensorUpdateModel>();
            var changedControls = new List<ControlUpdateModel>();
            var changedStates   = new List<HardwareStateUpdateModel>();
            var removedSensors  = new List<HardwareItemRemovalModel>();
            var removedControls = new List<HardwareItemRemovalModel>();

            // Walk both hardware trees in one pass so updates and removals are based on the same revision pair.
            if (!TryAddHardwareChanges(
                    previous.Hardware,
                    current.Hardware,
                    changedSensors,
                    changedControls,
                    changedStates,
                    removedSensors,
                    removedControls))
            {
                delta = null;

                return false;
            }

            // The base revision lets the receiver reject a delta when it has missed an earlier snapshot.
            delta = new HardwareMonitorDelta
            {
                BaseSnapshotRevision             = previous.SnapshotRevision,
                SnapshotRevision                 = current.SnapshotRevision,
                SensorUpdateDurationMilliseconds = current.SensorUpdateDurationMilliseconds,
                ChangedSensors                   = changedSensors,
                ChangedControls                  = changedControls,
                ChangedStates                    = changedStates,
                RemovedSensors                   = removedSensors,
                RemovedControls                  = removedControls,
                DriverError                      = current.DriverError,
                DriverAssemblyVersion            = current.DriverAssemblyVersion,
                DriverHash                       = current.DriverHash,
                SMBusCandidates                  = current.SMBusCandidates,
                ProviderDiagnostics              = HaveSameProviderDiagnostics(previous.ProviderDiagnostics, current.ProviderDiagnostics)
                    ? null
                    : current.ProviderDiagnostics,
                TimestampUtc                     = current.TimestampUtc,
            };

            return true;
        }

        #endregion

        #region Private

        /// <summary>
        /// Compares provider results in registration order.
        /// </summary>
        /// <param name="previous">The previous provider results.</param>
        /// <param name="current">The current provider results.</param>
        /// <returns>Whether both collections contain the same results.</returns>
        private static bool HaveSameProviderDiagnostics(
            IReadOnlyList<ProviderDiscoveryStatusModel> previous,
            IReadOnlyList<ProviderDiscoveryStatusModel> current)
        {
            previous ??= Array.Empty<ProviderDiscoveryStatusModel>();
            current  ??= Array.Empty<ProviderDiscoveryStatusModel>();

            if (previous.Count != current.Count)
            {
                return false;
            }

            // Compare each provider result at its registration index.
            for (int index = 0; index < current.Count; ++index)
            {
                var left  = previous[index];
                var right = current [index];

                if (left is null || right is null || left != right)
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>
        /// Adds item changes.
        /// </summary>
        /// <typeparam name="TItem">The item type.</typeparam>
        /// <typeparam name="TUpdate">The update type.</typeparam>
        /// <param name="hardwareID">The hardware identifier.</param>
        /// <param name="previousItems">The previous items used by the operation.</param>
        /// <param name="currentItems">The current items used by the operation.</param>
        /// <param name="changedItems">The changed items used by the operation.</param>
        /// <param name="removedItems">The removed items used by the operation.</param>
        /// <param name="getItemID">The get item identifier.</param>
        /// <param name="hasSameValue">The has same value used by the operation.</param>
        /// <param name="createUpdate">The create update used by the operation.</param>
        private static void AddItemChanges<TItem, TUpdate>(
            string hardwareID,
            IReadOnlyList<TItem> previousItems,
            IReadOnlyList<TItem> currentItems,
            List<TUpdate> changedItems,
            List<HardwareItemRemovalModel> removedItems,
            Func<TItem, string> getItemID,
            Func<TItem, TItem, bool> hasSameValue,
            Func<string, TItem, TUpdate> createUpdate)
        {
            previousItems ??= Array.Empty<TItem>();
            currentItems  ??= Array.Empty<TItem>();

            if (ReferenceEquals(previousItems, currentItems))
            {
                return;
            }

            // Preserve the compact index-based form only while both snapshots have the same ordered topology.
            if (previousItems.Count == currentItems.Count)
            {
                bool hasMatchingTopology = true;

                // Verify that every item retains the same stable ID at the same index.
                for (int index = 0; index < currentItems.Count; ++index)
                {
                    if (!StringComparer.OrdinalIgnoreCase.Equals(
                            getItemID(previousItems[index]),
                            getItemID(currentItems[index])))
                    {
                        hasMatchingTopology = false;
                        break;
                    }
                }

                if (hasMatchingTopology)
                {
                    // Emit compact updates for every indexed item whose value changed.
                    for (int index = 0; index < currentItems.Count; ++index)
                    {
                        var previousItem = previousItems[index];
                        var currentItem  = currentItems[index];

                        if (!ReferenceEquals(previousItem, currentItem)
                         && !hasSameValue(previousItem, currentItem))
                        {
                            changedItems.Add(createUpdate(hardwareID, currentItem));
                        }
                    }

                    return;
                }
            }

            var previousItemMap = new Dictionary<string, TItem>(previousItems.Count, StringComparer.OrdinalIgnoreCase);

            foreach (var previousItem in previousItems)
            {
                previousItemMap[getItemID(previousItem) ?? string.Empty] = previousItem;
            }

            var currentItemIDs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            // Emit additions and value changes while recording every current stable ID.
            foreach (var currentItem in currentItems)
            {
                var itemID = getItemID(currentItem) ?? string.Empty;

                currentItemIDs.Add(itemID);

                if (!previousItemMap.TryGetValue(itemID, out var previousItem)
                 || !ReferenceEquals(previousItem, currentItem)
                 && !hasSameValue(previousItem, currentItem))
                {
                    changedItems.Add(createUpdate(hardwareID, currentItem));
                }
            }

            // Emit removals for every previous item absent from the current ID set.
            foreach (var previousItem in previousItems)
            {
                var itemID = getItemID(previousItem) ?? string.Empty;

                if (!currentItemIDs.Contains(itemID))
                {
                    removedItems.Add(
                        new HardwareItemRemovalModel
                        {
                            HardwareID = hardwareID,
                            ItemID      = itemID,
                        });
                }
            }
        }

        /// <summary>
        /// Determines whether same control value.
        /// </summary>
        /// <param name="left">The left operand.</param>
        /// <param name="right">The right operand.</param>
        /// <returns>
        /// <see langword="true"/> when the requested condition is satisfied; otherwise, <see langword="false"/>.
        /// </returns>
        private static bool HasSameControlValue(ControlModel left, ControlModel right)
        {
            // Compare only mutable control state here; topology and hardware metadata are validated separately before a
            // delta is considered safe.
            var hasSameValue =
                   left.ControlKind         == right.ControlKind
                && left.Name                == right.Name
                && left.CanWrite            == right.CanWrite
                && left.IsWriteRestricted   == right.IsWriteRestricted
                && left.WriteSafetyNote     == right.WriteSafetyNote
                && left.IsFanControl        == right.IsFanControl
                && left.SensorID            == right.SensorID
                && left.CurrentDutyPercent  == right.CurrentDutyPercent
                && left.ManualDutyPercent   == right.ManualDutyPercent
                && left.CurrentMode         == right.CurrentMode
                && left.CanSetManualDuty    == right.CanSetManualDuty
                && left.CanSetAutomaticMode == right.CanSetAutomaticMode
                && left.CanSetCurvePoints   == right.CanSetCurvePoints
                && left.CanSetConfiguration == right.CanSetConfiguration;

            return hasSameValue
                // Backends commonly reuse the mode collection, so reference equality is the inexpensive common path.
                && (ReferenceEquals(left.SupportedModes, right.SupportedModes)
                 || left.SupportedModes.SequenceEqual(right.SupportedModes));
        }

        /// <summary>
        /// Determines whether same hardware metadata.
        /// </summary>
        /// <param name="left">The left operand.</param>
        /// <param name="right">The right operand.</param>
        /// <returns>
        /// <see langword="true"/> when the requested condition is satisfied; otherwise, <see langword="false"/>.
        /// </returns>
        private static bool HasSameHardwareMetadata(HardwareModel left, HardwareModel right)
        {
            return left.HardwareID   == right.HardwareID
                && left.Name         == right.Name
                && left.HardwareKind == right.HardwareKind
                && left.Manufacturer == right.Manufacturer
                && left.Model        == right.Model
                && left.SerialNumber == right.SerialNumber
                && HasSameInformation(left.Information, right.Information);
        }

        /// <summary>
        /// Determines whether same information.
        /// </summary>
        /// <param name="left">The left operand.</param>
        /// <param name="right">The right operand.</param>
        /// <returns>
        /// <see langword="true"/> when the requested condition is satisfied; otherwise, <see langword="false"/>.
        /// </returns>
        private static bool HasSameInformation(IReadOnlyList<InformationModel> left, IReadOnlyList<InformationModel> right)
        {
            // Compare optional information fields explicitly so additions and removals are emitted even when the hardware identity is unchanged.
            left  ??= Array.Empty<InformationModel>();
            right ??= Array.Empty<InformationModel>();

            if (ReferenceEquals(left, right))
            {
                return true;
            }

            if (left.Count != right.Count)
            {
                return false;
            }

            var leftMap = new Dictionary<string, InformationModel>(left.Count, StringComparer.OrdinalIgnoreCase);

            foreach (var item in left)
            {
                var informationID = item.InformationID ?? string.Empty;

                if (leftMap.ContainsKey(informationID))
                {
                    return false;
                }

                leftMap.Add(informationID, item);
            }

            // Match and remove every right-side information item from the left-side ID map.
            foreach (var rightItem in right)
            {
                var informationID = rightItem.InformationID ?? string.Empty;

                if (!leftMap.TryGetValue(informationID, out var leftItem))
                {
                    return false;
                }

                leftMap.Remove(informationID);

                if (!ReferenceEquals(leftItem, rightItem)
                 && !HasSameInformationValue(leftItem, rightItem))
                {
                    return false;
                }
            }

            return leftMap.Count == 0;
        }

        /// <summary>
        /// Determines whether same information value.
        /// </summary>
        /// <param name="left">The left operand.</param>
        /// <param name="right">The right operand.</param>
        /// <returns>
        /// <see langword="true"/> when the requested condition is satisfied; otherwise, <see langword="false"/>.
        /// </returns>
        private static bool HasSameInformationValue(InformationModel left, InformationModel right)
        {
            return left.Name            == right.Name
                && left.Category        == right.Category
                && left.InformationKind == right.InformationKind
                && left.Value           == right.Value
                && left.RawValue        == right.RawValue
                && HasSameInformation(left.Children, right.Children);
        }

        /// <summary>
        /// Determines whether same sensor value.
        /// </summary>
        /// <param name="left">The left operand.</param>
        /// <param name="right">The right operand.</param>
        /// <returns>
        /// <see langword="true"/> when the requested condition is satisfied; otherwise, <see langword="false"/>.
        /// </returns>
        private static bool HasSameSensorValue(SensorModel left, SensorModel right)
        {
            return left.Name                    == right.Name
                && left.SensorKind              == right.SensorKind
                && left.Value                   == right.Value
                && left.IsStale                 == right.IsStale
                && left.LastValidValue          == right.LastValidValue
                && left.StaleAfterMissingValues == right.StaleAfterMissingValues
                && left.Unit                    == right.Unit;
        }

        /// <summary>
        /// Determines whether same state.
        /// </summary>
        /// <param name="left">The left operand.</param>
        /// <param name="right">The right operand.</param>
        /// <returns>
        /// <see langword="true"/> when the requested condition is satisfied; otherwise, <see langword="false"/>.
        /// </returns>
        private static bool HasSameState(IReadOnlyList<HardwareStateModel> left, IReadOnlyList<HardwareStateModel> right)
        {
            left  ??= Array.Empty<HardwareStateModel>();
            right ??= Array.Empty<HardwareStateModel>();

            // State collections are recursive protocol data; compare IDs and values while tolerating reordered siblings.
            if (ReferenceEquals(left, right))
            {
                return true;
            }

            if (left.Count != right.Count)
            {
                return false;
            }

            var leftMap = new Dictionary<string, HardwareStateModel>(left.Count, StringComparer.OrdinalIgnoreCase);

            foreach (var item in left)
            {
                var stateID = item.StateID ?? string.Empty;

                if (leftMap.ContainsKey(stateID))
                {
                    return false;
                }

                leftMap.Add(stateID, item);
            }

            // Match every right-side state recursively and remove it from the left-side ID map.
            foreach (var rightState in right)
            {
                var stateID = rightState.StateID ?? string.Empty;

                if (!leftMap.TryGetValue(stateID, out var leftState))
                {
                    return false;
                }

                leftMap.Remove(stateID);

                if (!ReferenceEquals(leftState, rightState)
                 && (leftState.Name      != rightState.Name
                  || leftState.StateKind != rightState.StateKind
                  || leftState.Value     != rightState.Value
                  || leftState.RawValue  != rightState.RawValue
                  || !HasSameState(leftState.Children, rightState.Children)))
                {
                    return false;
                }
            }

            return leftMap.Count == 0;
        }

        /// <summary>
        /// Attempts to add hardware changes.
        /// </summary>
        /// <param name="previousHardware">The previous hardware used by the operation.</param>
        /// <param name="currentHardware">The current hardware used by the operation.</param>
        /// <param name="changedSensors">The changed sensors used by the operation.</param>
        /// <param name="changedControls">The changed controls used by the operation.</param>
        /// <param name="changedStates">The changed states used by the operation.</param>
        /// <param name="removedSensors">The removed sensors used by the operation.</param>
        /// <param name="removedControls">The removed controls used by the operation.</param>
        /// <returns><see langword="true"/> when the operation succeeds; otherwise, <see langword="false"/>.</returns>
        private static bool TryAddHardwareChanges(
            IReadOnlyList<HardwareModel> previousHardware,
            IReadOnlyList<HardwareModel> currentHardware,
            List<SensorUpdateModel> changedSensors,
            List<ControlUpdateModel> changedControls,
            List<HardwareStateUpdateModel> changedStates,
            List<HardwareItemRemovalModel> removedSensors,
            List<HardwareItemRemovalModel> removedControls)
        {
            // Compare stable hardware IDs first so additions, removals, and reordered subtrees request a full snapshot.
            previousHardware ??= Array.Empty<HardwareModel>();
            currentHardware  ??= Array.Empty<HardwareModel>();

            if (ReferenceEquals(previousHardware, currentHardware))
            {
                return true;
            }

            if (previousHardware.Count != currentHardware.Count)
            {
                return false;
            }

            // Compare each aligned hardware subtree and collect its item-level changes.
            for (int index = 0; index < currentHardware.Count; ++index)
            {
                var previous = previousHardware[index];
                var current  = currentHardware[index];

                if (!string.Equals(previous.HardwareID, current.HardwareID, StringComparison.OrdinalIgnoreCase))
                {
                    return false;
                }

                if (ReferenceEquals(previous, current))
                {
                    continue;
                }

                if (!HasSameHardwareMetadata(previous, current))
                {
                    return false;
                }

                AddItemChanges(
                    current.HardwareID,
                    previous.Sensors,
                    current.Sensors,
                    changedSensors,
                    removedSensors,
                    sensor => sensor.SensorID,
                    HasSameSensorValue,
                    (hardwareID, sensor) => new SensorUpdateModel
                    {
                        HardwareID = hardwareID,
                        Sensor     = sensor,
                    });

                AddItemChanges(
                    current.HardwareID,
                    previous.Controls,
                    current.Controls,
                    changedControls,
                    removedControls,
                    control => control.ControlID,
                    HasSameControlValue,
                    (hardwareID, control) => new ControlUpdateModel
                    {
                        HardwareID = hardwareID,
                        Control    = control,
                    });

                if (!HasSameState(previous.State, current.State))
                {
                    changedStates.Add(
                        new HardwareStateUpdateModel
                        {
                            HardwareID = current.HardwareID,
                            State      = current.State,
                        });
                }

                if (!TryAddHardwareChanges(
                        previous.SubHardware,
                        current.SubHardware,
                        changedSensors,
                        changedControls,
                        changedStates,
                        removedSensors,
                        removedControls))
                {
                    return false;
                }
            }

            return true;
        }

        #endregion
    }
}
