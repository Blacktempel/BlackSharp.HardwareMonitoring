// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitoring.Service.Hosting;
using System.Reflection;
using System.Runtime.InteropServices;
using PlatformOperatingSystem = BlackSharp.Core.Platform.OperatingSystem;

namespace BlackSharp.HardwareMonitoring.Service.Tests.Hosting
{
    /// <summary>
    /// Verifies the behavior of operating system description provider.
    /// </summary>
    [TestClass]
    public sealed class OperatingSystemDescriptionProviderTests
    {
        #region Public

        /// <summary>
        /// Verifies that current operating system description is available.
        /// </summary>
        [TestMethod]
        public void GetDescription_CurrentOperatingSystemDescriptionIsAvailable()
        {
            // Act
            var description = OperatingSystemDescriptionProvider.GetDescription();

            // Assert
            Assert.IsFalse(string.IsNullOrWhiteSpace(description));

            if (PlatformOperatingSystem.IsWindows())
            {
                Assert.Contains("(Build ", description, StringComparison.Ordinal);
            }
            else if (PlatformOperatingSystem.IsLinux())
            {
                Assert.Contains("(Linux", description, StringComparison.Ordinal);
            }
        }

        /// <summary>
        /// Verifies that Windows 11 description contains edition architecture and build.
        /// </summary>
        [TestMethod]
        public void FormatWindowsDescription_Windows11Metadata()
        {
            // Act and assert
            Assert.AreEqual(
                "Windows 11 Pro 64-Bit (Build 26100)",
                OperatingSystemDescriptionProvider.FormatWindowsDescription(
                    "Windows 10 Pro",
                    "Professional",
                    10,
                    0,
                    26100,
                    true,
                    "64-Bit"));
        }

        /// <summary>
        /// Verifies that Windows description preserves older client product name.
        /// </summary>
        [TestMethod]
        public void FormatWindowsDescription_PreservesOlderClientProductName()
        {
            // Act and assert
            Assert.AreEqual(
                "Windows 8.1 Pro 64-Bit (Build 9600)",
                OperatingSystemDescriptionProvider.FormatWindowsDescription(
                    "Windows 8.1 Pro",
                    "Professional",
                    6,
                    3,
                    9600,
                    true,
                    "64-Bit"));
        }

        /// <summary>
        /// Verifies that Windows description preserves server product name.
        /// </summary>
        [TestMethod]
        public void FormatWindowsDescription_PreservesServerProductName()
        {
            // Act and assert
            Assert.AreEqual(
                "Windows Server 2022 Datacenter 64-Bit (Build 20348)",
                OperatingSystemDescriptionProvider.FormatWindowsDescription(
                    "Windows Server 2022 Datacenter",
                    "ServerDatacenter",
                    10,
                    0,
                    20348,
                    false,
                    "64-Bit"));
        }

        /// <summary>
        /// Verifies that Windows description preserves future product name.
        /// </summary>
        [TestMethod]
        public void FormatWindowsDescription_PreservesFutureProductName()
        {
            // Act and assert
            Assert.AreEqual(
                "Windows 12 Pro 64-Bit (Build 30000)",
                OperatingSystemDescriptionProvider.FormatWindowsDescription(
                    "Windows 12 Pro",
                    "Professional",
                    10,
                    0,
                    30000,
                    true,
                    "64-Bit"));
        }

        /// <summary>
        /// Verifies the neutral fallback description for Windows Server with an unknown product name.
        /// </summary>
        [TestMethod]
        public void FormatWindowsDescription_ServerFallbackWithoutProductName()
        {
            // Act and assert
            Assert.AreEqual(
                "Windows Server 10.0 64-Bit (Build 26100)",
                OperatingSystemDescriptionProvider.FormatWindowsDescription(
                    string.Empty,
                    string.Empty,
                    10,
                    0,
                    26100,
                    false,
                    "64-Bit"));
        }

        /// <summary>
        /// Verifies that Linux description uses distribution pretty name.
        /// </summary>
        /// <param name="osReleaseContent">The os release content used by the operation.</param>
        /// <param name="expected">The expected used by the operation.</param>
        [TestMethod]
        [DataRow(
            "PRETTY_NAME=\"Ubuntu 24.04.2 LTS\"\nNAME=Ubuntu\nVERSION_ID=\"24.04\"",
            "Ubuntu 24.04.2 LTS 64-Bit (Linux 6.8.0-generic)")]
        [DataRow(
            "PRETTY_NAME=\"openSUSE Leap 15.6\"\nNAME=\"openSUSE Leap\"\nVERSION_ID=\"15.6\"",
            "openSUSE Leap 15.6 64-Bit (Linux 6.8.0-generic)")]
        public void FormatLinuxDescription_UsesDistributionPrettyName(string osReleaseContent, string expected)
        {
            // Act and assert
            Assert.AreEqual(
                expected,
                OperatingSystemDescriptionProvider.FormatLinuxDescription(osReleaseContent, "64-Bit", "6.8.0-generic"));
        }

