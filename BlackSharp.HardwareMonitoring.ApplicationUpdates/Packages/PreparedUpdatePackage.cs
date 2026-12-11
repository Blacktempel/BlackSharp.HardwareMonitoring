// SPDX-License-Identifier: MPL-2.0

using BlackSharp.Core.IO;
using BlackSharp.HardwareMonitoring.ApplicationUpdates.Progress;

namespace BlackSharp.HardwareMonitoring.ApplicationUpdates.Packages
{
    /// <summary>
    /// Represents an extracted and verified update package whose installation can be committed or rolled back.
    /// </summary>
    public sealed class PreparedUpdatePackage : IDisposable
    {
        #region Constructor

        /// <summary>
        /// Initializes a new instance of the <see cref="PreparedUpdatePackage"/> class.
        /// </summary>
        /// <param name="packagePath">The downloaded package path.</param>
        /// <param name="packageRoot">The extracted package root.</param>
        /// <param name="stagingDirectory">The staging directory owned by this instance.</param>
        /// <param name="options">The package options.</param>
        /// <exception cref="InvalidOperationException">
        /// Thrown when a preserved directory name is invalid or conflicts with a staged entry.
        /// </exception>
        internal PreparedUpdatePackage(
            string packagePath,
            string packageRoot,
            string stagingDirectory,
            UpdatePackageOptions options)
        {
            _packagePath             = packagePath;
            _packageRoot             = packageRoot;
            _options                 = options;
            _stagingDirectory        = stagingDirectory;
            _preservedDirectoryNames = options.PreservedDirectoryNames.ToArray();

            ValidatePreservedDirectories();

            var targetPath = Path.GetFullPath(options.TargetDirectory);

            _backupPath = targetPath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                        + ".backup-"
                        + DateTime.UtcNow.ToString("yyyyMMddHHmmssfff")
                        + "-"
                        + Guid.NewGuid().ToString("N");
        }

        #endregion

        #region Fields

        /// <summary>
        /// Stores the backup path state associated with this instance.
        /// </summary>
        private readonly string _backupPath;

        /// <summary>
        /// Stores the options state associated with this instance.
        /// </summary>
        private readonly UpdatePackageOptions _options;

        /// <summary>
        /// Stores the package path state associated with this instance.
        /// </summary>
        private readonly string _packagePath;

        /// <summary>
        /// Stores the package root state associated with this instance.
        /// </summary>
        private readonly string _packageRoot;

        /// <summary>
        /// Contains the reserved directory names used by this transaction.
        /// </summary>
        private readonly string[] _preservedDirectoryNames;

        /// <summary>
        /// Stores the staging directory state associated with this instance.
        /// </summary>
        private readonly string _stagingDirectory;

        /// <summary>
        /// Stores whether the prepared package has replaced the target directory.
        /// </summary>
        private bool _applied;

        /// <summary>
        /// Stores whether the transaction has been committed or rolled back.
        /// </summary>
        private bool _completed;

        /// <summary>
        /// Stores whether this instance has been disposed.
        /// </summary>
        private bool _disposed;

        #endregion

        #region Public

        /// <summary>
        /// Replaces the target directory while retaining its backup.
        /// </summary>
        /// <param name="progress">The progress used by the operation.</param>
        /// <param name="cancellationToken">A token that signals when the operation should be canceled.</param>
        public void Apply(
            IProgress<UpdateProgress> progress = null,
            CancellationToken cancellationToken = default)
        {
            ThrowIfDisposed();

            if (_completed || _applied)
            {
                throw new InvalidOperationException("The prepared update package has already been applied.");
            }

            var targetPath = Path.GetFullPath(_options.TargetDirectory);

            ValidatePreservedDirectories();

            progress?.Report(
                UpdateProgress.Indeterminate(UpdateProgressKind.Replacing, "Replacing application files..."));

            Directory.Move(targetPath, _backupPath);

            try
            {
                DirectoryUtilities.Copy(
                    _packageRoot,
                    targetPath,
                    cancellationToken,
                    true);

                // Move each retained data directory from the backup into the new installation.
                foreach (var directoryName in _preservedDirectoryNames)
                {
                    var backupDirectory = Path.Combine(_backupPath, directoryName);

                    if (Directory.Exists(backupDirectory))
                    {
                        Directory.Move(backupDirectory, Path.Combine(targetPath, directoryName));
                    }
                }

                _applied = true;
            }
            catch (Exception updateException)
            {
                try
                {
                    RestoreBackup();
                    _completed = true;
                }
                catch (Exception rollbackException)
                {
                    throw new AggregateException(
                        "The update failed and the previous installation could not be restored.",
                        updateException,
                        rollbackException);
                }

                throw;
            }
        }

