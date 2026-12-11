// SPDX-License-Identifier: MPL-2.0

using BlackSharp.Core.IO;
using BlackSharp.HardwareMonitoring.ApplicationUpdates.Configuration;
using BlackSharp.HardwareMonitoring.ApplicationUpdates.Progress;
using BlackSharp.HardwareMonitoring.ApplicationUpdates.Security;
using SharpCompress.Archives;
using SharpCompress.Common;
using SharpCompress.IO;
using SharpCompress.Readers;

#if NET6_0_OR_GREATER
using SharpCompress.Common.SevenZip;
#endif

namespace BlackSharp.HardwareMonitoring.ApplicationUpdates.Packages
{
    /// <summary>
    /// Provides the update package applier implementation used by the hardware monitoring system.
    /// </summary>
    public sealed class UpdatePackageApplier
    {
        #region Fields

        /// <summary>
        /// Defines the buffer size used by the update package applier component.
        /// </summary>
        private const int BufferSize = 80 * 1024;

#if NET6_0_OR_GREATER
        /// <summary>
        /// Identifies a 7z attribute word that contains Unix file mode bits.
        /// </summary>
        private const int SevenZipUnixAttributesFlag = 0x8000;

        /// <summary>
        /// Locates the Unix file mode in the upper half of a 7z attribute word.
        /// </summary>
        private const int SevenZipUnixModeShift = 16;

        /// <summary>
        /// Selects the execute permissions permitted on newly extracted files.
        /// </summary>
        private const UnixFileMode UnixExecutePermissions = UnixFileMode.UserExecute
                                                          | UnixFileMode.GroupExecute
                                                          | UnixFileMode.OtherExecute;
#endif

        /// <summary>
        /// Stores the signature verifier state associated with this instance.
        /// </summary>
        private readonly BinarySignatureVerifier _signatureVerifier = new();

        #endregion

        #region Public

        /// <summary>
        /// Applies package async.
        /// </summary>
        /// <param name="packagePath">The package path used by the operation.</param>
        /// <param name="options">The options that control the operation.</param>
        /// <param name="progress">The progress used by the operation.</param>
        /// <param name="cancellationToken">A token that signals when the operation should be canceled.</param>
        /// <returns>The value produced by apply package async.</returns>
        /// <exception cref="ArgumentException">Thrown when <paramref name="packagePath"/> is invalid.</exception>
        /// <exception cref="FileNotFoundException">Thrown when the operation cannot be completed.</exception>
        public async Task ApplyPackageAsync(
            string packagePath,
            UpdatePackageOptions options,
            IProgress<UpdateProgress> progress = null,
            CancellationToken cancellationToken = default)
        {
            using var preparedPackage = await PreparePackageAsync(
                    packagePath,
                    options,
                    progress,
                    cancellationToken)
                .ConfigureAwait(false);

            preparedPackage.Apply(progress, cancellationToken);
            preparedPackage.Commit(progress);
        }

        /// <summary>
        /// Extracts and verifies an update package in a staging directory.
        /// </summary>
        /// <param name="packagePath">The package path used by the operation.</param>
        /// <param name="options">The options that control the operation.</param>
        /// <param name="progress">The progress used by the operation.</param>
        /// <param name="cancellationToken">A token that signals when the operation should be canceled.</param>
        /// <returns>A prepared update package that can be applied transactionally.</returns>
        /// <exception cref="ArgumentException">Thrown when <paramref name="packagePath"/> is invalid.</exception>
        /// <exception cref="FileNotFoundException">Thrown when the package does not exist.</exception>
        /// <exception cref="InvalidOperationException">
        /// The target is not an installation directory, a preserved name is invalid, or the package conflicts with a preserved name.
        /// </exception>
        public async Task<PreparedUpdatePackage> PreparePackageAsync(
            string packagePath,
            UpdatePackageOptions options,
            IProgress<UpdateProgress> progress = null,
            CancellationToken cancellationToken = default)
        {
            // Stage and verify the package completely before replacing installed files, keeping partial downloads away from the live application directory.
            if (string.IsNullOrWhiteSpace(packagePath))
            {
                throw new ArgumentException("Update package path is required.", nameof(packagePath));
            }

            if (!File.Exists(packagePath))
            {
                throw new FileNotFoundException("Update package was not found.", packagePath);
            }

            var requiredApplicationFiles = ValidateTargetDirectory(options);

            // Reserve private staging before extracting executable package content.
            var stagingDirectory = SecureTemporaryDirectory.Create(ApplicationUpdateDefaults.ComponentName + "-");
            var extractDirectory = Path.Combine(stagingDirectory, "extract");

            try
            {
                // Create a staging directory for the update package extraction.
                Directory.CreateDirectory(extractDirectory);

                // Extract the package into a staging directory.
                await ExtractPackageAsync(packagePath, extractDirectory, progress, cancellationToken)
                    .ConfigureAwait(false);

                var packageRoot = ResolvePackageRoot(extractDirectory);

                ValidatePackageRoot(packageRoot, requiredApplicationFiles);

                // Verify the package signature before replacing any installed files.
                _signatureVerifier.VerifyDirectory(packageRoot, options.SignatureVerification, progress, cancellationToken);

                return new PreparedUpdatePackage(
                    packagePath,
                    packageRoot,
                    stagingDirectory,
                    options);
            }
            catch
            {
                TryDeleteDirectory(stagingDirectory);

                throw;
            }
        }