        /// <summary>
        /// Verifies that Linux description falls back to name and version.
        /// </summary>
        [TestMethod]
        public void FormatLinuxDescription_FallsBackToNameAndVersion()
        {
            // Act and assert
            Assert.AreEqual(
                "Test Linux 42 ARM64 (Linux)",
                OperatingSystemDescriptionProvider.FormatLinuxDescription(
                    "NAME=\"Test Linux\"\nVERSION_ID=42",
                    "ARM64",
                    string.Empty));
        }

        /// <summary>
        /// Verifies quoted os-release parsing and neutral Linux fallbacks.
        /// </summary>
        [TestMethod]
        public void LinuxDescriptionHandlesQuotedEscapedAndMalformedValues()
        {
            // Act and assert
            Assert.AreEqual(
                "Linux (Linux)",
                OperatingSystemDescriptionProvider.FormatLinuxDescription(
                    "\n# comment\nmalformed\n=value",
                    string.Empty,
                    string.Empty));
            Assert.AreEqual(
                "Test Linux Version 64-Bit (Linux 1.2)",
                OperatingSystemDescriptionProvider.FormatLinuxDescription(
                    "NAME='Test Linux'\nVERSION=\"Version\"\nIGNORED=value",
                    "64-Bit",
                    " 1.2 "));
            Assert.AreEqual(
                "Quoted \"Name\\Value 64-Bit (Linux)",
                OperatingSystemDescriptionProvider.FormatLinuxDescription(
                    "PRETTY_NAME=\"Quoted \\\"Name\\\\Value\"",
                    "64-Bit",
                    null));
        }

        /// <summary>
        /// Verifies Windows vendor normalization, edition fallback, and architecture de-duplication.
        /// </summary>
        [TestMethod]
        public void WindowsDescriptionNormalizesVendorEditionAndArchitecture()
        {
            // Act and assert
            Assert.AreEqual(
                "Windows 10 Pro 64-Bit",
                OperatingSystemDescriptionProvider.FormatWindowsDescription(
                    "Microsoft Windows 10 Pro 64-Bit",
                    string.Empty,
                    10,
                    0,
                    0,
                    true,
                    "64-Bit"));
            Assert.AreEqual(
                "Windows Professional ARM",
                OperatingSystemDescriptionProvider.FormatWindowsDescription(
                    null,
                    " Professional ",
                    0,
                    -1,
                    0,
                    true,
                    "ARM"));
        }

        /// <summary>
        /// Verifies private platform helpers for every architecture and ordered file fallback.
        /// </summary>
        [TestMethod]
        public void PlatformHelpersCoverArchitecturesAndFileFallbacks()
        {
            // Act and assert
            Assert.AreEqual("32-Bit"     , InvokePrivate("GetArchitectureDescription", Architecture.X86  )   );
            Assert.AreEqual("64-Bit"     , InvokePrivate("GetArchitectureDescription", Architecture.X64  )   );
            Assert.AreEqual("ARM"        , InvokePrivate("GetArchitectureDescription", Architecture.Arm  )   );
            Assert.AreEqual("ARM64"      , InvokePrivate("GetArchitectureDescription", Architecture.Arm64)   );
            Assert.AreEqual("Wasm"       , InvokePrivate("GetArchitectureDescription", (Architecture) 4  )   );
            Assert.AreEqual("ARM64"      , InvokePrivate("AppendArchitecture", string.Empty, " ARM64 ")      );
            Assert.AreEqual("Description", InvokePrivate("AppendArchitecture", " Description ", string.Empty));

            var directory = Path.Combine(Path.GetTempPath(), "os-description-tests", Guid.NewGuid().ToString("N"));
            var filePath  = Path.Combine(directory, "os-release");
            Directory.CreateDirectory(directory);
            File.WriteAllText(filePath, " value ");

            try
            {
                Assert.AreEqual(
                    "value",
                    InvokePrivate(
                        "ReadFirstAvailableFile",
                        (object)new[] { directory, Path.Combine(directory, "missing"), filePath }));
                Assert.AreEqual(
                    string.Empty,
                    InvokePrivate("ReadFirstAvailableFile", (object)Array.Empty<string>()));
            }
            finally
            {
                Directory.Delete(directory, true);
            }
        }

        #endregion

        #region Private

        private static object InvokePrivate(string methodName, params object[] arguments)
        {
            var method = typeof(OperatingSystemDescriptionProvider).GetMethod(
                methodName,
                BindingFlags.NonPublic | BindingFlags.Static)
                ?? throw new InvalidOperationException("Method was not found: " + methodName);

            return method.Invoke(null, arguments);
        }

        #endregion
    }
}
