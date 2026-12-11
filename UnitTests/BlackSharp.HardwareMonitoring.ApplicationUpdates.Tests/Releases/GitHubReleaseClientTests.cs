// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitoring.ApplicationUpdates.Progress;
using BlackSharp.HardwareMonitoring.ApplicationUpdates.Releases;
using System.Net;
using System.Net.Http;

namespace BlackSharp.HardwareMonitoring.ApplicationUpdates.Tests.Releases
{
    /// <summary>
    /// Verifies the behavior of git hub release client.
    /// </summary>
    [TestClass]
    public sealed class GitHubReleaseClientTests
    {
        #region Public

        /// <summary>
        /// Verifies that get latest release async parses release json and assets.
        /// </summary>
        /// <returns>The requested latest release async parses release json and assets.</returns>
        [TestMethod]
        public async Task GetLatestReleaseAsync_ParsesReleaseJsonAndAssets()
        {
            // Arrange
            const string json = """
            {
              "tag_name": "BlackSharp.HardwareMonitor-v2.4.6",
              "body": "Release notes",
              "assets": [
                {
                  "name": "BlackSharp.HardwareMonitor-win-x64.7z",
                  "browser_download_url": "https://example.invalid/app.7z",
                  "size": 12345
                },
                {
                  "name": "missing-url.zip",
                  "size": 10
                }
              ]
            }
            """;

            var handler = new TestHttpMessageHandler(
                request => new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(json),
                });

            using var client = new GitHubReleaseClient("owner", "repo", new HttpClient(handler));

            // Act
            var release = await client.GetLatestReleaseAsync();

            // Assert
            Assert.AreEqual(
                "https://api.github.com/repos/owner/repo/releases/latest",
                handler.Requests.Single().ToString());
            Assert.AreEqual("BlackSharp.HardwareMonitor-v2.4.6"    , release.TagName              );
            Assert.AreEqual(new Version(2, 4, 6)                   , release.Version              );
            Assert.AreEqual("Release notes"                        , release.ReleaseNotes         );
            Assert.AreEqual(1                                      , release.Assets.Count         );
            Assert.AreEqual("BlackSharp.HardwareMonitor-win-x64.7z", release.Assets[0].Name       );
            Assert.AreEqual("https://example.invalid/app.7z"       , release.Assets[0].DownloadUrl);
            Assert.AreEqual(12345                                  , release.Assets[0].Size       );
        }

        /// <summary>
        /// Verifies that release lookup rejects tags with an absent version.
        /// </summary>
        /// <returns>The result of the invalid release-tag lookup.</returns>
        [TestMethod]
        public async Task GetLatestReleaseAsync_RejectsTagsWithoutVersion()
        {
            // Arrange
            var handler = new TestHttpMessageHandler(
                _ => new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent("""{ "tag_name": "release-candidate", "assets": [] }"""),
                });

            using var client = new GitHubReleaseClient("owner", "repo", new HttpClient(handler));

