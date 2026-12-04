// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitoring.Client.Compatibility;
using BlackSharp.HardwareMonitoring.Contracts.Configuration;
using BlackSharp.HardwareMonitoring.Contracts.Protocol;
using BlackSharp.HardwareMonitoring.Contracts.Protocol.Messages;
using System.Net.Security;
using System.Net.Sockets;

namespace BlackSharp.HardwareMonitoring.Client.Transport
{
    /// <summary>
    /// Provides the tcp remote update client implementation used by the hardware monitoring system.
    /// </summary>
    public sealed class TcpRemoteUpdateClient : IRemoteUpdateClient
    {
        #region Constructor

        /// <summary>
        /// Initializes a new instance of the <see cref="TcpRemoteUpdateClient"/> class.
        /// </summary>
        /// <param name="connectionOptions">The connection options used by the operation.</param>
        /// <exception cref="ArgumentNullException">
        /// Thrown when <paramref name="connectionOptions"/> is <see langword="null"/>.
        /// </exception>
        public TcpRemoteUpdateClient(HardwareMonitorConnectionOptions connectionOptions)
        {
            _connectionOptions = connectionOptions?.Clone()
                ?? throw new ArgumentNullException(nameof(connectionOptions));
        }

        #endregion

        #region Fields

        /// <summary>
        /// Stores the connection options state associated with this instance.
        /// </summary>
        private readonly HardwareMonitorConnectionOptions _connectionOptions;

        #endregion

        #region Public

        /// <inheritdoc/>
        public Task<RemoteUpdateStatus> CancelAsync(string jobID, CancellationToken cancellationToken)
        {
            return SendAsync(
                new CancelRemoteUpdateProtocolMessage
                {
                    RemoteUpdateRequest = new RemoteUpdateRequest
                    {
                        JobID = jobID ?? string.Empty,
                    },
                },
                cancellationToken);
        }

        /// <inheritdoc/>
        public Task<RemoteUpdateStatus> CheckAsync(bool repair, CancellationToken cancellationToken)
        {
            return SendAsync(
                new CheckRemoteUpdateProtocolMessage
                {
                    RemoteUpdateRequest = new RemoteUpdateRequest
                    {
                        Repair = repair,
                    },
                },
                cancellationToken);
        }

        /// <inheritdoc/>
        public Task<RemoteUpdateStatus> GetStatusAsync(CancellationToken cancellationToken)
        {
            return SendAsync(new GetRemoteUpdateStatusProtocolMessage(), cancellationToken);
        }

        /// <inheritdoc/>
        public Task<RemoteUpdateStatus> StartAsync(
            string clientRequestID,
            bool repair,
            CancellationToken cancellationToken,
            int userCancellationTimeoutSeconds = 30)
        {
            return SendAsync(
                new StartRemoteUpdateProtocolMessage
                {
                    RemoteUpdateRequest = new RemoteUpdateRequest
                    {
                        ClientRequestID = string.IsNullOrWhiteSpace(clientRequestID)
                            ? Guid.NewGuid().ToString("D")
                            : clientRequestID,
                        Repair                         = repair,
                        UserCancellationTimeoutSeconds = Math.Min(Math.Max(userCancellationTimeoutSeconds, 5), 300),
                    },
                },
                cancellationToken);
        }

        #endregion

        #region Private

        /// <summary>
        /// Opens an authenticated local IPC stream or a TCP stream with optional TLS.
        /// </summary>
        /// <param name="client">The TCP socket, or null for local IPC.</param>
        /// <param name="cancellationToken">Cancels the connection and transport negotiation.</param>
        /// <returns>The connected protocol stream.</returns>
        private async Task<Stream> CreateStreamAsync(TcpClient client, CancellationToken cancellationToken)
        {
            if (_connectionOptions.UseLocalTransport)
            {
                return await HardwareMonitorLocalTransport.ConnectAsync(
                    _connectionOptions.Port, cancellationToken, _connectionOptions.LocalTransportApplicationID)
                    .ConfigureAwait(false);
            }

            await FrameworkCompatibility
                .ConnectAsync(client, _connectionOptions.Host, _connectionOptions.Port, cancellationToken)
                .ConfigureAwait(false);
            Stream stream = client.GetStream();

            if (!_connectionOptions.UseTLS)
            {
                return stream;
            }

            // Apply the configured certificate validation policy to the TLS stream.
            var sslStream = new SslStream(stream, false, ServerCertificateValidation.Create(_connectionOptions));

            await FrameworkCompatibility
                .AuthenticateAsClientAsync(sslStream, _connectionOptions.Host, cancellationToken)
                .ConfigureAwait(false);

            return sslStream;
        }

        /// <summary>
        /// Sends a remote update request over a new authenticated connection.
        /// </summary>
        /// <param name="request">The remote update operation to send.</param>
        /// <param name="cancellationToken">Cancels the request.</param>
        /// <returns>The remote update status returned by the service.</returns>
        /// <exception cref="InvalidOperationException">
        /// The service rejects the Hello or update request, reports an incompatible protocol, or returns an invalid update response.
        /// </exception>
        private async Task<RemoteUpdateStatus> SendAsync(
            HardwareMonitorProtocolMessage request,
            CancellationToken cancellationToken)
        {
            using var timeoutSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);

            timeoutSource.CancelAfter(TimeSpan.FromSeconds(15));

            var requestToken = timeoutSource.Token;

            using TcpClient client = _connectionOptions.UseLocalTransport ? null : new();

            using Stream stream = await CreateStreamAsync(client, requestToken).ConfigureAwait(false);

            // Send the Hello with a token only for TCP and check the update protocol version in the response.
            var helloRequestID = DateTime.UtcNow.Ticks;

            await HardwareMonitorProtocolStream.WriteMessageAsync(
                stream,
                new HelloProtocolMessage
                {
                    RequestID           = helloRequestID,
                    AuthenticationToken = _connectionOptions.UseLocalTransport ? string.Empty : _connectionOptions.AuthenticationToken,
                },
                requestToken).ConfigureAwait(false);

            var helloResponse = await HardwareMonitorProtocolStream
                .ReadMessageAsync(stream, requestToken)
                .ConfigureAwait(false);

            if (helloResponse is ErrorProtocolMessage helloError)
            {
                throw new InvalidOperationException(helloError.ErrorMessage);
            }

            if (helloResponse.ToMessage<HelloResultProtocolMessage>().Capabilities?.RemoteUpdateProtocolVersion
                != HardwareMonitorProtocolDefaults.RemoteUpdateProtocolVersion)
            {
                throw new InvalidOperationException("The service does not support the compatible remote update protocol.");
            }

            var requestID = helloRequestID + 1;

            request.RequestID = requestID;

            await HardwareMonitorProtocolStream.WriteMessageAsync(
                stream,
                request,
                requestToken).ConfigureAwait(false);

            var response = await HardwareMonitorProtocolStream
                .ReadMessageAsync(stream, requestToken)
                .ConfigureAwait(false);

            if (response is ErrorProtocolMessage error)
            {
                throw new InvalidOperationException(error.ErrorMessage);
            }

            if (response is not RemoteUpdateStatusProtocolMessage status
             || status.RemoteUpdateStatus == null)
            {
                throw new InvalidOperationException("The service returned an invalid update response.");
            }

            return status.RemoteUpdateStatus;
        }

        #endregion
    }
}
