// SPDX-License-Identifier: MPL-2.0

namespace BlackSharp.HardwareMonitoring.Contracts.Protocol.Messages
{
    /// <summary>
    /// Identifies a protocol message and correlates it with a client request.
    /// </summary>
    public abstract class HardwareMonitorProtocolMessage
    {
        #region Properties

        /// <summary>
        /// Gets the protocol operation represented by this message.
        /// </summary>
        public abstract HardwareMonitorProtocolMessageKind Kind { get; }

        /// <summary>
        /// Gets or sets the request identifier.
        /// </summary>
        public long RequestID { get; set; }

        #endregion

        #region Public

        /// <summary>
        /// Returns this message as the requested concrete type.
        /// </summary>
        /// <typeparam name="TMessage">The expected protocol message type.</typeparam>
        /// <returns>This message as <typeparamref name="TMessage"/>.</returns>
        /// <exception cref="InvalidDataException">The message has another concrete type.</exception>
        public TMessage ToMessage<TMessage>() where TMessage : HardwareMonitorProtocolMessage
        {
            return this as TMessage
                ?? throw new InvalidDataException($"Expected {typeof(TMessage).Name}, received {Kind}.");
        }

        #endregion
    }
}
