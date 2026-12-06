// SPDX-License-Identifier: MPL-2.0

using BlackSharp.Hardware.Abstractions.Enums;
using BlackSharp.Hardware.Abstractions.Interfaces;
using BlackSharp.HardwareMonitoring.Contracts.Telemetry;
using HardwareFanControlMode = BlackSharp.Hardware.Abstractions.Enums.FanControlMode;
using MonitorControlKind = BlackSharp.HardwareMonitoring.Contracts.Telemetry.ControlKind;
using MonitorFanControlMode = BlackSharp.HardwareMonitoring.Contracts.Telemetry.FanControlMode;

namespace BlackSharp.HardwareMonitoring.Backend.BlackSharp.Mapping
{
    /// <summary>
    /// Maps hardware controls and their write capabilities to transport models.
    /// </summary>
    internal static class BlackSharpHardwareMonitorControlMapper
    {
        #region Internal

        /// <summary>
        /// Maps a hardware control's metadata, measured duty and manual target to a transport model.
        /// </summary>
        /// <param name="control">The hardware control to map.</param>
        /// <param name="previous">The previous model, or null for an initial mapping.</param>
        /// <returns>The previous model when its values match, or a new model with the current values.</returns>
        /// <exception cref="InvalidOperationException">The control has no ID.</exception>
        internal static ControlModel MapControl(IControl control, ControlModel previous)
        {
            var controlID       = BlackSharpHardwareMonitorModelMapper.RequireProviderID(control.ID, control);
            var name            = control.Name ?? string.Empty;
            var controlKind     = MapControlKind(control.ControlType);
            var writeSafetyNote = control.WriteSafetyNote ?? string.Empty;
            var fanControl      = control as IFanControl;

            // Reuse the previous model when control metadata, capabilities and values match.
            if (HasSameControlValue(
                    previous,
                    controlID,
                    name,
                    controlKind,
                    control.CanWrite,
                    control.IsWriteRestricted,
                    writeSafetyNote,
                    fanControl))
            {
                return previous;
            }

            // Fan-only capabilities are projected conditionally while generic control metadata remains available.
            return new ControlModel
            {
                ControlID           = controlID,
                Name                = name,
                ControlKind         = controlKind,
                CanWrite            = control.CanWrite,
                IsWriteRestricted   = control.IsWriteRestricted,
                WriteSafetyNote     = writeSafetyNote,
                IsFanControl        = fanControl != null,
                SensorID            = fanControl?.SensorID ?? string.Empty,
                CurrentDutyPercent  = fanControl?.CurrentDutyPercent,
                ManualDutyPercent   = fanControl?.ManualDutyPercent,
                CurrentMode         = fanControl == null
                                        ? MonitorFanControlMode.Unknown
                                        : MapFanControlMode(fanControl.CurrentMode),
                SupportedModes      = fanControl?.SupportedModes
                                        ?.Select(MapFanControlMode)
                                        .ToArray()
                                        ?? Array.Empty<MonitorFanControlMode>(),
                CanSetManualDuty    = fanControl?.CanSetManualDuty    == true,
                CanSetAutomaticMode = fanControl?.CanSetAutomaticMode == true,
                CanSetCurvePoints   = fanControl?.CanSetCurvePoints   == true,
                CanSetConfiguration = fanControl?.CanSetConfiguration == true,
            };
        }

