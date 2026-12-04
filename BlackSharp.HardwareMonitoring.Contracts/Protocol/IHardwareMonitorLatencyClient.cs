// SPDX-License-Identifier: MPL-2.0

namespace BlackSharp.HardwareMonitoring.Contracts.Protocol
{
    /// <summary>
    /// Defines the contract for hardware monitor latency client operations.
    /// </summary>
    public interface IHardwareMonitorLatencyClient
    {
        #region Public

        /// <summary>
        /// Measures round trip duration async.
        /// </summary>
        /// <param name="cancellationToken">A token that signals when the operation should be canceled.</param>
        /// <returns>The measured round trip duration async value.</returns>
        Task<long> MeasureRoundTripDurationAsync(CancellationToken cancellationToken);

        #endregion
    }
}
