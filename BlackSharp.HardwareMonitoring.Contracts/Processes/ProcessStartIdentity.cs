// SPDX-License-Identifier: MPL-2.0

using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using PlatformOperatingSystem = BlackSharp.Core.Platform.OperatingSystem;

namespace BlackSharp.HardwareMonitoring.Contracts.Processes
{
    /// <summary>
    /// Creates process-start identities that distinguish reused process identifiers.
    /// </summary>
    public static class ProcessStartIdentity
    {
        #region Fields

        /// <summary>
        /// Identifies the Linux process start-time field after the command portion of <c>/proc/&lt;pid&gt;/stat</c>.
        /// </summary>
        /// <remarks>
        /// The sliced fields begin at the third proc-stat field (state). Start time is field 22 and therefore has
        /// zero-based index 19 in that slice.
        /// </remarks>
        private const int LinuxStartTimeFieldIndexAfterCommand = 19;

        #endregion

        #region Public

        /// <summary>
        /// Attempts to get.
        /// </summary>
        /// <param name="process">The process used by the operation.</param>
        /// <param name="identity">When this method returns, contains the identity result.</param>
        /// <returns><see langword="true"/> when the operation succeeds; otherwise, <see langword="false"/>.</returns>
        public static bool TryGet(Process process, out long identity)
        {
            if (process == null)
            {
                throw new ArgumentNullException(nameof(process));
            }

            if (PlatformOperatingSystem.IsLinux())
            {
                return TryReadLinuxProcessStartTime(process.Id, out identity);
            }

            try
            {
                identity = process.StartTime.ToUniversalTime().Ticks;

                return true;
            }
            catch
            {
                identity = 0;

                return false;
            }
        }

        #endregion

        #region Internal

        /// <summary>
        /// Attempts to parse Linux proc stat.
        /// </summary>
        /// <param name="stat">The stat used by the operation.</param>
        /// <param name="startTime">When this method returns, contains the start time result.</param>
        /// <returns><see langword="true"/> when the operation succeeds; otherwise, <see langword="false"/>.</returns>
        internal static bool TryParseLinuxProcStat(string stat, out long startTime)
        {
            startTime = 0;

            if (string.IsNullOrWhiteSpace(stat))
            {
                return false;
            }

            // The command is enclosed in parentheses and can itself contain spaces
            // and closing parentheses, so only the final closing parenthesis is safe.
            var commandEndIndex = stat.LastIndexOf(')');

            if (commandEndIndex < 0 || commandEndIndex == stat.Length - 1)
            {
                return false;
            }

            var fields = stat.Substring(commandEndIndex + 1).Split(
                new[] { ' ' },
                StringSplitOptions.RemoveEmptyEntries);

            return fields.Length > LinuxStartTimeFieldIndexAfterCommand
                && long.TryParse(
                    fields[LinuxStartTimeFieldIndexAfterCommand],
                    NumberStyles.None,
                    CultureInfo.InvariantCulture,
                    out startTime)
                && startTime > 0;
        }

        #endregion

        #region Private

        /// <summary>
        /// Attempts to read Linux process start time.
        /// </summary>
        /// <param name="processID">The process identifier.</param>
        /// <param name="startTime">When this method returns, contains the start time result.</param>
        /// <returns><see langword="true"/> when the operation succeeds; otherwise, <see langword="false"/>.</returns>
        [ExcludeFromCodeCoverage]
        private static bool TryReadLinuxProcessStartTime(int processID, out long startTime)
        {
            startTime = 0;

            if (processID <= 0)
            {
                return false;
            }

            try
            {
                return TryParseLinuxProcStat(
                    File.ReadAllText(Path.Combine("/proc", processID.ToString(CultureInfo.InvariantCulture), "stat")),
                    out startTime);
            }
            catch
            {
                return false;
            }
        }

        #endregion
    }
}
