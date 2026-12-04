// SPDX-License-Identifier: MPL-2.0

using BlackSharp.Hardware.Abstractions.Interfaces;
using BlackSharp.HardwareMonitoring.Contracts.Telemetry;
using HardwareStateKind = BlackSharp.Hardware.Abstractions.Enums.HardwareStateKind;
using HardwareStorageAuthenticityStatus = BlackSharp.Hardware.Storage.Smart.StorageAuthenticityStatus;
using HardwareStorageAuthenticityStatusExtensions = BlackSharp.Hardware.Storage.Extensions.StorageAuthenticityStatusExtensions;
using MonitorHardwareStateKind = BlackSharp.HardwareMonitoring.Contracts.Telemetry.HardwareStateKind;

namespace BlackSharp.HardwareMonitoring.Backend.BlackSharp.Mapping
{
    /// <summary>
    /// Maps mutable hardware state while retaining unchanged transport models.
    /// </summary>
    internal static class BlackSharpHardwareMonitorStateMapper
    {
        #region Internal

        /// <summary>
        /// Maps state.
        /// </summary>
        /// <param name="state">The state used by the operation.</param>
        /// <param name="previous">The previous used by the operation.</param>
        /// <returns>The value produced by map state.</returns>
        internal static HardwareStateModel MapState(IHardwareState state, HardwareStateModel previous)
        {
            var children  = MapStateCollection(state.Children, previous?.Children);
            var stateKind = MapStateKind(state.StateKind);
            var rawValue  = MapRawValue(state);

            if (previous           != null
             && previous.StateID   == (state.ID   ?? string.Empty)
             && previous.Name      == (state.Name ?? string.Empty)
             && previous.StateKind == stateKind
             && previous.Value     == (state.Value    ?? string.Empty)
             && previous.RawValue  == rawValue
             && ReferenceEquals(previous.Children, children))
            {
                return previous;
            }

            return new HardwareStateModel
            {
                StateID   = state.ID   ?? string.Empty,
                Name      = state.Name ?? string.Empty,
                StateKind = stateKind,
                Value     = state.Value ?? string.Empty,
                RawValue  = rawValue,
                Children  = children,
            };
        }

        /// <summary>
        /// Maps state collection.
        /// </summary>
        /// <param name="states">The states used by the operation.</param>
        /// <param name="previous">The previous used by the operation.</param>
        /// <returns>The map state collection entries.</returns>
        internal static IReadOnlyList<HardwareStateModel> MapStateCollection(
            IReadOnlyList<IHardwareState> states,
            IReadOnlyList<HardwareStateModel> previous)
        {
            states   ??= Array.Empty<IHardwareState>();
            previous ??= Array.Empty<HardwareStateModel>();

            List<HardwareStateModel> result = null;

            // Reuse unchanged state models by index and allocate a replacement list only after the first detected difference.
            for (int index = 0; index < states.Count; ++index)
            {
                var state = states[index];

                if (state == null)
                {
                    result ??= CopyStatePrefix(previous, index, states.Count);
                    continue;
                }

                var previousItem = index < previous.Count
                    ? previous[index]
                    : null;
                var mapped = MapState(state, previousItem);

                if (result != null)
                {
                    result.Add(mapped);
                }
                else if (!ReferenceEquals(mapped, previousItem))
                {
                    result = CopyStatePrefix(previous, index, states.Count);
                    result.Add(mapped);
                }
            }

            if (result == null)
            {
                if (states.Count == previous.Count)
                {
                    return previous;
                }

                result = CopyStatePrefix(previous, states.Count, states.Count);
            }

            return result.ToArray();
        }

        /// <summary>
        /// Copies state prefix.
        /// </summary>
        /// <param name="states">The states used by the operation.</param>
        /// <param name="count">The number of entries to process.</param>
        /// <param name="capacity">The capacity used by the operation.</param>
        /// <returns>The copy state prefix entries.</returns>
        internal static List<HardwareStateModel> CopyStatePrefix(IReadOnlyList<HardwareStateModel> states, int count, int capacity)
        {
            var result = new List<HardwareStateModel>(capacity);

            for (int index = 0; index < Math.Min(count, states.Count); ++index)
            {
                result.Add(states[index]);
            }

            return result;
        }

        /// <summary>
        /// Maps state kind.
        /// </summary>
        /// <param name="stateKind">The state kind used by the operation.</param>
        /// <returns>The value produced by map state kind.</returns>
        internal static MonitorHardwareStateKind MapStateKind(HardwareStateKind stateKind)
        {
            return stateKind switch
            {
                HardwareStateKind.Boolean     => MonitorHardwareStateKind.Boolean,
                HardwareStateKind.Enumeration => MonitorHardwareStateKind.Enumeration,
                HardwareStateKind.Identifier  => MonitorHardwareStateKind.Identifier,
                HardwareStateKind.Integer     => MonitorHardwareStateKind.Integer,
                HardwareStateKind.List        => MonitorHardwareStateKind.List,
                HardwareStateKind.Number      => MonitorHardwareStateKind.Number,
                HardwareStateKind.Text        => MonitorHardwareStateKind.Text,
                HardwareStateKind.Other       => MonitorHardwareStateKind.Other,
                _                             => MonitorHardwareStateKind.Unknown,
            };
        }

        #endregion

        #region Private

        /// <summary>
        /// Maps the storage authenticity finding and passes through other raw state values.
        /// </summary>
        /// <param name="state">The native hardware state.</param>
        /// <returns>The contract's raw value; unreadable authenticity values map to unavailable.</returns>
        private static string MapRawValue(IHardwareState state)
        {
            var rawValue = state.RawValue ?? string.Empty;

            if (state.StateKind != HardwareStateKind.Enumeration
             || state.ID?.EndsWith(StorageAuthenticityStatusExtensions.StateIDSuffix, StringComparison.Ordinal) != true)
            {
                return rawValue;
            }

            if (!HardwareStorageAuthenticityStatusExtensions.TryParseRawValue(rawValue, out var status))
            {
                return StorageAuthenticityStatus.Unavailable.ToRawValue();
            }

            return MapStorageAuthenticityStatus(status).ToRawValue();
        }

        /// <summary>
        /// Maps the native storage finding to its telemetry counterpart.
        /// </summary>
        /// <param name="status">The native storage authenticity finding.</param>
        /// <returns>The corresponding telemetry finding.</returns>
        private static StorageAuthenticityStatus MapStorageAuthenticityStatus(HardwareStorageAuthenticityStatus status)
        {
            return status switch
            {
                HardwareStorageAuthenticityStatus.ControllerMismatch => StorageAuthenticityStatus.ControllerMismatch,
                HardwareStorageAuthenticityStatus.IdentityMismatch   => StorageAuthenticityStatus.IdentityMismatch,
                HardwareStorageAuthenticityStatus.KnownFirmware      => StorageAuthenticityStatus.KnownFirmware,
                HardwareStorageAuthenticityStatus.NoDiscrepancy      => StorageAuthenticityStatus.NoDiscrepancy,
                _                                                    => StorageAuthenticityStatus.Unavailable,
            };
        }

        #endregion
    }
}
