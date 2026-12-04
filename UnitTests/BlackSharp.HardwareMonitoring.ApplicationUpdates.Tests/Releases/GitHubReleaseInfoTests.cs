// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitoring.ApplicationUpdates.Packages;
using BlackSharp.HardwareMonitoring.ApplicationUpdates.Releases;

namespace BlackSharp.HardwareMonitoring.ApplicationUpdates.Tests.Releases
{
    /// <summary>
    /// Verifies the behavior of git hub release info.
    /// </summary>
    [TestClass]
    public sealed class GitHubReleaseInfoTests
    {
        #region Public

        /// <summary>
        /// Verifies that try parse version tag parses release tags.
        /// </summary>
        /// <param name="tagName">The tag name used by the operation.</param>
        /// <param name="major">The major used by the operation.</param>
        /// <param name="minor">The minor used by the operation.</param>
        /// <param name="build">The build used by the operation.</param>
        [TestMethod]
        [DataRow("v1.2.3", 1, 2, 3)]
        [DataRow("1.2.3-beta.1", 1, 2, 3)]
        [DataRow("BlackSharp.HardwareMonitor-v2.4.6", 2, 4, 6)]
        public void TryParseVersionTag_ParsesReleaseTags(string tagName, int major, int minor, int build)
        {
            // Act
            var parsed = GitHubReleaseInfo.TryParseVersionTag(tagName, out var version);

            // Assert
            Assert.IsTrue(parsed);

            Assert.AreEqual(new Version(major, minor, build), version);
        }

        /// <summary>
        /// Verifies invalid version tags and shared checksum manifests.
        /// </summary>
        [TestMethod]
        public void InvalidVersionTagsAndSharedChecksumManifestsAreHandled()
        {
            // Arrange
            var package  = new GitHubReleaseAsset("package.zip", "https://example.invalid/package.zip", 1);
            var checksum = new GitHubReleaseAsset("SHA3-512SUMS", "https://example.invalid/checksums", 2);
            var release = new GitHubReleaseInfo
            {
                Assets = new[] { package, checksum },
            };

            // Act and assert
            Assert.IsFalse(GitHubReleaseInfo.TryParseVersionTag(null, out var nullVersion));
            Assert.IsNull(nullVersion);

            Assert.IsFalse(GitHubReleaseInfo.TryParseVersionTag("invalid", out var invalidVersion));
            Assert.IsNull(invalidVersion);

            Assert.AreSame(checksum, release.SelectSha3ChecksumAsset(package));

            Assert.ThrowsExactly<ArgumentNullException>(() => release.SelectSha3ChecksumAsset(null));
        }

        /// <summary>
        /// Verifies that select package asset prefers hardware monitor zip.
        /// </summary>
        [TestMethod]
        public void SelectPackageAsset_PrefersHardwareMonitorZip()
        {
            // Arrange
            var release = new GitHubReleaseInfo
            {
                Assets =
                [
                    new GitHubReleaseAsset("BlackSharp.Hardware-source.zip", "https://example.invalid/source.zip", 1),
                    new GitHubReleaseAsset("BlackSharp.HardwareMonitor-win-x64.zip", "https://example.invalid/app.zip", 1),
                    new GitHubReleaseAsset("notes.txt", "https://example.invalid/notes.txt", 1),
                ],
            };

            // Act
            var asset = release.SelectPackageAsset("win", "x64");

            // Assert
            Assert.IsNotNull(asset);

            Assert.AreEqual("BlackSharp.HardwareMonitor-win-x64.zip", asset.Name);
        }

        /// <summary>
        /// Verifies that select package asset ignores source archives.
        /// </summary>
        [TestMethod]
        public void SelectPackageAsset_IgnoresSourceArchives()
        {
            // Arrange
            var release = new GitHubReleaseInfo
            {
                Assets =
                [
                    new GitHubReleaseAsset("BlackSharp.HardwareMonitor-source.7z", "https://example.invalid/source.7z", 1),
                    new GitHubReleaseAsset("BlackSharp.Hardware-src.zip", "https://example.invalid/src.zip", 1),
                ],
            };

            // Act
            var asset = release.SelectPackageAsset("win", "x64");

            // Assert
            Assert.IsNull(asset);
        }

