// SPDX-License-Identifier: MPL-2.0

using BlackSharp.Core.Interop.Windows;
using BlackSharp.Core.Interop.Windows.Enums;
using BlackSharp.Core.Interop.Windows.Native;
using BlackSharp.Core.Interop.Windows.Structures;
using BlackSharp.HardwareMonitoring.Contracts.Protocol;
using Microsoft.Win32.SafeHandles;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Security.Authentication;
using System.Security.Principal;

#pragma warning disable CA1416 // This call site is reachable on all platforms.

namespace BlackSharp.HardwareMonitoring.Contracts.Configuration
{
    /// <summary>
    /// Listens on a protected Windows named pipe and verifies pipe ownership on client connections.
    /// </summary>
    internal sealed class WindowsHardwareMonitorLocalListener : IHardwareMonitorLocalListener
    {
        #region Constructor

        /// <summary>
        /// Reserves the pipe name with a privileged owner and restricted client access.
        /// </summary>
        /// <param name="name">The local pipe name.</param>
        /// <param name="account">The SID of the desktop account authorized to connect.</param>
        /// <exception cref="UnauthorizedAccessException">The current account is neither SYSTEM nor an enabled administrator.</exception>
        /// <exception cref="IOException">The security descriptor or the first pipe instance could not be created.</exception>
        internal WindowsHardwareMonitorLocalListener(string name, string account)
        {
            using var identity = WindowsIdentity.GetCurrent();

            if (!identity.IsSystem && !new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator))
            {
                throw new UnauthorizedAccessException("The local hardware monitor service must run elevated.");
            }

            var desktop = new SecurityIdentifier(account);
            var owner   = identity.IsSystem ? "SY" : "BA";
            var rights  = ((uint)ClientRights).ToString("X", CultureInfo.InvariantCulture);

            // Grant only individual file rights to the desktop SID: generic write also grants pipe instance creation.
            _pipePath = GetPipePath(name);
            _security = $"O:{owner}D:P(A;;FA;;;SY)(A;;FA;;;BA)(A;;0x{rights};;;{desktop.Value})";
            _waiting  = CreatePipe(_pipePath, _security, true);
        }

        /// <summary>
        /// Takes ownership of a waiting pipe and stores its replacement factory.
        /// </summary>
        /// <param name="waiting">The initial pipe instance.</param>
        /// <param name="replacementFactory">Supplies subsequent instances of the same pipe.</param>
        /// <exception cref="ArgumentNullException">Either argument is <see langword="null"/>.</exception>
        internal WindowsHardwareMonitorLocalListener(NamedPipeServerStream waiting, IWindowsLocalPipeFactory replacementFactory)
        {
            _replacementFactory = replacementFactory ?? throw new ArgumentNullException(nameof(replacementFactory));
            _waiting            = waiting            ?? throw new ArgumentNullException(nameof(waiting));
        }

        #endregion

        #region Fields

        /// <summary>
        /// Defines the data, attribute-read, synchronization, and owner-read permissions granted to the desktop SID.
        /// </summary>
        internal const DesiredAccess ClientRights = DesiredAccess.FileReadData       | DesiredAccess.FileWriteData
                                                  | DesiredAccess.FileReadAttributes | DesiredAccess.ReadControl
                                                  | DesiredAccess.Synchronize;

        /// <summary>
        /// Identifies the Win32 duplex pipe access mode.
        /// </summary>
        private const uint PipeAccessDuplex = 0x00000003;

        /// <summary>
        /// Identifies the flag that requires an unused pipe name.
        /// </summary>
        private const uint FirstPipeInstance = 0x00080000;

        /// <summary>
        /// Identifies the pipe mode flag that rejects remote clients.
        /// </summary>
        private const uint RejectRemoteClients = 0x00000008;

        /// <summary>
        /// Identifies the Win32 sentinel for the maximum available pipe instances.
        /// </summary>
        private const uint UnlimitedPipeInstances = 255;

        /// <summary>
        /// Identifies a kernel object for security descriptor retrieval.
        /// </summary>
        private const int KernelObject = 6;

        /// <summary>
        /// Identifies the flag for querying the owner SID.
        /// </summary>
        private const uint OwnerSecurityInformation = 0x00000001;

        /// <summary>
        /// Identifies the SDDL format revision used to create the pipe descriptor.
        /// </summary>
        private const uint SddlRevision = 1;

