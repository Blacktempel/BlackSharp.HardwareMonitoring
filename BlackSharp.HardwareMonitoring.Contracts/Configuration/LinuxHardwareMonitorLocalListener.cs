// SPDX-License-Identifier: MPL-2.0

#if NET8_0_OR_GREATER
using System.Diagnostics.CodeAnalysis;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Security.Authentication;
using CoreLibC = BlackSharp.Core.Interop.Linux.Native.LibC;

namespace BlackSharp.HardwareMonitoring.Contracts.Configuration
{
    /// <summary>
    /// Authenticates Unix-domain service connections using kernel-provided peer credentials.
    /// </summary>
    [ExcludeFromCodeCoverage]
    internal sealed class LinuxHardwareMonitorLocalListener : IHardwareMonitorLocalListener
    {
        #region Constructor

        /// <summary>
        /// Binds the service's local socket as root.
        /// </summary>
        /// <param name="name">The local socket name.</param>
        /// <param name="user">The authorized desktop UID.</param>
        /// <exception cref="UnauthorizedAccessException">The process does not have an effective UID of zero.</exception>
        internal LinuxHardwareMonitorLocalListener(string name, uint user)
        {
            if (CoreLibC.geteuid() != 0)
            {
                throw new UnauthorizedAccessException("The local hardware monitor service must run as root.");
            }

            _user     = user;
            _listener = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);

            try
            {
                _listener.Bind(GetLinuxEndpoint(name));
                _listener.Listen(16);
            }
            catch
            {
                _listener.Dispose();
                throw;
            }
        }

        #endregion

        #region Fields

        /// <summary>
        /// Identifies the Linux socket-level option namespace.
        /// </summary>
        private const int SocketLevel = 1;

        /// <summary>
        /// Identifies the Linux option returning the credentials of a connected Unix peer.
        /// </summary>
        private const int PeerCredentialsOption = 17;

        /// <summary>
        /// Stores the Unix-domain listening socket.
        /// </summary>
        private readonly Socket _listener;

        /// <summary>
        /// Stores the desktop UID allowed to connect alongside UID zero.
        /// </summary>
        private readonly uint _user;

        #endregion

        #region Public

        /// <inheritdoc/>
        public async Task<Stream> AcceptAsync(CancellationToken cancellationToken)
        {
            // Accept sockets and return the first stream whose peer UID is permitted.
            while (true)
            {
                var socket = await _listener.AcceptAsync(cancellationToken).ConfigureAwait(false);

                try
                {
                    var user = GetLinuxPeerUser(socket);

                    if (user == 0 || user == _user)
                    {
                        return new NetworkStream(socket, true);
                    }
                }
                catch (Exception ex) when (ex is SocketException or AuthenticationException)
                {
                    // Treat socket and credential query failures as rejected connections.
                }

                socket.Dispose();
            }
        }

        /// <inheritdoc/>
        public void Dispose() => _listener.Dispose();

        #endregion

        #region Internal

        /// <summary>
        /// Connects to the local socket and checks that the peer UID is zero.
        /// </summary>
        /// <param name="name">The local socket name.</param>
        /// <param name="cancellationToken">Cancels the socket connection.</param>
        /// <returns>A stream that owns the authenticated socket.</returns>
        /// <exception cref="AuthenticationException">The peer UID is unavailable or nonzero.</exception>
        internal static async Task<Stream> ConnectAsync(string name, CancellationToken cancellationToken)
        {
            var socket = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);

            try
            {
                await socket.ConnectAsync(GetLinuxEndpoint(name), cancellationToken).ConfigureAwait(false);

                if (GetLinuxPeerUser(socket) != 0)
                {
                    throw new AuthenticationException("The local service socket is not owned by a root peer.");
                }

                return new NetworkStream(socket, true);
            }
            catch
            {
                socket.Dispose();
                throw;
            }
        }

        #endregion

        #region Private

        /// <summary>
        /// Creates a Unix-domain endpoint in the Linux abstract namespace.
        /// </summary>
        /// <param name="name">The local service instance name.</param>
        /// <returns>The Unix socket address.</returns>
        private static UnixDomainSocketEndPoint GetLinuxEndpoint(string name) => new("\0" + name);

        /// <summary>
        /// Reads the connected peer's UID from the socket credential option.
        /// </summary>
        /// <param name="socket">The connected Unix socket.</param>
        /// <returns>The peer UID.</returns>
        /// <exception cref="AuthenticationException">The returned credential structure has an unexpected length.</exception>
        private static uint GetLinuxPeerUser(Socket socket)
        {
            Span<byte> credentials = stackalloc byte[sizeof(int) + 2 * sizeof(uint)];

            if (socket.GetRawSocketOption(SocketLevel, PeerCredentialsOption, credentials) != credentials.Length)
            {
                throw new AuthenticationException("The local socket peer credentials are unavailable.");
            }

            // Linux struct ucred stores pid, uid, and gid in native byte order.
            return MemoryMarshal.Read<uint>(credentials.Slice(sizeof(int), sizeof(uint)));
        }

        #endregion
    }
}
#endif
