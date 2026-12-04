// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitoring.ApplicationUpdates.Configuration;
using BlackSharp.HardwareMonitoring.ApplicationUpdates.Releases;
using BlackSharp.HardwareMonitoring.ApplicationUpdates.Security;
using BlackSharpSha3_512 = BlackSharp.Core.Security.Cryptography.SHA3_512;
using PlatformOperatingSystem = BlackSharp.Core.Platform.OperatingSystem;

namespace BlackSharp.HardwareMonitoring.ApplicationUpdates.Tests.Security
{
    /// <summary>
    /// Verifies update-package hashes, binary filtering, and update result models.
    /// </summary>
    [TestClass]
    public sealed class PackageSecurityTests
    {
        #region Public

        /// <summary>
        /// Verifies accepted checksum layouts and all invalid hash inputs.
        /// </summary>
        [TestMethod]
        public void PackageHashVerifierAcceptsValidChecksumsAndRejectsInvalidInputs()
        {
            // Arrange
            var directory    = CreateTemporaryDirectory();
            var packagePath  = Path.Combine(directory, "package.zip");
            var checksumPath = Path.Combine(directory, "checksums.txt");

            try
            {
                File.WriteAllBytes(packagePath, new byte[] { 1, 2, 3, 4, 5 });

                byte[] hash;

                using (var algorithm = new BlackSharpSha3_512())
                {
                    hash = algorithm.ComputeHash(File.ReadAllBytes(packagePath));
                }

                var hashText = BitConverter.ToString(hash).Replace("-", string.Empty);
                var verifier = new PackageHashVerifier();

                // Act and assert
                verifier.Verify(packagePath, hashText);
                verifier.Verify(packagePath, "FFFFFFFF  unrelated.zip\n" + hashText + "  package.zip");

                File.WriteAllText(checksumPath, hashText + " *package.zip");
                verifier.VerifyFile(packagePath, checksumPath);

                Assert.ThrowsExactly<FileNotFoundException>(() => verifier.Verify(null, hashText));
                Assert.ThrowsExactly<FileNotFoundException>(() => verifier.Verify(Path.Combine(directory, "missing.zip"), hashText));
                Assert.ThrowsExactly<FileNotFoundException>(() => verifier.VerifyFile(packagePath, null));
                Assert.ThrowsExactly<FileNotFoundException>(() => verifier.VerifyFile(packagePath, Path.Combine(directory, "missing.txt")));
                Assert.ThrowsExactly<InvalidDataException>(() => verifier.Verify(packagePath, null));
                Assert.ThrowsExactly<InvalidDataException>(() => verifier.Verify(packagePath, "not-hex"));
                Assert.ThrowsExactly<InvalidDataException>(() => verifier.Verify(packagePath, "00"));

                var mismatchedHash = (byte[])hash.Clone();
                mismatchedHash[0] ^= 0xFF;

                Assert.ThrowsExactly<InvalidDataException>(
                    () => verifier.Verify(
                        packagePath,
                        BitConverter.ToString(mismatchedHash).Replace("-", string.Empty)));
            }
            finally
            {
                Directory.Delete(directory, true);
            }
        }

        /// <summary>
        /// Verifies that enabled binary validation visits supported binaries and honors cancellation.
        /// </summary>
        [TestMethod]
        public void BinarySignatureVerifierFiltersFilesAndHonorsCancellation()
        {
            // Arrange
            var directory  = CreateTemporaryDirectory();
            var binaryPath = Path.Combine(directory, "payload.dll");

            try
            {
                File.Copy(typeof(PackageSecurityTests).Assembly.Location, binaryPath);
                File.WriteAllText(Path.Combine(directory, "payload.txt"), "ignored");

                var options = new SignatureVerificationOptions
                {
                    Enabled            = true,
                    TrustedThumbprints = new[] { " ", "AA:BB" },
                };

                using var cancellationSource = new CancellationTokenSource();

                cancellationSource.Cancel();

                // Act and assert
                Assert.ThrowsExactly<OperationCanceledException>(
                    () => new BinarySignatureVerifier().VerifyDirectory(
                        directory,
                        options,
                        cancellationToken: cancellationSource.Token));

                if (PlatformOperatingSystem.IsWindows())
                {
                    Assert.ThrowsExactly<InvalidOperationException>(
                        () => new BinarySignatureVerifier().VerifyDirectory(directory, options));
                }
                else
                {
                    Assert.ThrowsExactly<PlatformNotSupportedException>(
                        () => new BinarySignatureVerifier().VerifyDirectory(directory, options));
                }
            }
            finally
            {
                Directory.Delete(directory, true);
            }
        }