        /// <summary>
        /// Identifies the Win32 error for a pipe with no available instances.
        /// </summary>
        private const int ErrorPipeBusy = 231;

        /// <summary>
        /// Identifies the HRESULT for Win32 ERROR_NO_DATA when the pipe client has closed its handle.
        /// </summary>
        private const int PipeClosingHResult = unchecked((int)0x800700E8);

        /// <summary>
        /// Defines the maximum delay between pipe open attempts, in milliseconds.
        /// </summary>
        private const int RetryDelayMilliseconds = 25;

        /// <summary>
        /// Stores the native path used for production pipe instances.
        /// </summary>
        private readonly string _pipePath;

        /// <summary>
        /// Stores the protected descriptor shared by production pipe instances.
        /// </summary>
        private readonly string _security;

        /// <summary>
        /// Supplies replacement instances when an initial pipe was injected.
        /// </summary>
        private readonly IWindowsLocalPipeFactory _replacementFactory;

        /// <summary>
        /// Holds the pipe instance currently available for a connection.
        /// </summary>
        private NamedPipeServerStream _waiting;

        #endregion

        #region Public

        /// <inheritdoc/>
        public async Task<Stream> AcceptAsync(CancellationToken cancellationToken)
        {
            // Wait for a client on each pipe instance and replace instances abandoned by their clients.
            while (true)
            {
                cancellationToken.ThrowIfCancellationRequested();

                var  instance    = _waiting;
                bool connected   = false;
                bool transferred = false;

                try
                {
                    // Closing the waiting handle also cancels a pending accept.
                    using (cancellationToken.Register(instance.Dispose))
                    {
                        try
                        {
                            await instance.WaitForConnectionAsync(cancellationToken).ConfigureAwait(false);
                            connected = true;
                        }
                        catch (Exception ex) when (cancellationToken.IsCancellationRequested && (ex is IOException or InvalidOperationException))
                        {
                            throw new OperationCanceledException(cancellationToken);
                        }
                        catch (IOException ex) when (ex.HResult == PipeClosingHResult)
                        {
                            // The client closed its handle before the accept completed.
                        }
                    }

                    cancellationToken.ThrowIfCancellationRequested();

                    // Keep the pipe name reserved by creating the successor while this instance is open.
                    _waiting = _replacementFactory == null
                        ? CreatePipe(_pipePath, _security, false)
                        : _replacementFactory.CreateWaitingPipe();

                    cancellationToken.ThrowIfCancellationRequested();

                    if (connected)
                    {
                        transferred = true;
                        return instance;
                    }
                }
                finally
                {
                    if (!transferred)
                    {
                        instance.Dispose();
                    }
                }
            }
        }

        /// <inheritdoc/>
        public void Dispose() => _waiting.Dispose();

        #endregion

        #region Internal

        /// <summary>
        /// Opens the local pipe with individual rights and verifies its owner on the opened handle.
        /// </summary>
        /// <param name="name">The local pipe name.</param>
        /// <param name="cancellationToken">Cancels attempts to connect.</param>
        /// <returns>A connected stream whose pipe owner is SYSTEM or the Administrators group.</returns>
        /// <exception cref="AuthenticationException">The pipe owner could not be verified as trusted.</exception>
        /// <exception cref="UnauthorizedAccessException">Windows denied access to the pipe.</exception>
        /// <exception cref="IOException">The pipe could not be opened due to a non-transient I/O error.</exception>
        /// <exception cref="TimeoutException">The pipe remained unavailable for the connection timeout.</exception>
        internal static Task<Stream> ConnectAsync(string name, CancellationToken cancellationToken)
        {
            return ConnectAsync(name, cancellationToken, true);
        }

        /// <summary>
        /// Probes for a trusted local pipe using the same rights and owner verification as a regular connection.
        /// </summary>
        /// <param name="name">The local pipe name.</param>
        /// <param name="cancellationToken">Cancels attempts to connect.</param>
        /// <returns>A trusted stream, or <see langword="null"/> if the pipe remained missing or busy.</returns>
        /// <exception cref="AuthenticationException">The pipe owner could not be verified as trusted.</exception>
        /// <exception cref="UnauthorizedAccessException">Windows denied access to the pipe.</exception>
        /// <exception cref="IOException">The pipe could not be opened due to a non-transient I/O error.</exception>
        internal static Task<Stream> TryConnectAsync(string name, CancellationToken cancellationToken)
        {
            return ConnectAsync(name, cancellationToken, false);
        }

