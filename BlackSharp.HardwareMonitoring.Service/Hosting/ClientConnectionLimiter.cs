// SPDX-License-Identifier: MPL-2.0

using System.Net;

namespace BlackSharp.HardwareMonitoring.Service.Hosting
{
    /// <summary>
    /// Limits active connections, pending handshakes and authenticated sessions per credential.
    /// </summary>
    internal sealed class ClientConnectionLimiter
    {
        #region Constructor

        /// <summary>
        /// Initializes the connection and authentication budgets for one server instance.
        /// </summary>
        /// <param name="maximumConnections">The maximum number of pending and authenticated connections.</param>
        /// <param name="maximumPending">The maximum number of connections still awaiting authentication.</param>
        /// <param name="maximumPendingPerAddress">The pending-handshake limit for one non-loopback address.</param>
        /// <param name="maximumPerCredential">The authenticated-session limit for one credential.</param>
        internal ClientConnectionLimiter(
            int maximumConnections = 128,
            int maximumPending = 16,
            int maximumPendingPerAddress = 4,
            int maximumPerCredential = 8)
        {
            _maximumConnections       = maximumConnections;
            _maximumPending           = maximumPending;
            _maximumPendingPerAddress = maximumPendingPerAddress;
            _maximumPerCredential     = maximumPerCredential;
        }

        #endregion

        #region Fields

        /// <summary>
        /// Synchronizes all connection and handshake counters, including their leases.
        /// </summary>
        private readonly object _sync = new();

        /// <summary>
        /// Tracks pending handshakes by their normalized remote address.
        /// </summary>
        private readonly Dictionary<string, int> _pendingByAddress = new(StringComparer.Ordinal);

        /// <summary>
        /// Stores the active authenticated connection count for each credential ID.
        /// </summary>
        private readonly Dictionary<string, int> _activeByCredential = new(StringComparer.OrdinalIgnoreCase);

        /// <summary>
        /// Stores the maximum number of authenticated sessions per credential.
        /// </summary>
        private readonly int _maximumPerCredential;

        /// <summary>
        /// Limits the total number of pending and authenticated connections.
        /// </summary>
        private readonly int _maximumConnections;

        /// <summary>
        /// Limits simultaneous TLS and Hello authentication work across all addresses.
        /// </summary>
        private readonly int _maximumPending;

        /// <summary>
        /// Limits simultaneous pending handshakes from one non-loopback address.
        /// </summary>
        private readonly int _maximumPendingPerAddress;

        /// <summary>
        /// Counts all currently reserved connections, including pending handshakes.
        /// </summary>
        private int _connections;

        /// <summary>
        /// Counts connections that have not completed authentication.
        /// </summary>
        private int _pending;

        #endregion

        #region Internal

        /// <summary>
        /// Attempts to reserve both a connection slot and a pending-handshake slot.
        /// </summary>
        /// <param name="address">The peer address used for the per-address limit.</param>
        /// <returns>A lease for the reserved slots, or <see langword="null"/> when a limit is reached or the address is missing.</returns>
        /// <remarks>
        /// Local clients share one loopback address and may use the complete global handshake budget.
        /// IPv4-mapped IPv6 addresses share the same budget as their corresponding IPv4 address.
        /// </remarks>
        internal Lease TryReserve(IPAddress address)
        {
            if (address == null)
            {
                return null;
            }

            if (address.IsIPv4MappedToIPv6)
            {
                address = address.MapToIPv4();
            }

            var key = address.ToString();

            lock (_sync)
            {
                _pendingByAddress.TryGetValue(key, out var addressPending);

                var perAddressLimit = IPAddress.IsLoopback(address) ? _maximumPending : _maximumPendingPerAddress;

                if (_connections >= _maximumConnections
                 || _pending >= _maximumPending
                 || addressPending >= perAddressLimit)
                {
                    return null;
                }

                ++_connections;
                ++_pending;

                _pendingByAddress[key] = addressPending + 1;

                return new Lease(this, key);
            }
        }

        #endregion

        #region Private

        /// <summary>
        /// Releases one pending-handshake slot.
        /// </summary>
        /// <param name="address">The normalized address whose handshake count is decremented.</param>
        private void ReleasePending(string address)
        {
            --_pending;

            var count = _pendingByAddress[address] - 1;

            if (count == 0)
            {
                _pendingByAddress.Remove(address);
            }
            else
            {
                _pendingByAddress[address] = count;
            }
        }

        #endregion

        #region Nested Types

        /// <summary>
        /// Releases a pending-handshake reservation on disposal.
        /// </summary>
        internal sealed class Lease : IDisposable
        {
            #region Constructor

            /// <summary>
            /// Initializes a lease for slots already reserved by its owning limiter.
            /// </summary>
            /// <param name="owner">The limiter that owns the reserved slots.</param>
            /// <param name="address">The normalized remote address for the pending handshake.</param>
            internal Lease(ClientConnectionLimiter owner, string address)
            {
                _owner   = owner;
                _address = address;
            }

            #endregion

            #region Fields

            /// <summary>
            /// Owns the counters and synchronization object for this lease.
            /// </summary>
            private readonly ClientConnectionLimiter _owner;

            /// <summary>
            /// Identifies the address whose pending-handshake slot was reserved.
            /// </summary>
            private readonly string _address;

            /// <summary>
            /// Indicates whether this lease still owns a pending-handshake slot.
            /// </summary>
            private bool _pending = true;

            /// <summary>
            /// Stores the credential ID charged to this lease, or null if no credential quota was charged.
            /// </summary>
            private string _credentialID;

            /// <summary>
            /// Prevents the connection and handshake reservations from being released more than once.
            /// </summary>
            private bool _disposed;

            #endregion

            #region Public

            /// <summary>
            /// Releases the connection slot and any pending-handshake or credential slot held by this lease.
            /// </summary>
            public void Dispose()
            {
                lock (_owner._sync)
                {
                    if (_disposed)
                    {
                        return;
                    }

                    _disposed = true;

                    if (_pending)
                    {
                        _owner.ReleasePending(_address);
                    }

                    if (_credentialID != null)
                    {
                        var remaining = _owner._activeByCredential[_credentialID] - 1;

                        if (remaining == 0)
                        {
                            _owner._activeByCredential.Remove(_credentialID);
                        }
                        else
                        {
                            _owner._activeByCredential[_credentialID] = remaining;
                        }
                    }

                    --_owner._connections;
                }
            }

            #endregion

            #region Internal

            /// <summary>
            /// Releases a held pending-handshake slot.
            /// </summary>
            internal void CompleteAuthentication() => TryCompleteAuthentication(null);

            /// <summary>
            /// Releases the pending-handshake slot and reserves a credential slot when a credential ID is supplied.
            /// </summary>
            /// <param name="credentialID">The authenticated credential ID, or null to skip the credential quota.</param>
            /// <returns>True if a pending slot was released. False if the lease is inactive or the credential quota is full.</returns>
            internal bool TryCompleteAuthentication(string credentialID)
            {
                lock (_owner._sync)
                {
                    if (_disposed || !_pending)
                    {
                        return false;
                    }

                    if (credentialID != null)
                    {
                        _owner._activeByCredential.TryGetValue(credentialID, out var active);

                        if (active >= _owner._maximumPerCredential)
                        {
                            return false;
                        }

                        _owner._activeByCredential[credentialID] = active + 1;

                        _credentialID = credentialID;
                    }

                    _owner.ReleasePending(_address);

                    _pending = false;
                    return true;
                }
            }

            #endregion
        }

        #endregion
    }
}