        /// <summary>
        /// Finalizes the applied update and removes temporary data according to the package options.
        /// </summary>
        /// <param name="progress">The progress used by the operation.</param>
        public void Commit(IProgress<UpdateProgress> progress = null)
        {
            ThrowIfDisposed();

            if (!_applied || _completed)
            {
                throw new InvalidOperationException("The prepared update package is not awaiting commit.");
            }

            if (_options.RemoveBackupAfterApply)
            {
                TryDeleteDirectory(_backupPath);
            }

            if (_options.RemovePackageAfterApply)
            {
                TryDeleteFile(_packagePath);
            }

            _completed = true;

            progress?.Report(UpdateProgress.WithPercent(UpdateProgressKind.Completed, "Update applied.", 100.0));
        }

        /// <summary>
        /// Restores the installation that existed before <see cref="Apply"/> was called.
        /// </summary>
        /// <param name="progress">The progress used by the operation.</param>
        public void Rollback(IProgress<UpdateProgress> progress = null)
        {
            ThrowIfDisposed();

            if (_completed)
            {
                return;
            }

            progress?.Report(UpdateProgress.Indeterminate(UpdateProgressKind.Replacing, "Restoring previous installation..."));

            RestoreBackup();

            _completed = true;
        }

        /// <inheritdoc/>
        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            if (!_completed && Directory.Exists(_backupPath))
            {
                try
                {
                    RestoreBackup();
                }
                catch
                {
                    // Explicit rollback reports recovery failures. Disposal remains best effort.
                }
            }

            TryDeleteDirectory(_stagingDirectory);

            _disposed = true;
        }

        #endregion

        #region Private

        /// <summary>
        /// Restores the retained installation backup.
        /// </summary>
        private void RestoreBackup()
        {
            if (!Directory.Exists(_backupPath))
            {
                _applied = false;

                return;
            }

            var targetPath = Path.GetFullPath(_options.TargetDirectory);

            // Move each retained data directory back before discarding the failed installation.
            foreach (var directoryName in _preservedDirectoryNames)
            {
                var currentDirectory = Path.Combine(targetPath, directoryName);
                var backupDirectory  = Path.Combine(_backupPath, directoryName);

                if (Directory.Exists(currentDirectory) && !Directory.Exists(backupDirectory))
                {
                    Directory.Move(currentDirectory, backupDirectory);
                }
            }

            if (Directory.Exists(targetPath))
            {
                Directory.Delete(targetPath, true);
            }

            Directory.Move(_backupPath, targetPath);

            _applied = false;
        }

        /// <summary>
        /// Throws when this instance has already been disposed.
        /// </summary>
        private void ThrowIfDisposed()
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(nameof(PreparedUpdatePackage));
            }
        }

        /// <summary>
        /// Attempts to delete a directory recursively.
        /// </summary>
        /// <param name="directory">The directory to delete.</param>
        private static void TryDeleteDirectory(string directory)
        {
            try
            {
                if (Directory.Exists(directory))
                {
                    Directory.Delete(directory, true);
                }
            }
            catch
            {
                // A retained backup is safer than failing an otherwise successful update.
            }
        }

        /// <summary>
        /// Attempts to delete a file.
        /// </summary>
        /// <param name="file">The file to delete.</param>
        private static void TryDeleteFile(string file)
        {
            try
            {
                if (File.Exists(file))
                {
                    File.Delete(file);
                }
            }
            catch
            {
            }
        }

        /// <summary>
        /// Validates reserved directory names against the staged package.
        /// </summary>
        /// <exception cref="InvalidOperationException">
        /// Thrown when a reserved name is invalid or matches a staged file or directory.
        /// </exception>
        private void ValidatePreservedDirectories()
        {
            // Check each reserved name for validity and collisions in the staged package.
            foreach (var directoryName in _preservedDirectoryNames)
            {
                if (string.IsNullOrWhiteSpace(directoryName)
                 || directoryName is "." or ".."
                 || Path.GetFileName(directoryName) != directoryName)
                {
                    throw new InvalidOperationException("The update specifies an invalid preserved data directory.");
                }

                var reservedPath = Path.Combine(_packageRoot, directoryName);

                if (Directory.Exists(reservedPath) || File.Exists(reservedPath))
                {
                    throw new InvalidOperationException("The update package conflicts with a preserved data directory.");
                }
            }
        }

        #endregion
    }
}
