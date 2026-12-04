// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitoring.ApplicationUpdates.Configuration;
using BlackSharp.HardwareMonitoring.ApplicationUpdates.Progress;
using System.Net.Http.Headers;
using System.Text.Json;

#if NETFRAMEWORK
using System.Net.Http;
#endif

namespace BlackSharp.HardwareMonitoring.ApplicationUpdates.Releases
{
    /// <summary>
    /// Provides the git hub release client implementation used by the hardware monitoring system.
    /// </summary>
    public sealed class GitHubReleaseClient : IDisposable
    {
        #region Constructor

        /// <summary>
        /// Initializes a new instance of the <see cref="GitHubReleaseClient"/> class.
        /// </summary>
        /// <param name="owner">The owner used by the operation.</param>
        /// <param name="repository">The repository used by the operation.</param>
        /// <param name="httpClient">The http client used by the operation.</param>
        /// <exception cref="ArgumentException">Thrown when <paramref name="owner"/> is invalid.</exception>
        public GitHubReleaseClient(string owner, string repository, HttpClient httpClient = null)
        {
            Owner = string.IsNullOrWhiteSpace(owner)
                ? throw new ArgumentException("GitHub owner is required.", nameof(owner))
                : owner;

            Repository = string.IsNullOrWhiteSpace(repository)
                ? throw new ArgumentException("GitHub repository is required.", nameof(repository))
                : repository;

            _disposeHttpClient = httpClient == null;
            _httpClient        = httpClient ?? CreateHttpClient();
        }

        #endregion

        #region Fields

        /// <summary>
        /// Stores the dispose http client state associated with this instance.
        /// </summary>
        private readonly bool       _disposeHttpClient;

        /// <summary>
        /// Stores the http client state associated with this instance.
        /// </summary>
        private readonly HttpClient _httpClient;

        #endregion

        #region Properties

        /// <summary>
        /// Gets the latest release API url.
        /// </summary>
        public string LatestReleaseApiUrl => $"https://api.github.com/repos/{Owner}/{Repository}/releases/latest";

        /// <summary>
        /// Gets the owner.
        /// </summary>
        public string Owner { get; }

        /// <summary>
        /// Gets the repository.
        /// </summary>
        public string Repository { get; }

        #endregion

        #region Public

        /// <inheritdoc/>
        public void Dispose()
        {
            if (_disposeHttpClient)
            {
                _httpClient.Dispose();
            }
        }

        /// <summary>
        /// Processes download file async for the git hub release client component.
        /// </summary>
        /// <param name="url">The url used by the operation.</param>
        /// <param name="destinationPath">The destination path used by the operation.</param>
        /// <param name="progress">The progress used by the operation.</param>
        /// <param name="cancellationToken">A token that signals when the operation should be canceled.</param>
        /// <returns>The value produced by download file async.</returns>
        public async Task DownloadFileAsync(
            string url,
            string destinationPath,
            IProgress<UpdateProgress> progress = null,
            CancellationToken cancellationToken = default)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(destinationPath));

            // Stream directly to disk so large release assets are never buffered completely in managed memory.
            using HttpResponseMessage response = await _httpClient
                .GetAsync(url, HttpCompletionOption.ResponseHeadersRead, cancellationToken)
                .ConfigureAwait(false);

            response.EnsureSuccessStatusCode();

            var contentLength = response.Content.Headers.ContentLength;
            using Stream input = await response.Content
                .ReadAsStreamAsync()
                .ConfigureAwait(false);

            using var output = new FileStream(
                destinationPath,
                FileMode.Create,
                FileAccess.Write,
                FileShare.None,
                81920,
                true);

            var  buffer    = new byte[80 * 1024];
            long totalRead = 0;

            // Stream the complete release asset into the destination while updating download progress.
            while (true)
            {
                var read = await input
                    .ReadAsync(buffer, 0, buffer.Length, cancellationToken)
                    .ConfigureAwait(false);

                if (read == 0)
                {
                    break;
                }

                await output.WriteAsync(buffer, 0, read, cancellationToken)
                    .ConfigureAwait(false);
                totalRead += read;

                if (contentLength.GetValueOrDefault() > 0)
                {
                    progress?.Report(
                        UpdateProgress.WithPercent(
                            UpdateProgressKind.Downloading,
                            "Downloading update package...",
                            (double)totalRead / contentLength.Value * 100.0));
                }
            }