        #endregion

        #region Private

        /// <summary>
        /// Extracts named archive entries into the staging directory and reports progress.
        /// </summary>
        /// <param name="packagePath">The package path used by the operation.</param>
        /// <param name="extractDirectory">The extract directory used by the operation.</param>
        /// <param name="progress">The progress used by the operation.</param>
        /// <param name="cancellationToken">A token that signals when the operation should be canceled.</param>
        /// <returns>A task that completes when extraction finishes.</returns>
        private static async Task ExtractPackageAsync(
            string packagePath,
            string extractDirectory,
            IProgress<UpdateProgress> progress,
            CancellationToken cancellationToken)
        {
            // Extract into the staging directory while checking every archive path and honoring cancellation between entries.
            using FileStream          packageFile   = File.OpenRead(packagePath);
            using SharpCompressStream packageStream = SharpCompressStream.Create(packageFile);
            using IArchive            archive       = ArchiveFactory.OpenArchive(packageStream);

            var entries = archive.Entries
                .Where(entry => !string.IsNullOrWhiteSpace(entry.Key))
                .ToList();

            if (archive.Type == ArchiveType.SevenZip && archive.IsSolid)
            {
                using var reader = archive.ExtractAllEntries();

                int extractedCount = 0;

                // Advance through each solid block once and extract named entries in reader order.
                while (true)
                {
                    cancellationToken.ThrowIfCancellationRequested();

                    if (!reader.MoveToNextEntry())
                    {
                        break;
                    }

                    var entry = reader.Entry;
                    if (string.IsNullOrWhiteSpace(entry.Key))
                    {
                        continue;
                    }

                    await ExtractEntryAsync(extractDirectory, entry, cancellationToken, reader)
                        .ConfigureAwait(false);

                    ReportExtractionProgress(progress, ++extractedCount, entries.Count);
                }

                return;
            }

            // Extract each validated package entry in order while reporting aggregate progress.
            for (int index = 0; index < entries.Count; ++index)
            {
                cancellationToken.ThrowIfCancellationRequested();

                var entry = entries[index];

                await ExtractEntryAsync(extractDirectory, entry, cancellationToken)
                    .ConfigureAwait(false);

                ReportExtractionProgress(progress, index + 1, entries.Count);
            }
        }

        /// <summary>
        /// Creates a directory or copies a file into a validated staging path.
        /// </summary>
        /// <param name="extractDirectory">The staging directory that contains the extracted entries.</param>
        /// <param name="entry">The archive entry to extract.</param>
        /// <param name="cancellationToken">A token that cancels the file copy.</param>
        /// <param name="solidReader">The current solid archive reader, or <see langword="null"/> for an archive entry.</param>
        /// <returns>A task that completes when the entry has been extracted.</returns>
        private static async Task ExtractEntryAsync(
            string extractDirectory,
            IEntry entry,
            CancellationToken cancellationToken,
            IReader solidReader = null)
        {
            var destinationPath = GetSafeDestinationPath(extractDirectory, entry.Key);

            if (entry.IsDirectory)
            {
                Directory.CreateDirectory(destinationPath);

                return;
            }

            Directory.CreateDirectory(Path.GetDirectoryName(destinationPath));

            using Stream input = solidReader == null
                ? ((IArchiveEntry)entry).OpenEntryStream()
                : solidReader.OpenEntryStream();

            using (FileStream output = new FileStream(
                       destinationPath,
                       FileMode.CreateNew,
                       FileAccess.Write,
                       FileShare.None,
                       BufferSize,
                       true))
            {
                await input.CopyToAsync(output, BufferSize, cancellationToken)
                    .ConfigureAwait(false);
            }

#if NET6_0_OR_GREATER
            // ExtendedAttrib retains the Unix mode bits that SharpCompress removes from Attrib.
            if (!OperatingSystem.IsWindows() &&
                entry is SevenZipEntry { ExtendedAttrib: int attributes } &&
                (attributes & SevenZipUnixAttributesFlag) != 0)
            {
                // Keep the staging file's default access permissions and add only archived execute permissions.
                var executePermissions = (UnixFileMode)(attributes >> SevenZipUnixModeShift) & UnixExecutePermissions;

                if (executePermissions != 0)
                {
                    File.SetUnixFileMode(destinationPath, File.GetUnixFileMode(destinationPath) | executePermissions);
                }
            }
#endif
        }

