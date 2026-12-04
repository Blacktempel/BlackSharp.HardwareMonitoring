// SPDX-License-Identifier: MPL-2.0

using BlackSharp.Core.Interop.Linux.Native;
using Microsoft.Win32.SafeHandles;
using System.ComponentModel;
using System.Globalization;
using System.Runtime.InteropServices;

namespace BlackSharp.HardwareMonitoring.Contracts.Configuration
{
    /// <summary>
    /// Pins the service's protected log directory below the local application data directory.
    /// </summary>
    internal static class LinuxServiceLogDirectory
    {
        #region Fields

        /// <summary>
        /// Restricts native opens to directories.
        /// </summary>
        private const int RequireDirectory = 0x10000;

        /// <summary>
        /// Prevents native opens from following symbolic links in the final path component.
        /// </summary>
        private const int DoNotFollowLinks = 0x20000;

        /// <summary>
        /// Combines the flags used to open a directory descriptor.
        /// </summary>
        private const int DirectoryOpenFlags = LibC.O_RDONLY | LibC.O_CLOEXEC | RequireDirectory | DoNotFollowLinks;

        /// <summary>
        /// Identifies the Linux error for a missing directory entry.
        /// </summary>
        private const int NotFound = 2;

        /// <summary>
        /// Identifies the Linux error for a directory entry that already exists.
        /// </summary>
        private const int AlreadyExists = 17;

        /// <summary>
        /// Grants the owner write access and permits directory listing and traversal.
        /// </summary>
        private const uint ReadableDirectoryMode = 0x1ed; // 0755

        /// <summary>
        /// Selects the group and other write-permission bits.
        /// </summary>
        private const uint GroupOrOtherWrite = 0x12; // 0022

        /// <summary>
        /// Makes statx inspect the inode referenced by the supplied descriptor.
        /// </summary>
        private const int AtEmptyPath = 0x1000;

        /// <summary>
        /// Requests the file mode and owner UID from statx.
        /// </summary>
        private const uint StatxModeAndUserID = 0x0a;

        #endregion

        #region Internal