        /// <summary>
        /// Compares a previous model with current metadata, fan capabilities and target values.
        /// </summary>
        /// <param name="previous">The previous transport model, or null.</param>
        /// <param name="controlID">The control identifier.</param>
        /// <param name="name">The human-readable name associated with the target object.</param>
        /// <param name="controlKind">The mapped control category.</param>
        /// <param name="canWrite">Whether the current control supports writes.</param>
        /// <param name="isWriteRestricted">Whether writes are currently restricted.</param>
        /// <param name="writeSafetyNote">The current write-safety description.</param>
        /// <param name="fanControl">The current fan control, or null for other control categories.</param>
        /// <returns>
        /// Whether the previous model contains the supplied metadata and current fan-control values.
        /// </returns>
        internal static bool HasSameControlValue(
            ControlModel previous,
            string controlID,
            string name,
            MonitorControlKind controlKind,
            bool canWrite,
            bool isWriteRestricted,
            string writeSafetyNote,
            IFanControl fanControl)
        {
            // Compare identifiers, names, write policies and the optional fan-control category.
            if (previous == null
             || previous.ControlID         != controlID
             || previous.Name              != name
             || previous.ControlKind       != controlKind
             || previous.CanWrite          != canWrite
             || previous.IsWriteRestricted != isWriteRestricted
             || previous.WriteSafetyNote   != writeSafetyNote
             || previous.IsFanControl      != (fanControl != null))
            {
                return false;
            }

            if (fanControl == null)
            {
                return true;
            }

            var supportedModes = fanControl.SupportedModes
                ?? Array.Empty<HardwareFanControlMode>();

            if (previous.SensorID             != (fanControl.SensorID ?? string.Empty)
             || previous.CurrentDutyPercent   != fanControl.CurrentDutyPercent
             || previous.ManualDutyPercent    != fanControl.ManualDutyPercent
             || previous.CurrentMode          != MapFanControlMode(fanControl.CurrentMode)
             || previous.CanSetManualDuty     != fanControl.CanSetManualDuty
             || previous.CanSetAutomaticMode  != fanControl.CanSetAutomaticMode
             || previous.CanSetCurvePoints    != fanControl.CanSetCurvePoints
             || previous.CanSetConfiguration  != fanControl.CanSetConfiguration
             || previous.SupportedModes.Count != supportedModes.Count)
            {
                return false;
            }

            // Compare each supported mode with the corresponding transported mode.
            for (int index = 0; index < supportedModes.Count; ++index)
            {
                if (previous.SupportedModes[index] != MapFanControlMode(supportedModes[index]))
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>
        /// Converts a hardware control category to its protocol value.
        /// </summary>
        /// <param name="controlKind">The hardware control category.</param>
        /// <returns>The matching protocol category, or Unknown for unrecognized values.</returns>
        internal static MonitorControlKind MapControlKind(ControlType controlKind)
        {
            return controlKind switch
            {
                ControlType.Brightness        => MonitorControlKind.Brightness,
                ControlType.Clock             => MonitorControlKind.Clock,
                ControlType.Fan               => MonitorControlKind.Fan,
                ControlType.PowerLimit        => MonitorControlKind.PowerLimit,
                ControlType.Pump              => MonitorControlKind.Pump,
                ControlType.TemperatureTarget => MonitorControlKind.TemperatureTarget,
                ControlType.Voltage           => MonitorControlKind.Voltage,
                ControlType.Other             => MonitorControlKind.Other,
                _                             => MonitorControlKind.Unknown,
            };
        }

        /// <summary>
        /// Converts a hardware fan operating mode to its protocol value.
        /// </summary>
        /// <param name="mode">The hardware fan operating mode.</param>
        /// <returns>The matching protocol mode, or Unknown for unrecognized values.</returns>
        internal static MonitorFanControlMode MapFanControlMode(HardwareFanControlMode mode)
        {
            return mode switch
            {
                HardwareFanControlMode.Automatic  => MonitorFanControlMode.Automatic,
                HardwareFanControlMode.Curve      => MonitorFanControlMode.Curve,
                HardwareFanControlMode.ManualDuty => MonitorFanControlMode.ManualDuty,
                HardwareFanControlMode.Off        => MonitorFanControlMode.Off,
                _                                 => MonitorFanControlMode.Unknown,
            };
        }

        /// <summary>
        /// Maps hardware controls and reuses unchanged models and collections.
        /// </summary>
        /// <param name="controls">The current controls, or null for an empty collection.</param>
        /// <param name="previous">The previous models, or null for an initial mapping.</param>
        /// <returns>The previous collection when all mapped values match, or the current mapped controls.</returns>
        internal static IReadOnlyList<ControlModel> MapControlCollection(
            IReadOnlyList<IControl> controls,
            IReadOnlyList<ControlModel> previous)
        {
            controls ??= Array.Empty<IControl>();
            previous ??= Array.Empty<ControlModel>();

            // Allocate a replacement immediately when the number of controls changed.
            var result = controls.Count == previous.Count
                ? null
                : new ControlModel[controls.Count];

            // Map every non-null hardware control into its serializable transport representation.
            for (int index = 0; index < controls.Count; ++index)
            {
                var previousItem = index < previous.Count
                    ? previous[index]
                    : null;

                var mapped = MapControl(controls[index], previousItem);

                if (result != null)
                {
                    result[index] = mapped;
                }
                else if (!ReferenceEquals(mapped, previousItem))
                {
                    result = new ControlModel[controls.Count];

                    // Copy the unchanged controls preceding the first changed item.
                    for (int previousIndex = 0; previousIndex < index; ++previousIndex)
                    {
                        result[previousIndex] = previous[previousIndex];
                    }

                    result[index] = mapped;
                }
            }

            return result ?? previous;
        }

        #endregion
    }
}
