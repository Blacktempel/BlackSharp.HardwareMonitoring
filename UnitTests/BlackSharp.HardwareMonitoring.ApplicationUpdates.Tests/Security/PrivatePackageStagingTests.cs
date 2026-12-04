// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitoring.ApplicationUpdates.Configuration;
using BlackSharp.HardwareMonitoring.ApplicationUpdates.Packages;
using System.IO.Compression;
using System.Reflection;

#if NET8_0_OR_GREATER
using PlatformOperatingSystem = BlackSharp.Core.Platform.OperatingSystem;
#endif

namespace BlackSharp.HardwareMonitoring.ApplicationUpdates.Tests.Security
{
    /// <summary>
    /// Verifies private package extraction and cleanup.
    /// </summary>
    [TestClass]
    public sealed class PrivatePackageStagingTests
    {
        #region Public

        /// <summary>
        /// Verifies that package preparation reserves a private staging directory and releases it on disposal.
        /// </summary>
        /// <returns>A task that completes after private extraction and disposal cleanup have been verified.</returns>
        [TestMethod]
        public async Task PreparationUsesPrivateIndependentStagingAndDisposalRemovesIt()
        {
            // Arrange
            var directory = Path.Combine(Path.GetTempPath(), "BlackSharp.PrivateStaging.Tests-" + Guid.NewGuid().ToString("N"));

            Directory.CreateDirectory(directory);

            string staging = null;

            try
            {
                var target = Directory.CreateDirectory(Path.Combine(directory, "target")).FullName;

                File.WriteAllText(Path.Combine(target, "Application.dll"), "old");

                var package = Path.Combine(directory, "package.zip");

                using (var archive = ZipFile.Open(package, ZipArchiveMode.Create))
                {
                    using (var writer = new StreamWriter(archive.CreateEntry("Application.dll").Open()))
                    {
                        writer.Write("new");
                    }
                }

                var options = new UpdatePackageOptions
                {
                    TargetDirectory          = target,
                    RequiredApplicationFiles = new[]
                    {
                        "Application.dll",
                    },
                };

                // Act
                using (var prepared = await new UpdatePackageApplier().PreparePackageAsync(package, options))
                {
                    staging = (string)typeof(PreparedUpdatePackage)
                        .GetField("_stagingDirectory", BindingFlags.Instance | BindingFlags.NonPublic)
                        .GetValue(prepared);

                    // Assert
                    Assert.IsTrue(Directory.Exists(staging));

                    Assert.StartsWith(ApplicationUpdateDefaults.ComponentName + "-", Path.GetFileName(staging));

                    Assert.AreNotEqual(
                        Path.Combine(Path.GetTempPath(), ApplicationUpdateDefaults.ComponentName),
                        Path.GetDirectoryName(staging));

#if NET8_0_OR_GREATER
                    if (PlatformOperatingSystem.IsLinux())
                    {
                        Assert.AreEqual(
                            UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute,
                            File.GetUnixFileMode(staging));
                    }
#endif
                }

                // Assert
                Assert.IsFalse(Directory.Exists(staging));
                Assert.AreEqual("old", File.ReadAllText(Path.Combine(target, "Application.dll")));
            }
            finally
            {
                Directory.Delete(directory, true);
            }
        }

        #endregion
    }
}