        /// <summary>
        /// Opens every component and verifies the final directory's owner and mode.
        /// </summary>
        /// <param name="path">The absolute service log directory path.</param>
        /// <returns>An owning handle that pins the protected directory.</returns>
        /// <exception cref="IOException">A path component cannot be opened safely, or the final directory fails the ownership or permission check.</exception>
        internal static SafeFileHandle Open(string path)
        {
            var descriptor = LibC.open("/", DirectoryOpenFlags);

            if (descriptor < 0)
            {
                throw CreateIOException(path);
            }

            var directory = new SafeFileHandle((IntPtr)descriptor, true);

            try
            {
                // Open or create each component of the path, ensuring the final directory is protected.
                foreach (var component in path.Split(new[] { '/' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    var next = OpenOrCreate(directory, component, path);

                    directory.Dispose();
                    directory = next;
                }

                EnsureProtected(directory, path);
                return directory;
            }
            catch
            {
                directory.Dispose();
                throw;
            }
        }

        /// <summary>
        /// Anchors path-based writers and log rotation to the opened directory.
        /// </summary>
        /// <param name="directory">The open handle that pins the protected directory.</param>
        /// <returns>The process-local path under <c>/proc/self/fd</c>.</returns>
        /// <remarks>The handle must remain open while a writer uses the returned path.</remarks>
        internal static string GetDescriptorPath(SafeFileHandle directory)
        {
            return "/proc/self/fd/" + directory.DangerousGetHandle().ToInt32().ToString(CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// Verifies or creates a protected directory for a group of related logs.
        /// </summary>
        /// <param name="parent">The open handle to the protected parent directory.</param>
        /// <param name="path">The parent directory path used in diagnostics.</param>
        /// <param name="name">The child directory name as a single path component.</param>
        /// <exception cref="ArgumentException"><paramref name="name"/> is not a valid single directory name.</exception>
        /// <exception cref="IOException">The child cannot be opened safely, or its ownership or permissions are unsuitable.</exception>
        internal static void EnsureChildDirectory(SafeFileHandle parent, string path, string name)
        {
            if (string.IsNullOrEmpty(name) || name is "." or ".." || name.IndexOf('/') >= 0 || name.IndexOf('\0') >= 0)
            {
                throw new ArgumentException("A single directory name is required.", nameof(name));
            }

            var childPath = Path.Combine(path, name);
            using var child = OpenOrCreate(parent, name, childPath);
            EnsureProtected(child, childPath);
        }

        #endregion

        #region Private

        /// <summary>
        /// Verifies that the opened directory belongs to the effective user and limits write access to that user.
        /// </summary>
        /// <param name="directory">The descriptor to inspect.</param>
        /// <param name="path">The directory path used in diagnostics.</param>
        /// <exception cref="IOException">The metadata is unavailable, or the owner or permissions are unsuitable.</exception>
        private static void EnsureProtected(SafeFileHandle directory, string path)
        {
            if (LibC.statx(directory.DangerousGetHandle().ToInt32(), "", AtEmptyPath, StatxModeAndUserID, out var status) != 0)
            {
                throw CreateIOException(path);
            }

            if ((status.Mask & StatxModeAndUserID) != StatxModeAndUserID
             || status.UserID != LibC.geteuid()
             || (status.Mode & GroupOrOtherWrite) != 0)
            {
                throw new IOException($"The service log directory must be owned by the service account and writable only by it: '{path}'.");
            }
        }

        /// <summary>
        /// Opens a child directory relative to its pinned parent, creating it if needed.
        /// </summary>
        /// <param name="parent">The open handle to the parent directory.</param>
        /// <param name="name">The child directory name.</param>
        /// <param name="path">The directory path to report if a native call fails.</param>
        /// <returns>An owning handle to the child directory.</returns>
        /// <exception cref="IOException">The directory cannot be opened or created safely.</exception>
        private static SafeFileHandle OpenOrCreate(SafeFileHandle parent, string name, string path)
        {
            var descriptor = OpenAt(parent, name, DirectoryOpenFlags);

            if (descriptor < 0 && Marshal.GetLastWin32Error() == NotFound)
            {
                if (MakeDirectoryAt(parent, name, ReadableDirectoryMode) != 0
                 && Marshal.GetLastWin32Error() != AlreadyExists)
                {
                    throw CreateIOException(path);
                }

                descriptor = OpenAt(parent, name, DirectoryOpenFlags);
            }

            if (descriptor < 0)
            {
                throw CreateIOException(path);
            }

            return new SafeFileHandle((IntPtr)descriptor, true);
        }

        /// <summary>
        /// Captures the last native error and associates it with the directory operation.
        /// </summary>
        /// <param name="path">The directory path used in diagnostics.</param>
        /// <returns>An I/O exception with the native error as its inner exception.</returns>
        private static IOException CreateIOException(string path)
        {
            var error = new Win32Exception(Marshal.GetLastWin32Error());

            return new IOException($"Could not open the local service log directory '{path}': {error.Message}", error);
        }

        #endregion

        #region Imports

        /// <summary>
        /// Opens an entry relative to an open directory descriptor.
        /// </summary>
        /// <param name="directory">The open handle to the parent directory.</param>
        /// <param name="name">The entry name relative to the parent directory.</param>
        /// <param name="flags">The native flags controlling how the entry is opened.</param>
        /// <returns>The opened descriptor, or a negative value on failure.</returns>
        [DllImport("libc", EntryPoint = "openat", SetLastError = true)]
        private static extern int OpenAt(SafeFileHandle directory, [MarshalAs((UnmanagedType)48)] string name, int flags);

        /// <summary>
        /// Creates a child directory relative to an open directory descriptor.
        /// </summary>
        /// <param name="directory">The open handle to the parent directory.</param>
        /// <param name="name">The child directory name.</param>
        /// <param name="mode">The requested Unix permissions, subject to the process file creation mask.</param>
        /// <returns>Zero on success, or a negative value on failure.</returns>
        [DllImport("libc", EntryPoint = "mkdirat", SetLastError = true)]
        private static extern int MakeDirectoryAt(SafeFileHandle directory, [MarshalAs((UnmanagedType)48)] string name, uint mode);

        #endregion
    }
}
