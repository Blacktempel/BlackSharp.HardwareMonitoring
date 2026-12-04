// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitoring.Contracts.Export;

namespace BlackSharp.HardwareMonitoring.Contracts.Protocol
{
    /// <summary>
    /// Reads persistent sensor observations from a hardware monitoring service.
    /// </summary>
    public interface IRecordedSensorHistoryClient
    {
        /// <summary>
        /// Gets recorded sensor observations for a given hardware and sensor within a specified time interval.
        /// </summary>
        /// <param name="hardwareID">The owning hardware identifier.</param>
        /// <param name="sensorID">The sensor identifier.</param>
        /// <param name="startUtc">The inclusive interval beginning.</param>
        /// <param name="endUtc">The inclusive interval end.</param>
        /// <param name="maximumSamples">The maximum number of observations.</param>
        /// <param name="cancellationToken">Cancels the request.</param>
        /// <returns>Time-ordered recorded observations.</returns>
        Task<IReadOnlyList<SensorHistoryPoint>> GetRecordedSensorHistoryAsync(
            string hardwareID,
            string sensorID,
            DateTime startUtc,
            DateTime endUtc,
            int maximumSamples,
            CancellationToken cancellationToken);
    }
}