        /// <summary>
        /// Verifies update product and immutable result model values.
        /// </summary>
        [TestMethod]
        public void UpdateModelsPreserveAllValues()
        {
            // Arrange
            var asset = new GitHubReleaseAsset("package.zip", "https://example.invalid/package.zip", 12);
            var release = new GitHubReleaseInfo
            {
                TagName = "v2.0.0",
                Version = new Version(2, 0),
                Assets  = new[] { asset },
            };
            var product = new ApplicationUpdateProduct
            {
                ApplicationAssemblyName   = "ApplicationAssembly",
                ApplicationExecutableName = "ApplicationExecutable",
                Owner                     = "Owner",
                ProductToken              = "Product",
                Repository                = "Repository",
                ServiceAssemblyName       = "ServiceAssembly",
                ServiceExecutableName     = "ServiceExecutable",
                UpdaterAssemblyName       = "UpdaterAssembly",
                UpdaterExecutableName     = "UpdaterExecutable",
            };

            // Act
            var checkResult  = new UpdateCheckResult(true, new Version(1, 0), release.Version, "Notes", asset);
            var downloaded   = new DownloadedUpdatePackage("package", "checksum", release, asset);
            var verification = new AuthenticodeVerificationResult("file", "subject", "thumbprint");

            // Assert
            Assert.AreEqual("ApplicationAssembly"  , product.ApplicationAssemblyName  );
            Assert.AreEqual("ApplicationExecutable", product.ApplicationExecutableName);
            Assert.AreEqual("Owner"                , product.Owner                    );
            Assert.AreEqual("Product"              , product.ProductToken             );
            Assert.AreEqual("Repository"           , product.Repository               );
            Assert.AreEqual("ServiceAssembly"      , product.ServiceAssemblyName      );
            Assert.AreEqual("ServiceExecutable"    , product.ServiceExecutableName    );
            Assert.AreEqual("UpdaterAssembly"      , product.UpdaterAssemblyName      );
            Assert.AreEqual("UpdaterExecutable"    , product.UpdaterExecutableName    );

            Assert.IsTrue(checkResult.IsUpdateAvailable);

            Assert.AreEqual(new Version(1, 0), checkResult.CurrentVersion);
            Assert.AreEqual(release.Version  , checkResult.LatestVersion );
            Assert.AreEqual("Notes"          , checkResult.ReleaseNotes  );

            Assert.AreSame(asset, checkResult.Asset);

            Assert.AreEqual("package" , downloaded.FilePath        );
            Assert.AreEqual("checksum", downloaded.ChecksumFilePath);

            Assert.AreSame(release, downloaded.Release);
            Assert.AreSame(asset, downloaded.Asset);

            Assert.AreEqual("file"      , verification.FilePath  );
            Assert.AreEqual("subject"   , verification.Subject   );
            Assert.AreEqual("thumbprint", verification.Thumbprint);
        }

        #endregion

        #region Private

        /// <summary>
        /// Creates an isolated directory for package verification tests.
        /// </summary>
        private static string CreateTemporaryDirectory()
        {
            var directory = Path.Combine(
                Path.GetTempPath(),
                "BlackSharp.HardwareMonitoring.ApplicationUpdates.Tests",
                Guid.NewGuid().ToString("N"));

            Directory.CreateDirectory(directory);

            return directory;
        }

        #endregion
    }
}