            await output.FlushAsync(cancellationToken).ConfigureAwait(false);

            progress?.Report(UpdateProgress.WithPercent(UpdateProgressKind.Downloading, "Downloaded update package.", 100.0));
        }

        /// <summary>
        /// Retrieves latest release async.
        /// </summary>
        /// <param name="cancellationToken">A token that signals when the operation should be canceled.</param>
        /// <returns>The requested latest release async.</returns>
        /// <exception cref="InvalidDataException">Thrown when the operation cannot be completed.</exception>
        public async Task<GitHubReleaseInfo> GetLatestReleaseAsync(CancellationToken cancellationToken = default)
        {
            using HttpResponseMessage response = await _httpClient
                .GetAsync(LatestReleaseApiUrl, HttpCompletionOption.ResponseHeadersRead, cancellationToken)
                .ConfigureAwait(false);

            response.EnsureSuccessStatusCode();

            using Stream stream = await response.Content
                .ReadAsStreamAsync()
                .ConfigureAwait(false);

            using JsonDocument document = await JsonDocument
                .ParseAsync(stream, cancellationToken: cancellationToken)
                .ConfigureAwait(false);

            var root    = document.RootElement;
            var tagName = root.GetProperty("tag_name").GetString();

            if (!GitHubReleaseInfo.TryParseVersionTag(tagName, out var version))
            {
                throw new InvalidDataException(
                    $"GitHub release tag '{tagName}' does not contain a valid version.");
            }

            return new GitHubReleaseInfo
            {
                Assets = ReadAssets(root),
                ReleaseNotes = root.TryGetProperty("body", out var body)
                    ? body.GetString() ?? string.Empty
                    : string.Empty,
                TagName = tagName,
                Version = version,
            };
        }

        #endregion

        #region Private

        /// <summary>
        /// Creates http client.
        /// </summary>
        /// <returns>A new http client instance.</returns>
        private static HttpClient CreateHttpClient()
        {
            var client = new HttpClient
            {
                Timeout = TimeSpan.FromSeconds(30),
            };

            var userAgent = new ProductInfoHeaderValue(ApplicationUpdateDefaults.ComponentName, "2.0");

            client.DefaultRequestHeaders.UserAgent.Add(userAgent);
            client.DefaultRequestHeaders.Accept   .Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));

            return client;
        }

        /// <summary>
        /// Reads assets from the underlying device or platform.
        /// </summary>
        /// <param name="root">The root used by the operation.</param>
        /// <returns>The assets entries read from the underlying device or platform.</returns>
        private static IReadOnlyList<GitHubReleaseAsset> ReadAssets(JsonElement root)
        {
            // Filter and normalize release assets while retaining checksums and signatures needed by the package verifier.
            if (!root.TryGetProperty("assets", out var assets)
             || assets.ValueKind != JsonValueKind.Array)
            {
                return Array.Empty<GitHubReleaseAsset>();
            }

            var result = new List<GitHubReleaseAsset>();

            // Convert every valid release asset object into the update client's immutable model.
            foreach (var asset in assets.EnumerateArray())
            {
                var name = asset.TryGetProperty("name", out var nameElement)
                    ? nameElement.GetString()
                    : string.Empty;

                var url = asset.TryGetProperty("browser_download_url", out var urlElement)
                    ? urlElement.GetString()
                    : string.Empty;

                long? size = asset.TryGetProperty("size", out var sizeElement)
                          && sizeElement.ValueKind == JsonValueKind.Number
                          && sizeElement.TryGetInt64(out var sizeValue)
                    ? sizeValue
                    : null;

                if (!string.IsNullOrWhiteSpace(name)
                 && !string.IsNullOrWhiteSpace(url))
                {
                    result.Add(new GitHubReleaseAsset(name, url, size));
                }
            }

            return result;
        }

        #endregion
    }
}