        /// <summary>
        /// Verifies that select package asset prefers seven zip over zip.
        /// </summary>
        [TestMethod]
        public void SelectPackageAsset_PrefersSevenZipOverZip()
        {
            // Arrange
            var release = new GitHubReleaseInfo
            {
                Assets =
                [
                    new GitHubReleaseAsset("BlackSharp.HardwareMonitor-win-x64.zip", "https://example.invalid/app.zip", 1),
                    new GitHubReleaseAsset("BlackSharp.HardwareMonitor-win-x64.7z", "https://example.invalid/app.7z", 1),
                ],
            };

            // Act
            var asset = release.SelectPackageAsset("win", "x64");

            // Assert
            Assert.IsNotNull(asset);

            Assert.AreEqual("BlackSharp.HardwareMonitor-win-x64.7z", asset.Name);
        }

        /// <summary>
        /// Verifies that select package asset uses requested operating system and architecture.
        /// </summary>
        [TestMethod]
        public void SelectPackageAsset_UsesRequestedOperatingSystemAndArchitecture()
        {
            // Arrange
            var release = new GitHubReleaseInfo
            {
                Assets =
                [
                    new GitHubReleaseAsset(
                        "BlackSharp.HardwareMonitor-win-x64.zip",
                        "https://example.invalid/windows.zip",
                        1),
                    new GitHubReleaseAsset(
                        "BlackSharp.HardwareMonitor-linux-x64.zip",
                        "https://example.invalid/linux.zip",
                        1),
                    new GitHubReleaseAsset(
                        "BlackSharp.HardwareMonitor-linux-arm64.zip",
                        "https://example.invalid/linux-arm64.zip",
                        1),
                ],
            };

            // Act
            var asset = release.SelectPackageAsset("linux", "x64");

            // Assert
            Assert.IsNotNull(asset);

            Assert.AreEqual("BlackSharp.HardwareMonitor-linux-x64.zip", asset.Name);
        }

        /// <summary>
        /// Verifies rejection of package assets for incompatible platforms.
        /// </summary>
        [TestMethod]
        public void SelectPackageAsset_NeverFallsBackToAnIncompatiblePlatform()
        {
            // Arrange
            var release = new GitHubReleaseInfo
            {
                Assets =
                [
                    new GitHubReleaseAsset("TestProduct-win-x64.zip", "https://example.invalid/windows.zip", 1),
                    new GitHubReleaseAsset(
                        "TestProduct-linux-arm64.zip",
                        "https://example.invalid/linux-arm64.zip",
                        1),
                ],
            };

            // Act
            var asset = release.SelectPackageAsset("linux", "x64", "TestProduct");

            // Assert
            Assert.IsNull(asset);
        }

        /// <summary>
        /// Verifies that select package asset uses requested product.
        /// </summary>
        [TestMethod]
        public void SelectPackageAsset_UsesRequestedProduct()
        {
            // Arrange
            var release = new GitHubReleaseInfo
            {
                Assets =
                [
                    new GitHubReleaseAsset(
                        "BlackSharp.HardwareMonitor-win-x64.zip",
                        "https://example.invalid/hardware-monitor.zip",
                        1),
                    new GitHubReleaseAsset(
                        "TestProduct-win-x64.zip",
                        "https://example.invalid/test-product.zip",
                        1),
                ],
            };

            // Act
            var asset = release.SelectPackageAsset("win", "x64", "TestProduct");

            // Assert
            Assert.IsNotNull(asset);

            Assert.AreEqual("TestProduct-win-x64.zip", asset.Name);
        }

        /// <summary>
        /// Verifies that select sha 3 checksum asset finds package sidecar.
        /// </summary>
        [TestMethod]
        public void SelectSha3ChecksumAsset_FindsPackageSidecar()
        {
            // Arrange
            var package = new GitHubReleaseAsset("BlackSharp.HardwareMonitor-win-x64.zip", "https://example.invalid/app.zip", 1);
            var release = new GitHubReleaseInfo
            {
                Assets =
                [
                    package,
                    new GitHubReleaseAsset(package.Name + ".sha3-512", "https://example.invalid/app.zip.sha3-512", 1),
                ],
            };

            // Act
            var checksum = release.SelectSha3ChecksumAsset(package);

            // Assert
            Assert.IsNotNull(checksum);

            Assert.AreEqual(package.Name + ".sha3-512", checksum.Name);
        }