        #endregion

        #region Private

        /// <summary>
        /// Opens the authenticated pipe. Retries when the pipe is missing or busy.
        /// </summary>
        /// <param name="name">The local pipe name.</param>
        /// <param name="cancellationToken">Cancels attempts to connect.</param>
        /// <param name="throwOnTimeout">Whether to throw instead of returning <see langword="null"/> when the pipe remains unavailable.</param>
        /// <returns>The authenticated pipe stream, or <see langword="null"/> when probing an unavailable pipe.</returns>
        /// <exception cref="TimeoutException">The pipe remained unavailable for a regular connection.</exception>
        private static async Task<Stream> ConnectAsync(string name, CancellationToken cancellationToken, bool throwOnTimeout)
        {
            var path  = GetPipePath(name);
            var timer = Stopwatch.StartNew();

            var timeout = HardwareMonitorProtocolDefaults.LocalhostConnectTimeoutMilliseconds;

            // Open the pipe, verify its owner and retry when it is missing or busy.
            while (true)
            {
                cancellationToken.ThrowIfCancellationRequested();

                // SECURITY_SQOS_PRESENT with no impersonation level bits selects anonymous client identity.
                var nativeHandle = Kernel32.CreateFile(
                    path,
                    ClientRights,
                    FileShareMode.None,
                    IntPtr.Zero,
                    FileCreationDisposition.OpenExisting,
                    FileFlagsAndAttributes.Overlapped | FileFlagsAndAttributes.SecuritySqosPresent,
                    IntPtr.Zero);

                if (nativeHandle != new IntPtr(-1))
                {
                    var handle = new SafePipeHandle(nativeHandle, true);

                    try
                    {
                        VerifyPipeOwner(handle);
                        cancellationToken.ThrowIfCancellationRequested();

#if NET11_0_OR_GREATER
                        return new NamedPipeClientStream(PipeDirection.InOut, true, handle);
#else
                        return new NamedPipeClientStream(PipeDirection.InOut, true, true, handle);
#endif
                    }
                    catch
                    {
                        handle.Dispose();
                        throw;
                    }
                }

                var error = Marshal.GetLastWin32Error();

                if (error == Win32ErrorCodes.AccessDenied)
                {
                    throw new UnauthorizedAccessException("Access to the local service pipe was denied.", new Win32Exception(error));
                }

                if (error != Win32ErrorCodes.FileNotFound && error != ErrorPipeBusy)
                {
                    throw new IOException("Could not open the local service pipe.", new Win32Exception(error));
                }

                var remaining = timeout - timer.ElapsedMilliseconds;

                if (remaining <= 0)
                {
                    cancellationToken.ThrowIfCancellationRequested();

                    if (throwOnTimeout)
                    {
                        throw new TimeoutException("Timed out connecting to the local service pipe.");
                    }

                    return null;
                }

                await Task.Delay((int)Math.Min(RetryDelayMilliseconds, remaining), cancellationToken).ConfigureAwait(false);
            }
        }

        /// <summary>
        /// Creates an overlapped byte-mode pipe and assigns the protected descriptor during creation.
        /// </summary>
        /// <param name="path">The local Windows pipe path.</param>
        /// <param name="security">The SDDL string for the owner and access rules.</param>
        /// <param name="firstInstance">Whether creation must claim an unused pipe name.</param>
        /// <returns>The waiting pipe stream.</returns>
        private static NamedPipeServerStream CreatePipe(string path, string security, bool firstInstance)
        {
            if (!AdvApi32.ConvertStringSecurityDescriptorToSecurityDescriptor(security, SddlRevision, out var descriptor, out _))
            {
                throw new IOException("Could not create the local service pipe security descriptor.",
                    new Win32Exception(Marshal.GetLastWin32Error()));
            }

            try
            {
                var attributes = new SecurityAttributes
                {
                    Length             = (uint)Marshal.SizeOf<SecurityAttributes>(),
                    SecurityDescriptor = descriptor,
                    InheritHandle      = false,
                };

                var mode = PipeAccessDuplex | (uint)FileFlagsAndAttributes.Overlapped;

                if (firstInstance)
                {
                    mode |= FirstPipeInstance;
                }

                var handle = CreateNamedPipe(path, mode, RejectRemoteClients, UnlimitedPipeInstances, 0, 0, 0, ref attributes);
                var error = Marshal.GetLastWin32Error();

                try
                {
                    if (handle.IsInvalid)
                    {
                        throw new IOException("Could not create the protected local service pipe.", new Win32Exception(error));
                    }

                    return new NamedPipeServerStream(PipeDirection.InOut, true, false, handle);
                }
                catch
                {
                    handle.Dispose();
                    throw;
                }
            }
            finally
            {
                _ = Kernel32.LocalFree(descriptor);
            }
        }

