// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitoring.Client.Transport;

namespace BlackSharp.HardwareMonitoring.Client.Tests.Transport
{
    /// <summary>
    /// Supplies timestamps advanced by a test.
    /// </summary>
    internal sealed class ManualSnapshotClock : SnapshotClock
    {
        #region Fields

        /// <summary>
        /// Stores the simulated elapsed time in <see cref="TimeSpan"/> ticks.
        /// </summary>
        private long _elapsedTicks;

        #endregion

        #region Properties

        /// <inheritdoc />
        public override TimeSpan Elapsed => TimeSpan.FromTicks(Interlocked.Read(ref _elapsedTicks));

        #endregion

        #region Public

        /// <summary>
        /// Advances the clock by the specified duration.
        /// </summary>
        /// <param name="duration">The positive duration to add.</param>
        /// <exception cref="ArgumentOutOfRangeException">
        /// Thrown when <paramref name="duration"/> is zero or negative.
        /// </exception>
        public void Advance(TimeSpan duration)
        {
            if (duration <= TimeSpan.Zero)
            {
                throw new ArgumentOutOfRangeException(nameof(duration));
            }

            Interlocked.Add(ref _elapsedTicks, duration.Ticks);
        }

        #endregion
    }
}