        /// <summary>
        /// Reports the number and percentage of named entries extracted.
        /// </summary>
        /// <param name="progress">The optional extraction progress receiver.</param>
        /// <param name="extractedCount">The number of named entries extracted.</param>
        /// <param name="entryCount">The total number of named entries.</param>
        private static void ReportExtractionProgress(IProgress<UpdateProgress> progress, int extractedCount, int entryCount)
        {
            progress?.Report(
                UpdateProgress.WithPercent(
                    UpdateProgressKind.Extracting,
                    $"Extracting update package... ({extractedCount}/{entryCount})",
                    entryCount == 0 ? 100.0 : (double)extractedCount / entryCount * 100.0));
        }

        /// <summary>
        /// Retrieves safe destination path.
        /// </summary>
        /// <param name="rootDirectory">The root directory used by the operation.</param>
        /// <param name="relativePath">The relative path used by the operation.</param>
        /// <returns>The requested safe destination path.</returns>
        /// <exception cref="InvalidDataException">Thrown when the operation cannot be completed.</exception>
        private static string GetSafeDestinationPath(string rootDirectory, string relativePath)
        {
            var destinationPath = Path.GetFullPath(Path.Combine(rootDirectory, relativePath));
            var rootPath = Path.GetFullPath(rootDirectory);

            if (!PathUtilities.IsUnderDirectory(destinationPath, rootPath, true))
            {
                throw new InvalidDataException(
                    $"Update package entry '{relativePath}' escapes the extraction directory.");
            }

            return destinationPath;
        }

        /// <summary>
        /// Resolves package root.
        /// </summary>
        /// <param name="extractDirectory">The extract directory used by the operation.</param>
        /// <returns>The resolved package root value.</returns>
        private static string ResolvePackageRoot(string extractDirectory)
        {
            var files       = Directory.GetFiles(extractDirectory);
            var directories = Directory.GetDirectories(extractDirectory);

            if (files.Length == 0 && directories.Length == 1)
            {
                return directories[0];
            }

            return extractDirectory;
        }

        /// <summary>
        /// Attempts to delete directory.
        /// </summary>
        /// <param name="directory">The directory used by the operation.</param>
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
                // Best effort cleanup. A leftover backup is safer than a failed update.
            }
        }

        /// <summary>
        /// Attempts to delete file.
        /// </summary>
        /// <param name="file">The file used by the operation.</param>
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
        /// Validates target directory.
        /// </summary>
        /// <param name="options">The options that control the operation.</param>
        /// <exception cref="ArgumentException">Thrown when <c>targetDirectory</c> is invalid.</exception>
        /// <exception cref="DirectoryNotFoundException">Thrown when the operation cannot be completed.</exception>
        /// <exception cref="InvalidOperationException">
        /// Thrown when the object is not in a state that permits this operation.
        /// </exception>
        private static string[] ValidateTargetDirectory(UpdatePackageOptions options)
        {
            // Resolve and constrain every target path before extraction to prevent package entries from escaping the installation directory.
            var targetDirectory = options?.TargetDirectory;

            if (string.IsNullOrWhiteSpace(targetDirectory))
            {
                throw new ArgumentException("Target directory is required.", nameof(targetDirectory));
            }

            var targetPath = Path.GetFullPath(targetDirectory);

            if (!Directory.Exists(targetPath))
            {
                throw new DirectoryNotFoundException(targetPath);
            }

            var rootPath = Path.GetPathRoot(targetPath);

            if (string.Equals(
                targetPath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar),
                rootPath?.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar),
                StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException("The file system root cannot be updated.");
            }

            var requiredApplicationFiles = options.RequiredApplicationFiles?
                .Where(file => !string.IsNullOrWhiteSpace(file))
                .Select(Path.GetFileName)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToArray() ?? Array.Empty<string>();

            if (requiredApplicationFiles.Length == 0)
            {
                throw new InvalidOperationException(
                    "At least one application marker file is required for a safe update.");
            }

            bool containsApplication = requiredApplicationFiles.Any(file =>
                File.Exists(Path.Combine(targetPath, file)));

            if (!containsApplication)
            {
                throw new InvalidOperationException(
                    $"'{targetPath}' does not contain a recognized application marker file.");
            }

            return requiredApplicationFiles;
        }

        /// <summary>
        /// Validates that the staged package contains an application entry point.
        /// </summary>
        /// <param name="packageRoot">The package root used by the operation.</param>
        /// <param name="requiredApplicationFiles">The application marker files accepted by the product.</param>
        /// <exception cref="InvalidDataException">Thrown when the package does not contain an application marker.</exception>
        private static void ValidatePackageRoot(
            string packageRoot,
            IReadOnlyCollection<string> requiredApplicationFiles)
        {
            if (requiredApplicationFiles.Any(file => File.Exists(Path.Combine(packageRoot, file))))
            {
                return;
            }

            throw new InvalidDataException("The update package does not contain a recognized application marker file.");
        }

        #endregion
    }
}