            // Act and assert
            await Assert.ThrowsAsync<InvalidDataException>(
                () => client.GetLatestReleaseAsync());
        }

        /// <summary>
        /// Verifies that download file async writes file and reports progress.
        /// </summary>
        /// <returns>A task that completes when the test finishes.</returns>
        [TestMethod]
        public async Task DownloadFileAsync_WritesFileAndReportsProgress()
        {
            // Arrange
            byte[] content = { 1, 2, 3, 4, 5 };

            // Act and assert
            var handler = new TestHttpMessageHandler(
                request =>
                {
                    Assert.AreEqual("https://example.invalid/package.zip", request.RequestUri.ToString());

                    return new HttpResponseMessage(HttpStatusCode.OK)
                    {
                        Content = new ByteArrayContent(content),
                    };
                });

            using var client = new GitHubReleaseClient("owner", "repo", new HttpClient(handler));

            var progress = new ProgressRecorder();

            var directory = Path.Combine(
                Path.GetTempPath(),
                "BlackSharp.HardwareMonitoring.ApplicationUpdates.Tests",
                Guid.NewGuid().ToString("N"));
            var destination = Path.Combine(directory, "downloads", "package.zip");

            try
            {
                await client.DownloadFileAsync("https://example.invalid/package.zip", destination, progress);

                CollectionAssert.AreEqual(content, File.ReadAllBytes(destination));

                Assert.IsTrue(progress.Values.Count > 0);

                var last = progress.Values[progress.Values.Count - 1];

                Assert.AreEqual(UpdateProgressKind.Downloading, last.Kind);
                Assert.AreEqual(100.0, last.Percent.GetValueOrDefault(), 0.0001);
            }
            finally
            {
                if (Directory.Exists(directory))
                {
                    Directory.Delete(directory, true);
                }
            }
        }

        /// <summary>
        /// Verifies that malformed asset entries are skipped and optional release fields use defaults.
        /// </summary>
        [TestMethod]
        public async Task GetLatestReleaseAsync_SkipsIncompleteAssetsAndUsesOptionalDefaults()
        {
            // Arrange
            const string json = """
            {
              "tag_name": "v1.0.0",
              "assets": [
                {},
                { "name": "missing-url.zip" },
                { "browser_download_url": "https://example.invalid/missing-name.zip", "size": "unknown" },
                {
                  "name": "valid.zip",
                  "browser_download_url": "https://example.invalid/valid.zip",
                  "size": "unknown"
                }
              ]
            }
            """;
            var handler = new TestHttpMessageHandler(
                _ => new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(json),
                });

            using var client = new GitHubReleaseClient("owner", "repository", new HttpClient(handler));

            // Act
            var release = await client.GetLatestReleaseAsync();

            // Assert
            Assert.AreEqual(string.Empty, release.ReleaseNotes);

            Assert.HasCount(1, release.Assets);

            Assert.IsNull(release.Assets[0].Size);

            var releaseWithoutAssetsHandler = new TestHttpMessageHandler(
                _ => new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent("""{ "tag_name": "v1.0.1" }"""),
                });

            using var releaseWithoutAssetsClient = new GitHubReleaseClient(
                "owner",
                "repository",
                new HttpClient(releaseWithoutAssetsHandler));

            Assert.IsEmpty((await releaseWithoutAssetsClient.GetLatestReleaseAsync()).Assets);

            using var ownedClient = new GitHubReleaseClient("owner", "repository");

            Assert.AreEqual("owner"     , ownedClient.Owner     );
            Assert.AreEqual("repository", ownedClient.Repository);

            using var ownedUpdater = new GitHubReleaseUpdater("owner", "repository");
        }

        /// <summary>
        /// Verifies update availability checks and package downloads through the updater facade.
        /// </summary>
        [TestMethod]
        public async Task ReleaseUpdaterChecksAndDownloadsMatchingPackages()
        {
            // Arrange
            const string releaseJson = """
            {
              "tag_name": "v2.0.0",
              "body": "Release notes",
              "assets": [
                {
                  "name": "Product.zip",
                  "browser_download_url": "https://example.invalid/package",
                  "size": 3
                },
                {
                  "name": "Product.zip.sha3-512",
                  "browser_download_url": "https://example.invalid/checksum",
                  "size": 4
                }
              ]
            }
            """;

            var handler = new TestHttpMessageHandler(
                request => new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = request.RequestUri.AbsolutePath switch
                    {
                        "/package"  => new ByteArrayContent(new byte[] { 1, 2, 3 }),
                        "/checksum" => new ByteArrayContent(new byte[] { 4, 5, 6, 7 }),
                        _           => new StringContent(releaseJson),
                    },
                });

            using var releaseClient = new GitHubReleaseClient("owner", "repository", new HttpClient(handler));

            using var updater = new GitHubReleaseUpdater("owner", "repository", releaseClient, "Product");

            var directory = Path.Combine(
                Path.GetTempPath(),
                "BlackSharp.HardwareMonitoring.ApplicationUpdates.Tests",
                Guid.NewGuid().ToString("N"));

            try
            {
                // Act
                var update         = await updater.CheckForUpdateAsync(new Version(1, 0));
                var noUpdate       = await updater.CheckForUpdateAsync(new Version(2, 0, 0, 0));
                var missingVersion = await updater.CheckForUpdateAsync(null);

                var download = await updater.DownloadLatestPackageAsync(
                    new Version(1, 0),
                    directory,
                    new ProgressRecorder());

                var skipped = await updater.DownloadLatestPackageAsync(new Version(2, 0, 0, 0), directory);

                var allowed = await updater.DownloadLatestPackageAsync(
                    new Version(2, 0, 0, 0),
                    directory,
                    allowCurrentVersion: true);

                var older = await updater.DownloadLatestPackageAsync(
                    new Version(2, 0, 0, 1),
                    directory,
                    allowCurrentVersion: true);

                // Assert
                Assert.IsTrue(update.IsUpdateAvailable);

                Assert.IsFalse(noUpdate.IsUpdateAvailable);

                Assert.IsTrue(missingVersion.IsUpdateAvailable);

                Assert.IsNotNull(download);

                Assert.IsNull(skipped);

                Assert.IsNotNull(allowed);

                Assert.IsNull(older);

                CollectionAssert.AreEqual(new byte[] { 1, 2, 3 }   , File.ReadAllBytes(download.FilePath)        );
                CollectionAssert.AreEqual(new byte[] { 4, 5, 6, 7 }, File.ReadAllBytes(download.ChecksumFilePath));
            }
            finally
            {
                if (Directory.Exists(directory))
                {
                    Directory.Delete(directory, true);
                }
            }
        }

        /// <summary>
        /// Verifies updater errors for incomplete releases missing a package or checksum.
        /// </summary>
        [TestMethod]
        public async Task ReleaseUpdaterRejectsIncompleteReleaseAssets()
        {
            // Arrange
            var json = """
            {
              "tag_name": "v2.0.0",
              "assets": []
            }
            """;
            var handler = new TestHttpMessageHandler(
                _ => new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(json),
                });

            using var releaseClient = new GitHubReleaseClient("owner", "repository", new HttpClient(handler));

            using var updater = new GitHubReleaseUpdater("owner", "repository", releaseClient);

            // Act and assert
            await Assert.ThrowsExactlyAsync<InvalidOperationException>(
                () => updater.DownloadLatestPackageAsync(null, Path.GetTempPath()));

            json = """
            {
              "tag_name": "v2.0.0",
              "assets": [
                {
                  "name": "package.zip",
                  "browser_download_url": "https://example.invalid/package"
                }
              ]
            }
            """;

            await Assert.ThrowsExactlyAsync<InvalidDataException>(
                () => updater.DownloadLatestPackageAsync(new Version(1, 0), Path.GetTempPath()));
        }

        /// <summary>
        /// Verifies that constructor rejects blank repository coordinates.
        /// </summary>
        [TestMethod]
        public void Constructor_RejectsBlankRepositoryCoordinates()
        {
            // Act and assert
            Assert.Throws<ArgumentException>(
                () => new GitHubReleaseClient("", "repo", new HttpClient(new TestHttpMessageHandler())));
            Assert.Throws<ArgumentException>(
                () => new GitHubReleaseClient("owner", " ", new HttpClient(new TestHttpMessageHandler())));
        }

        #endregion

        #region Nested Types

        /// <summary>
        /// Provides the progress recorder implementation used by the hardware monitoring system.
        /// </summary>
        sealed class ProgressRecorder : IProgress<UpdateProgress>
        {
            #region Properties

            /// <summary>
            /// Gets the values associated with this instance.
            /// </summary>
            public List<UpdateProgress> Values { get; } = new List<UpdateProgress>();

            #endregion

            #region Public

            /// <summary>
            /// Verifies that report.
            /// </summary>
            /// <param name="value">The value to use for report.</param>
            public void Report(UpdateProgress value)
            {
                Values.Add(value);
            }

            #endregion
        }

        /// <summary>
        /// Provides the test http message handler implementation used by the hardware monitoring system.
        /// </summary>
        sealed class TestHttpMessageHandler : HttpMessageHandler
        {
            #region Constructor

            /// <summary>
            /// Initializes a new instance of the <see cref="TestHttpMessageHandler"/> class.
            /// </summary>
            public TestHttpMessageHandler()
                : this(_ => new HttpResponseMessage(HttpStatusCode.OK))
            {
            }

            /// <summary>
            /// Initializes a new instance of the <see cref="TestHttpMessageHandler"/> class.
            /// </summary>
            /// <param name="respond">The respond used by the operation.</param>
            public TestHttpMessageHandler(Func<HttpRequestMessage, HttpResponseMessage> respond)
            {
                _respond = respond;
            }

            #endregion

            #region Fields

            /// <summary>
            /// Stores the respond state associated with this instance.
            /// </summary>
            private readonly Func<HttpRequestMessage, HttpResponseMessage> _respond;

            #endregion

            #region Properties

            /// <summary>
            /// Gets the requests associated with this instance.
            /// </summary>
            public List<Uri> Requests { get; } = new List<Uri>();

            #endregion

            #region Protected

            /// <inheritdoc/>
            protected override Task<HttpResponseMessage> SendAsync(
                HttpRequestMessage request,
                CancellationToken cancellationToken)
            {
                Requests.Add(request.RequestUri);

                return Task.FromResult(_respond(request));
            }

            #endregion
        }

        #endregion
    }
}
