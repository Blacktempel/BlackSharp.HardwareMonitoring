// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitoring.ApplicationUpdates.Packages;
using System.IO.Compression;

namespace BlackSharp.HardwareMonitoring.ApplicationUpdates.Tests.PackageHandling
{
    /// <summary>
    /// Verifies the behavior of update package applier.
    /// </summary>
    [TestClass]
    public sealed class UpdatePackageApplierTests
    {
        #region Fields

        /// <summary>
        /// Stores a solid 7z archive with an executable application marker and a regular data file.
        /// </summary>
        private const string SolidSevenZipPackage =
            "N3q8ryccAATHLMX9GwAAAAAAAAByAAAAAAAAADbXF3oBABZuZXcgZGF0YW5ldyBhcHBsaWNhdGlvbgABBAYAAQkbAAcL"
          + "AQABISEBAAwXAAgNAgkICgGgMJwiPHKKYAAABQIZBAAAAAARMwBkAGEAdABhAC4AdAB4AHQAAABUAGUAcwB0AEEAcABw"
          + "AGwAaQBjAGEAdABpAG8AbgAAABkAFQoBACCApIEggO2BAAA=";

        #endregion

        #region Public

        /// <summary>
        /// Verifies that a solid 7z package replaces both files and retains the archived execute permissions on Unix.
        /// </summary>
        [TestMethod]
        public async Task ApplyPackageAsync_ExtractsSolidSevenZipPackage()
        {
            // Arrange
            var directory       = CreateTestDirectory();
            var targetDirectory = Path.Combine(directory, "target");
            var applicationPath = Path.Combine(targetDirectory, "TestApplication");
            var dataPath        = Path.Combine(targetDirectory, "data.txt");
            var packagePath     = Path.Combine(directory, "package.7z");
            var applier         = new UpdatePackageApplier();

            try
            {
                Directory.CreateDirectory(targetDirectory);

                File.WriteAllBytes(packagePath, Convert.FromBase64String(SolidSevenZipPackage));
                File.WriteAllText(applicationPath, "old application");
                File.WriteAllText(dataPath, "old data");

                // Act
                await applier.ApplyPackageAsync(
                    packagePath,
                    new UpdatePackageOptions
                    {
                        RequiredApplicationFiles = new[] { "TestApplication" },
                        TargetDirectory          = targetDirectory,
                    });

                // Assert
                Assert.AreEqual("new application", File.ReadAllText(applicationPath));
                Assert.AreEqual("new data", File.ReadAllText(dataPath));

#if NET6_0_OR_GREATER
                if (!OperatingSystem.IsWindows())
                {
                    const UnixFileMode executable = UnixFileMode.UserExecute | UnixFileMode.GroupExecute | UnixFileMode.OtherExecute;

                    Assert.AreEqual(executable, File.GetUnixFileMode(applicationPath) & executable);
                    Assert.AreEqual((UnixFileMode)0, File.GetUnixFileMode(dataPath) & executable);
                }
#endif
            }
            finally
            {
                Directory.Delete(directory, true);
            }
        }

