// SPDX-License-Identifier: MPL-2.0

using System.Text.Json.Serialization;

namespace BlackSharp.HardwareMonitoring.Contracts.Protocol.Messages
{
    /// <summary>
    /// Authenticates a new protocol connection.
    /// </summary>
    public sealed class HelloProtocolMessage : HardwareMonitorProtocolMessage
    {
        #region Properties

        /// <inheritdoc/>
        public override HardwareMonitorProtocolMessageKind Kind => HardwareMonitorProtocolMessageKind.Hello;

        /// <summary>
        /// Gets or sets the authentication token.
        /// </summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public string AuthenticationToken { get; set; }

        #endregion
    }
}