        /// <summary>
        /// Verifies that apply package async extracts zip package with sharp compress.
        /// </summary>
        /// <returns>A task that completes when the test finishes.</returns>
        [TestMethod]
        public async Task ApplyPackageAsync_ExtractsZipPackageWithSharpCompress()
        {
            // Arrange
            const string applicationAssemblyName = "TestApplication.dll";
            var workingDirectory                 = Path.Combine(Path.GetTempPath(), "BlackSharp.HardwareMonitor.Updater.Tests", Guid.NewGuid().ToString("N"));
            var targetDirectory                  = Path.Combine(workingDirectory, "target"         );
            var packageDirectory                 = Path.Combine(workingDirectory, "package"        );
            var packageRoot                      = Path.Combine(packageDirectory, "HardwareMonitor");

            // Act
            var packagePath = Path.Combine(workingDirectory, "update.zip"     );

            // Assert
            try
            {
                Directory.CreateDirectory(targetDirectory);
                Directory.CreateDirectory(packageRoot);

                File.WriteAllText(Path.Combine(targetDirectory, applicationAssemblyName), "old");
                File.WriteAllText(Path.Combine(packageRoot, applicationAssemblyName), "new");
                File.WriteAllText(Path.Combine(packageRoot, "marker.txt"), "updated");

                System.IO.Compression.ZipFile.CreateFromDirectory(packageDirectory, packagePath);

                var applier = new UpdatePackageApplier();

                await applier.ApplyPackageAsync(
                    packagePath,
                    new UpdatePackageOptions
                    {
                        RemovePackageAfterApply  = false,
                        RequiredApplicationFiles = [applicationAssemblyName],
                        TargetDirectory          = targetDirectory,
                    });

                Assert.AreEqual("new"    , File.ReadAllText(Path.Combine(targetDirectory, applicationAssemblyName)));
                Assert.AreEqual("updated", File.ReadAllText(Path.Combine(targetDirectory, "marker.txt"))           );
            }
            finally
            {
                if (Directory.Exists(workingDirectory))
                {
                    Directory.Delete(workingDirectory, true);
                }
            }
        }

        /// <summary>
        /// Verifies that apply package async supports A product specific application marker.
        /// </summary>
        /// <returns>A task that completes when the test finishes.</returns>
        [TestMethod]
        public async Task ApplyPackageAsync_SupportsAProductSpecificApplicationMarker()
        {
            // Arrange
            var workingDirectory = Path.Combine(Path.GetTempPath(), "BlackSharp.HardwareMonitor.Updater.Tests", Guid.NewGuid().ToString("N"));
            var targetDirectory  = Path.Combine(workingDirectory, "target");
            var packageDirectory = Path.Combine(workingDirectory, "package");

            // Act
            var packagePath = Path.Combine(workingDirectory, "update.zip");

            // Assert
            try
            {
                Directory.CreateDirectory(targetDirectory);
                Directory.CreateDirectory(packageDirectory);
                File.WriteAllText(Path.Combine(targetDirectory, "TestApplication.dll"), "old");
                File.WriteAllText(Path.Combine(packageDirectory, "TestApplication.dll"), "new");
                System.IO.Compression.ZipFile.CreateFromDirectory(packageDirectory, packagePath);

                await new UpdatePackageApplier().ApplyPackageAsync(
                    packagePath,
                    new UpdatePackageOptions
                    {
                        RemovePackageAfterApply  = false,
                        RequiredApplicationFiles = ["TestApplication.dll"],
                        TargetDirectory          = targetDirectory,
                    });

                Assert.AreEqual("new", File.ReadAllText(Path.Combine(targetDirectory, "TestApplication.dll")));
            }
            finally
            {
                if (Directory.Exists(workingDirectory))
                {
                    Directory.Delete(workingDirectory, true);
                }
            }
        }

        #endregion
    }
}