        /// <summary>
        /// Verifies that applying and committing an update keeps user data inside the replaced installation.
        /// </summary>
        [TestMethod]
        public async Task PreparePackageAsync_PreservesDataDirectoryOnCommit()
        {
            // Arrange
            var directory       = CreateTestDirectory();
            var targetDirectory = Path.Combine(directory, "target");
            var packagePath     = Path.Combine(directory, "package.zip");
            var dataDirectory   = Path.Combine(targetDirectory, "HardwareMonitor");

            try
            {
                Directory.CreateDirectory(dataDirectory);

                File.WriteAllText(Path.Combine(targetDirectory, "TestApplication.dll"), "old");
                File.WriteAllText(Path.Combine(dataDirectory  , "settings.json"), "user data");

                CreatePackage(packagePath, new PackageEntry("TestApplication.dll", "new"));

                var applier = new UpdatePackageApplier();

                using var preparedPackage = await applier.PreparePackageAsync(
                    packagePath,
                    new UpdatePackageOptions
                    {
                        PreservedDirectoryNames  = new[] { "HardwareMonitor" },
                        RequiredApplicationFiles = new[] { "TestApplication.dll" },
                        TargetDirectory          = targetDirectory,
                    });

                // Act
                preparedPackage.Apply();
                preparedPackage.Commit();

                // Assert
                Assert.AreEqual("new", File.ReadAllText(Path.Combine(targetDirectory, "TestApplication.dll")));
                Assert.AreEqual("user data", File.ReadAllText(Path.Combine(dataDirectory, "settings.json")));

                Assert.HasCount(0, Directory.GetDirectories(directory, "target.backup-*"));
            }
            finally
            {
                Directory.Delete(directory, true);
            }
        }

        /// <summary>
        /// Verifies that applying and rolling back an update keeps user data inside the replaced installation.
        /// </summary>
        [TestMethod]
        public async Task PreparePackageAsync_PreservesDataDirectoryOnRollback()
        {
            // Arrange
            var directory       = CreateTestDirectory();
            var targetDirectory = Path.Combine(directory, "target");
            var packagePath     = Path.Combine(directory, "package.zip");
            var dataDirectory   = Path.Combine(targetDirectory, "HardwareMonitor");

            try
            {
                Directory.CreateDirectory(dataDirectory);

                File.WriteAllText(Path.Combine(targetDirectory, "TestApplication.dll"), "old");
                File.WriteAllText(Path.Combine(dataDirectory, "settings.json"), "initial");

                CreatePackage(packagePath, new PackageEntry("TestApplication.dll", "new"));

                var applier = new UpdatePackageApplier();

                using var preparedPackage = await applier.PreparePackageAsync(
                    packagePath,
                    new UpdatePackageOptions
                    {
                        PreservedDirectoryNames  = new[] { "HardwareMonitor" },
                        RequiredApplicationFiles = new[] { "TestApplication.dll" },
                        TargetDirectory          = targetDirectory,
                    });

                // Act
                preparedPackage.Apply();

                File.WriteAllText(Path.Combine(dataDirectory, "settings.json"), "updated");
                preparedPackage.Rollback();

                // Assert
                Assert.AreEqual("old", File.ReadAllText(Path.Combine(targetDirectory, "TestApplication.dll")));
                Assert.AreEqual("updated", File.ReadAllText(Path.Combine(dataDirectory, "settings.json")));
            }
            finally
            {
                Directory.Delete(directory, true);
            }
        }

        /// <summary>
        /// Verifies that preparation rejects a package entry that uses a reserved directory name.
        /// </summary>
        /// <param name="entryPath">The path of the archive entry that conflicts with the reserved name.</param>
        /// <returns>A task that completes when the package rejection is verified.</returns>
        [TestMethod]
        [DataRow("HardwareMonitor")]
        [DataRow("HardwareMonitor/settings.json")]
        public async Task PreparePackageAsync_RejectsPreservedDirectoryCollision(string entryPath)
        {
            // Arrange
            var directory       = CreateTestDirectory();
            var targetDirectory = Path.Combine(directory, "target");
            var dataDirectory   = Path.Combine(targetDirectory, "HardwareMonitor");
            var applicationPath = Path.Combine(targetDirectory, "TestApplication.dll");
            var settingsPath    = Path.Combine(dataDirectory, "settings.json");
            var packagePath     = Path.Combine(directory, "package.zip");

            try
            {
                Directory.CreateDirectory(dataDirectory);

                File.WriteAllText(applicationPath, "old");
                File.WriteAllText(settingsPath, "user data");

                CreatePackage(
                    packagePath,
                    new PackageEntry("TestApplication.dll", "new"),
                    new PackageEntry(entryPath, "package data"));

                var applier = new UpdatePackageApplier();

                // Act
                var failure = await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => applier.PreparePackageAsync(
                    packagePath,
                    new UpdatePackageOptions
                    {
                        PreservedDirectoryNames  = ["HardwareMonitor"],
                        RequiredApplicationFiles = ["TestApplication.dll"],
                        TargetDirectory          = targetDirectory,
                    }));

                // Assert
                StringAssert.Contains(failure.Message, "conflicts with a preserved data directory");

                Assert.AreEqual("old", File.ReadAllText(applicationPath));
                Assert.AreEqual("user data", File.ReadAllText(settingsPath));

                Assert.IsEmpty(Directory.GetDirectories(directory, "target.backup-*"));
            }
            finally
            {
                Directory.Delete(directory, true);
            }
        }