        /// <summary>
        /// Checks the owner from the connected pipe handle itself.
        /// </summary>
        /// <param name="handle">The opened named pipe handle with owner-read permission.</param>
        /// <exception cref="AuthenticationException">The owner cannot be verified as SYSTEM or Administrators.</exception>
        private static void VerifyPipeOwner(SafePipeHandle handle)
        {
            var error = GetSecurityInfo(handle, KernelObject, OwnerSecurityInformation,
                out var owner, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, out var descriptor);

            try
            {
                if (error != Win32ErrorCodes.Success || owner == IntPtr.Zero)
                {
                    throw new AuthenticationException("The local service pipe owner could not be verified.",
                        new Win32Exception((int)error));
                }

                var sid = new SecurityIdentifier(owner);

                if (!sid.IsWellKnown(WellKnownSidType.LocalSystemSid)
                 && !sid.IsWellKnown(WellKnownSidType.BuiltinAdministratorsSid))
                {
                    throw new AuthenticationException("The local service pipe is not owned by SYSTEM or Administrators.");
                }
            }
            finally
            {
                if (descriptor != IntPtr.Zero)
                {
                    _ = Kernel32.LocalFree(descriptor);
                }
            }
        }

        /// <summary>
        /// Places the endpoint in the local named pipe namespace.
        /// </summary>
        /// <param name="name">The generated pipe name.</param>
        /// <returns>The local Win32 device path.</returns>
        private static string GetPipePath(string name) => @"\\.\pipe\" + name;

        #endregion

        #region Imports

        /// <summary>
        /// Creates a Windows named pipe instance.
        /// </summary>
        /// <param name="name">The Win32 pipe path.</param>
        /// <param name="openMode">The pipe access mode and handle flags.</param>
        /// <param name="pipeMode">The transmission, read, wait, and remote-client mode flags.</param>
        /// <param name="maximumInstances">The maximum instance count, or the Win32 unlimited-instance sentinel.</param>
        /// <param name="outputBufferSize">The requested output buffer size in bytes.</param>
        /// <param name="inputBufferSize">The requested input buffer size in bytes.</param>
        /// <param name="defaultTimeout">The default wait timeout in milliseconds.</param>
        /// <param name="attributes">The security descriptor and handle inheritance settings.</param>
        /// <returns>The pipe handle, or an invalid handle on failure.</returns>
        [DllImport("kernel32.dll", EntryPoint = "CreateNamedPipeW", CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)]
        private static extern SafePipeHandle CreateNamedPipe(
            string name, uint openMode, uint pipeMode, uint maximumInstances, uint outputBufferSize,
            uint inputBufferSize, uint defaultTimeout, ref SecurityAttributes attributes);

        /// <summary>
        /// Retrieves security information from an open Windows handle.
        /// </summary>
        /// <param name="handle">The object handle.</param>
        /// <param name="objectType">The native object type identifier.</param>
        /// <param name="information">The requested security information flags.</param>
        /// <param name="owner">Receives the owner SID pointer within the descriptor.</param>
        /// <param name="group">A pointer to the primary group output slot, or zero.</param>
        /// <param name="dacl">A pointer to the discretionary ACL output slot, or zero.</param>
        /// <param name="sacl">A pointer to the system ACL output slot, or zero.</param>
        /// <param name="descriptor">Receives the security descriptor. Release it with <c>LocalFree</c>.</param>
        /// <returns>Zero on success, or a Win32 error code.</returns>
        [DllImport("advapi32.dll", ExactSpelling = true)]
        private static extern uint GetSecurityInfo(
            SafePipeHandle handle, int objectType, uint information, out IntPtr owner,
            IntPtr group, IntPtr dacl, IntPtr sacl, out IntPtr descriptor);

        #endregion
    }
}

#pragma warning restore CA1416
