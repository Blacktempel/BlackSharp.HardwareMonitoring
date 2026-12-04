// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitoring.ApplicationUpdates.Progress;

namespace BlackSharp.HardwareMonitoring.ApplicationUpdates.Releases
{
    /// <summary>
    /// Provides the git hub release updater implementation used by the hardware monitoring system.
    /// </summary>
    public sealed class GitHubReleaseUpdater : IDisposable
    {
        #region Constructor

        /// <summary>
        /// Initializes a new instance of the <see cref="GitHubReleaseUpdater"/> class.
        /// </summary>
        /// <param name="owner">The owner used by the operation.</param>
        /// <param name="repository">The repository used by the operation.</param>
        /// <param name="releaseClient">The release client used by the operation.</param>
        /// <param name="productToken">The product token used by the operation.</param>
        public GitHubReleaseUpdater(
            string owner,
            string repository,
            GitHubReleaseClient releaseClient = null,
            string productToken = null)
        {
            _ownsReleaseClient = releaseClient == null;
            _releaseClient     = releaseClient ?? new GitHubReleaseClient(owner, repository);
            _productToken      = productToken;
        }

        #endregion

        #region Fields

        /// <summary>
        /// Stores the owns release client state associated with this instance.
        /// </summary>
        private readonly bool                _ownsReleaseClient;

        /// <summary>
        /// Stores the product token state associated with this instance.
        /// </summary>
        private readonly string              _productToken;

        /// <summary>
        /// Stores the release client state associated with this instance.
        /// </summary>
        private readonly GitHubReleaseClient _releaseClient;

        #endregion

        #region Public

        /// <summary>
        /// Processes check for update async for the git hub release updater component.
        /// </summary>
        /// <param name="currentVersion">The current version used by the operation.</param>
        /// <param name="cancellationToken">A token that signals when the operation should be canceled.</param>
        /// <returns>The value produced by check for update async.</returns>
        public async Task<UpdateCheckResult> CheckForUpdateAsync(
            Version currentVersion,
            CancellationToken cancellationToken = default)
        {
            currentVersion ??= new Version(0, 0, 0, 0);

            var release = await _releaseClient
                .GetLatestReleaseAsync(cancellationToken)
                .ConfigureAwait(false);

            var  asset           = release.SelectPackageAsset(_productToken);
            bool updateAvailable = release.Version > currentVersion && asset != null;

            return new UpdateCheckResult(updateAvailable, currentVersion, release.Version, release.ReleaseNotes, asset);
        }

        /// <inheritdoc/>
        public void Dispose()
        {
            if (_ownsReleaseClient)
            {
                _releaseClient.Dispose();
            }
        }

        /// <summary>
        /// Processes download latest package async for the git hub release updater component.
        /// </summary>
        /// <param name="currentVersion">The current version used by the operation.</param>
        /// <param name="downloadDirectory">The download directory used by the operation.</param>
        /// <param name="progress">The progress used by the operation.</param>
        /// <param name="cancellationToken">A token that signals when the operation should be canceled.</param>
        /// <param name="allowCurrentVersion">The allow current version used by the operation.</param>
        /// <returns>The value produced by download latest package async.</returns>
        /// <exception cref="InvalidOperationException">
        /// Thrown when the object is not in a state that permits this operation.
        /// </exception>
        /// <exception cref="InvalidDataException">Thrown when the operation cannot be completed.</exception>
        public async Task<DownloadedUpdatePackage> DownloadLatestPackageAsync(
            Version currentVersion,
            string downloadDirectory,
            IProgress<UpdateProgress> progress = null,
            CancellationToken cancellationToken = default,
            bool allowCurrentVersion = false)
        {
            // Normalize a missing current version before applying release-channel and downgrade filters.
            currentVersion ??= new Version(0, 0, 0, 0);

            var release = await _releaseClient
                .GetLatestReleaseAsync(cancellationToken)
                .ConfigureAwait(false);

            if (!allowCurrentVersion && release.Version <= currentVersion)
            {
                return null;
            }

            var asset = release.SelectPackageAsset(_productToken);

            if (asset == null)
            {
                throw new InvalidOperationException(
                    $"Release '{release.TagName}' does not contain a downloadable ZIP asset.");
            }

            Directory.CreateDirectory(downloadDirectory);

            var destinationPath = Path.Combine(downloadDirectory, asset.Name);

            var checksumAsset = release.SelectSha3ChecksumAsset(asset)
                ?? throw new InvalidDataException(
                    $"Release '{release.TagName}' does not contain a SHA3-512 checksum for '{asset.Name}'.");

            var checksumPath = Path.Combine(downloadDirectory, checksumAsset.Name);

            await _releaseClient
                .DownloadFileAsync(asset.DownloadUrl, destinationPath, progress, cancellationToken)
                .ConfigureAwait(false);

            await _releaseClient
                .DownloadFileAsync(checksumAsset.DownloadUrl, checksumPath, null, cancellationToken)
                .ConfigureAwait(false);

            return new DownloadedUpdatePackage(destinationPath, checksumPath, release, asset);
        }

        #endregion
    }
}