        /// <summary>
        /// Verifies that apply package async rejects missing package.
        /// </summary>
        /// <returns>A task that completes when the missing-package check finishes.</returns>
        [TestMethod]
        public async Task ApplyPackageAsync_RejectsMissingPackage()
        {
            // Arrange
            var applier = new UpdatePackageApplier();

            // Act and assert
            await Assert.ThrowsAsync<FileNotFoundException>(
                () => applier.ApplyPackageAsync(
                    Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".zip"),
                    new UpdatePackageOptions
                    {
                        TargetDirectory = Path.GetTempPath(),
                    }));
        }

        /// <summary>
        /// Verifies validation of blank packages, target directories, and required marker files.
        /// </summary>
        [TestMethod]
        public async Task ApplyPackageAsync_ValidatesAllTargetSafetyRequirements()
        {
            // Arrange
            var directory   = CreateTestDirectory();
            var packagePath = Path.Combine(directory, "package.zip");
            var missingPath = Path.Combine(directory, "missing-target");

            try
            {
                File.WriteAllText(packagePath, "validation runs before archive parsing");

                var applier = new UpdatePackageApplier();

                // Act and assert
                await Assert.ThrowsExactlyAsync<ArgumentException>(
                    () => applier.ApplyPackageAsync(" ", new UpdatePackageOptions()));
                await Assert.ThrowsExactlyAsync<ArgumentException>(
                    () => applier.ApplyPackageAsync(packagePath, null));
                await Assert.ThrowsExactlyAsync<DirectoryNotFoundException>(
                    () => applier.ApplyPackageAsync(
                        packagePath,
                        new UpdatePackageOptions
                        {
                            TargetDirectory          = missingPath,
                            RequiredApplicationFiles = new[] { "Application.dll" },
                        }));
                await Assert.ThrowsExactlyAsync<InvalidOperationException>(
                    () => applier.ApplyPackageAsync(
                        packagePath,
                        new UpdatePackageOptions
                        {
                            TargetDirectory          = Path.GetPathRoot(directory),
                            RequiredApplicationFiles = new[] { "Application.dll" },
                        }));
                await Assert.ThrowsExactlyAsync<InvalidOperationException>(
                    () => applier.ApplyPackageAsync(
                        packagePath,
                        new UpdatePackageOptions
                        {
                            TargetDirectory          = directory,
                            RequiredApplicationFiles = new[] { " ", null },
                        }));
            }
            finally
            {
                Directory.Delete(directory, true);
            }
        }

        /// <summary>
        /// Verifies that package application rejects a target with a missing application marker.
        /// </summary>
        /// <returns>The result of applying the package to an invalid target.</returns>
        [TestMethod]
        public async Task ApplyPackageAsync_RejectsTargetWithoutApplicationMarker()
        {
            // Arrange
            var directory = Path.Combine(
                Path.GetTempPath(),
                "BlackSharp.HardwareMonitoring.ApplicationUpdates.Tests",
                Guid.NewGuid().ToString("N"));
            var targetDirectory = Path.Combine(directory, "target"     );

            // Act
            var packagePath = Path.Combine(directory, "package.zip");

            // Assert
            try
            {
                Directory.CreateDirectory(targetDirectory);

                File.WriteAllText(packagePath, "not a real package");

                var applier = new UpdatePackageApplier();

                await Assert.ThrowsAsync<InvalidOperationException>(
                    () => applier.ApplyPackageAsync(
                        packagePath,
                        new UpdatePackageOptions
                        {
                            RequiredApplicationFiles = ["TestApplication.dll"],
                            TargetDirectory          = targetDirectory,
                        }));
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
        /// Verifies that apply package async rejects entries outside extraction root.
        /// </summary>
        /// <returns>A task that completes when the extraction-path check finishes.</returns>
        [TestMethod]
        public async Task ApplyPackageAsync_RejectsEntriesOutsideExtractionRoot()
        {
            // Arrange
            var directory       = CreateTestDirectory();
            var targetDirectory = Path.Combine(directory, "target"     );

            // Act
            var packagePath = Path.Combine(directory, "package.zip");

            // Assert
            try
            {
                Directory.CreateDirectory(targetDirectory);

                File.WriteAllText(Path.Combine(targetDirectory, "TestApplication.dll"), "marker");

                CreatePackage(packagePath, new PackageEntry("../outside.txt", "outside"));

                var applier = new UpdatePackageApplier();

                await Assert.ThrowsAsync<InvalidDataException>(() =>
                    applier.ApplyPackageAsync(
                        packagePath,
                        new UpdatePackageOptions
                        {
                            RemovePackageAfterApply  = false,
                            RequiredApplicationFiles = ["TestApplication.dll"],
                            TargetDirectory          = targetDirectory,
                        }));

                Assert.IsFalse(File.Exists(Path.Combine(directory, "outside.txt")));
            }
            finally
            {
                Directory.Delete(directory, true);
            }
        }

        /// <summary>
        /// Verifies that apply package async uses single nested directory as package root.
        /// </summary>
        /// <returns>A task that completes when the nested-package check finishes.</returns>
        [TestMethod]
        public async Task ApplyPackageAsync_UsesSingleNestedDirectoryAsPackageRoot()
        {
            // Arrange
            var directory       = CreateTestDirectory();
            var targetDirectory = Path.Combine(directory, "target"     );

            // Act
            var packagePath = Path.Combine(directory, "package.zip");

            // Assert
            try
            {
                Directory.CreateDirectory(targetDirectory);

                File.WriteAllText(Path.Combine(targetDirectory, "TestApplication.dll"), "old");

                CreatePackage(
                    packagePath,
                    new PackageEntry("Application/TestApplication.dll", "new"),
                    new PackageEntry("Application/readme.txt", "nested"));

                var applier = new UpdatePackageApplier();

                await applier.ApplyPackageAsync(
                    packagePath,
                    new UpdatePackageOptions
                    {
                        RemovePackageAfterApply  = false,
                        RequiredApplicationFiles = ["TestApplication.dll"],
                        TargetDirectory          = targetDirectory,
                    });

                Assert.AreEqual("new"   , File.ReadAllText(Path.Combine(targetDirectory, "TestApplication.dll")));
                Assert.AreEqual("nested", File.ReadAllText(Path.Combine(targetDirectory, "readme.txt"))         );

                Assert.IsFalse(Directory.Exists(Path.Combine(targetDirectory, "Application")));
            }
            finally
            {
                Directory.Delete(directory, true);
            }
        }

        /// <summary>
        /// Verifies that preparation leaves the live installation untouched and rollback restores it after apply.
        /// </summary>
        [TestMethod]
        public async Task PreparePackageAsync_StagesBeforeApplyAndSupportsRollback()
        {
            // Arrange
            var directory       = CreateTestDirectory();
            var targetDirectory = Path.Combine(directory, "target");
            var packagePath     = Path.Combine(directory, "package.zip");

            try
            {
                Directory.CreateDirectory(targetDirectory);

                var applicationPath = Path.Combine(targetDirectory, "TestApplication.dll");

                File.WriteAllText(applicationPath, "old");

                CreatePackage(
                    packagePath,
                    new PackageEntry("TestApplication.dll", "new"),
                    new PackageEntry("new-file.txt", "new"));

                var applier = new UpdatePackageApplier();

                using var preparedPackage = await applier.PreparePackageAsync(
                    packagePath,
                    new UpdatePackageOptions
                    {
                        RemovePackageAfterApply  = false,
                        RequiredApplicationFiles = ["TestApplication.dll"],
                        TargetDirectory          = targetDirectory,
                    });

                // Act and assert
                Assert.AreEqual("old", File.ReadAllText(applicationPath));
                Assert.IsFalse(File.Exists(Path.Combine(targetDirectory, "new-file.txt")));

                preparedPackage.Apply();

                Assert.AreEqual("new", File.ReadAllText(applicationPath));
                Assert.HasCount(1, Directory.GetDirectories(directory, "target.backup-*"));

                preparedPackage.Rollback();

                Assert.AreEqual("old", File.ReadAllText(applicationPath));
                Assert.IsFalse(File.Exists(Path.Combine(targetDirectory, "new-file.txt")));
                Assert.HasCount(0, Directory.GetDirectories(directory, "target.backup-*"));
            }
            finally
            {
                Directory.Delete(directory, true);
            }
        }

        /// <summary>
        /// Verifies that commit retains the new installation and removes its backup.
        /// </summary>
        [TestMethod]
        public async Task PreparedPackage_CommitFinalizesNewInstallation()
        {
            // Arrange
            var directory       = CreateTestDirectory();
            var targetDirectory = Path.Combine(directory, "target");
            var packagePath     = Path.Combine(directory, "package.zip");

            try
            {
                Directory.CreateDirectory(targetDirectory);

                var applicationPath = Path.Combine(targetDirectory, "TestApplication.dll");

                File.WriteAllText(applicationPath, "old");
                CreatePackage(packagePath, new PackageEntry("TestApplication.dll", "new"));

                var applier = new UpdatePackageApplier();

                using var preparedPackage = await applier.PreparePackageAsync(
                    packagePath,
                    new UpdatePackageOptions
                    {
                        RequiredApplicationFiles = ["TestApplication.dll"],
                        TargetDirectory          = targetDirectory,
                    });

                // Act
                preparedPackage.Apply();
                preparedPackage.Commit();

                // Assert
                Assert.AreEqual("new", File.ReadAllText(applicationPath));
                Assert.HasCount(0, Directory.GetDirectories(directory, "target.backup-*"));
                Assert.IsFalse(File.Exists(packagePath));
            }
            finally
            {
                Directory.Delete(directory, true);
            }
        }

        /// <summary>
        /// Verifies that canceling an update preserves the previous installation and user data.
        /// </summary>
        [TestMethod]
        public async Task PreparedPackage_RestoresInstallationWhenApplyIsCanceled()
        {
            // Arrange
            var directory       = CreateTestDirectory();
            var targetDirectory = Path.Combine(directory, "target");
            var dataDirectory   = Path.Combine(targetDirectory, "data");
            var applicationPath = Path.Combine(targetDirectory, "TestApplication.dll");
            var userFile        = Path.Combine(dataDirectory, "settings.txt");
            var packagePath     = Path.Combine(directory, "package.zip");

            try
            {
                Directory.CreateDirectory(dataDirectory);
                File.WriteAllText(applicationPath, "old");
                File.WriteAllText(userFile, "custom settings");

                CreatePackage(
                    packagePath,
                    new PackageEntry("TestApplication.dll", "new"),
                    new PackageEntry("new-file.txt", "new"));

                var applier = new UpdatePackageApplier();

                using var preparedPackage = await applier.PreparePackageAsync(
                    packagePath,
                    new UpdatePackageOptions
                    {
                        PreservedDirectoryNames  = new[] { "data" },
                        RequiredApplicationFiles = new[] { "TestApplication.dll" },
                        TargetDirectory          = targetDirectory,
                    });

                var cancellationToken = new CancellationToken(true);

                // Act and assert
                Assert.ThrowsExactly<OperationCanceledException>(() => preparedPackage.Apply(cancellationToken: cancellationToken));

                // Assert
                Assert.AreEqual("old", File.ReadAllText(applicationPath));
                Assert.AreEqual("custom settings", File.ReadAllText(userFile));
                Assert.IsFalse(File.Exists(Path.Combine(targetDirectory, "new-file.txt")));
                Assert.IsTrue(File.Exists(packagePath));
                Assert.IsEmpty(Directory.GetDirectories(directory, "target.backup-*"));
            }
            finally
            {
                Directory.Delete(directory, true);
            }
        }

        /// <summary>
        /// Verifies that an uncommitted update is rolled back on disposal, including moved user data.
        /// </summary>
        [TestMethod]
        public async Task PreparedPackage_DisposeRollsBackAnUncommittedUpdate()
        {
            // Arrange
            var directory       = CreateTestDirectory();
            var targetDirectory = Path.Combine(directory, "target");
            var dataDirectory   = Path.Combine(targetDirectory, "data");
            var applicationPath = Path.Combine(targetDirectory, "TestApplication.dll");
            var userFile        = Path.Combine(dataDirectory, "settings.txt");
            var packagePath     = Path.Combine(directory, "package.zip");

            try
            {
                Directory.CreateDirectory(dataDirectory);
                File.WriteAllText(applicationPath, "old");
                File.WriteAllText(userFile, "settings");
                CreatePackage(packagePath, new PackageEntry("TestApplication.dll", "new"), new PackageEntry("new-file.txt", "new"));

                var applier = new UpdatePackageApplier();

                using var package = await applier.PreparePackageAsync(
                    packagePath,
                    new UpdatePackageOptions
                    {
                        PreservedDirectoryNames  = ["data"],
                        RequiredApplicationFiles = ["TestApplication.dll"],
                        TargetDirectory          = targetDirectory,
                    });

                // Act and assert
                Assert.ThrowsExactly<InvalidOperationException>(() => package.Commit());

                package.Apply();

                Assert.AreEqual("new", File.ReadAllText(applicationPath));
                Assert.AreEqual("settings", File.ReadAllText(userFile));
                Assert.ThrowsExactly<InvalidOperationException>(() => package.Apply());

                package.Dispose();
                package.Dispose();

                Assert.AreEqual("old", File.ReadAllText(applicationPath));
                Assert.AreEqual("settings", File.ReadAllText(userFile));
                Assert.IsFalse(File.Exists(Path.Combine(targetDirectory, "new-file.txt")));
                Assert.IsTrue(File.Exists(packagePath));
                Assert.IsEmpty(Directory.GetDirectories(directory, "target.backup-*"));
                Assert.ThrowsExactly<ObjectDisposedException>(() => package.Commit());
            }
            finally
            {
                Directory.Delete(directory, true);
            }
        }

        /// <summary>
        /// Verifies that abandoning a prepared package leaves both the current installation and archive intact.
        /// </summary>
        [TestMethod]
        public async Task PreparedPackage_CanBeRolledBackBeforeApply()
        {
            // Arrange
            var directory       = CreateTestDirectory();
            var targetDirectory = Path.Combine(directory, "target");
            var applicationPath = Path.Combine(targetDirectory, "TestApplication.dll");
            var packagePath     = Path.Combine(directory, "package.zip");

            try
            {
                Directory.CreateDirectory(targetDirectory);
                File.WriteAllText(applicationPath, "old");
                CreatePackage(packagePath, new PackageEntry("TestApplication.dll", "new"));

                var applier = new UpdatePackageApplier();

                using var package = await applier.PreparePackageAsync(
                    packagePath,
                    new UpdatePackageOptions
                    {
                        RequiredApplicationFiles = ["TestApplication.dll"],
                        TargetDirectory          = targetDirectory,
                    });

                // Act
                package.Rollback();
                package.Rollback();

                // Assert
                Assert.AreEqual("old", File.ReadAllText(applicationPath));
                Assert.IsTrue(File.Exists(packagePath));
                Assert.IsEmpty(Directory.GetDirectories(directory, "target.backup-*"));
                Assert.ThrowsExactly<InvalidOperationException>(() => package.Apply());
            }
            finally
            {
                Directory.Delete(directory, true);
            }
        }

        /// <summary>
        /// Verifies that preparation rejects a package missing a recognized application entry point.
        /// </summary>
        [TestMethod]
        public async Task PreparePackageAsync_RejectsPackageWithoutApplicationMarker()
        {
            // Arrange
            var directory       = CreateTestDirectory();
            var targetDirectory = Path.Combine(directory, "target");
            var packagePath     = Path.Combine(directory, "package.zip");

            try
            {
                Directory.CreateDirectory(targetDirectory);

                var applicationPath = Path.Combine(targetDirectory, "TestApplication.dll");

                File.WriteAllText(applicationPath, "old");
                CreatePackage(packagePath, new PackageEntry("readme.txt", "missing marker"));

                var applier = new UpdatePackageApplier();

                // Act and assert
                await Assert.ThrowsExactlyAsync<InvalidDataException>(
                    () => applier.PreparePackageAsync(
                        packagePath,
                        new UpdatePackageOptions
                        {
                            RemovePackageAfterApply  = false,
                            RequiredApplicationFiles = ["TestApplication.dll"],
                            TargetDirectory          = targetDirectory,
                        }));

                Assert.AreEqual("old", File.ReadAllText(applicationPath));
                Assert.HasCount(0, Directory.GetDirectories(directory, "target.backup-*"));
            }
            finally
            {
                Directory.Delete(directory, true);
            }
        }

        #endregion

        #region Private

        /// <summary>
        /// Writes the supplied text entries to a ZIP package.
        /// </summary>
        /// <param name="packagePath">The ZIP file to create.</param>
        /// <param name="entries">The files to put in the archive.</param>
        private static void CreatePackage(string packagePath, params PackageEntry[] entries)
        {
            using ZipArchive archive = ZipFile.Open(packagePath, ZipArchiveMode.Create);

            // Write the text of each configured entry to its archive path.
            foreach (var file in entries)
            {
                var entry        = archive.CreateEntry(file.Path);
                using var writer = new StreamWriter(entry.Open());

                writer.Write(file.Content);
            }
        }

        /// <summary>
        /// Verifies that create test directory.
        /// </summary>
        /// <returns>A new test directory instance.</returns>
        private static string CreateTestDirectory()
        {
            var directory = Path.Combine(
                Path.GetTempPath(),
                "BlackSharp.HardwareMonitoring.ApplicationUpdates.Tests",
                Guid.NewGuid().ToString("N"));

            Directory.CreateDirectory(directory);

            return directory;
        }

        #endregion

        #region Nested Types

        /// <summary>
        /// Describes a text file in the test package.
        /// </summary>
        private readonly struct PackageEntry
        {
            #region Constructor

            /// <summary>
            /// Initializes a value that describes a text file in the test package.
            /// </summary>
            /// <param name="path">The entry path relative to the archive root.</param>
            /// <param name="content">The text to write.</param>
            public PackageEntry(string path, string content)
            {
                Path    = path;
                Content = content;
            }

            #endregion

            #region Properties

            /// <summary>
            /// Gets the entry path relative to the archive root.
            /// </summary>
            public string Path { get; }

            /// <summary>
            /// Gets the text to write.
            /// </summary>
            public string Content { get; }

            #endregion
        }

        #endregion
    }
}
