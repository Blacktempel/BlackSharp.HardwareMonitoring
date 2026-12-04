// SPDX-License-Identifier: MPL-2.0

using BlackSharp.Core.Extensions;
using BlackSharp.Core.Interop.Windows.Native;
using BlackSharp.Core.Interop.Windows.Structures;
using Microsoft.Win32;
using System.Runtime.InteropServices;
using PlatformOperatingSystem = BlackSharp.Core.Platform.OperatingSystem;

#pragma warning disable CA1416 // This call site is reachable on all platforms.

namespace BlackSharp.HardwareMonitoring.Service.Hosting
{
    /// <summary>
    /// Provides operating system description services to the hardware monitoring pipeline.
    /// </summary>
    internal static class OperatingSystemDescriptionProvider
    {
        #region Fields

        /// <summary>
        /// Defines the fixed Windows product type workstation value used by this component.
        /// </summary>
        private const byte WindowsProductTypeWorkstation = 1;

        /// <summary>
        /// Defines the fixed Windows current version registry path value used by this component.
        /// </summary>
        private const string WindowsCurrentVersionRegistryPath = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion";

        /// <summary>
        /// Stores the shared description state used across component instances.
        /// </summary>
        private static readonly string s_description = CreateDescription();

        #endregion

        #region Public

        /// <summary>
        /// Retrieves description.
        /// </summary>
        /// <returns>The requested description.</returns>
        public static string GetDescription()
        {
            return s_description;
        }

        #endregion

        #region Internal

        /// <summary>
        /// Formats Linux description.
        /// </summary>
        /// <param name="osReleaseContent">The os release content used by the operation.</param>
        /// <param name="architecture">The architecture used by the operation.</param>
        /// <param name="kernelVersion">The kernel version used by the operation.</param>
        /// <returns>The formatted Linux description text.</returns>
        internal static string FormatLinuxDescription(string osReleaseContent, string architecture, string kernelVersion)
        {
            var values = ParseOsRelease(osReleaseContent);

            values.TryGetValue("PRETTY_NAME", out var distribution);

            // PRETTY_NAME is the distribution-supplied display text. Fall back to NAME plus the best available version
            // field when minimal os-release files omit it.
            if (string.IsNullOrWhiteSpace(distribution))
            {
                values.TryGetValue("NAME", out var name);
                values.TryGetValue("VERSION", out var version);

                if (string.IsNullOrWhiteSpace(version))
                {
                    values.TryGetValue("VERSION_ID", out version);
                }

                distribution = string.Join(
                    " ",
                    new[] { name, version }.Where(value => !string.IsNullOrWhiteSpace(value)));
            }

            if (string.IsNullOrWhiteSpace(distribution))
            {
                distribution = "Linux";
            }

            var description = AppendArchitecture(distribution, architecture);
            var linuxVersion = string.IsNullOrWhiteSpace(kernelVersion)
                ? "Linux"
                : $"Linux {kernelVersion.Trim()}";

            return $"{description} ({linuxVersion})";
        }

        /// <summary>
        /// Formats Windows description.
        /// </summary>
        /// <param name="productName">The product name used by the operation.</param>
        /// <param name="editionID">The edition identifier.</param>
        /// <param name="majorVersion">The major version used by the operation.</param>
        /// <param name="minorVersion">The minor version used by the operation.</param>
        /// <param name="buildNumber">The build number used by the operation.</param>
        /// <param name="isWorkstation">The is workstation used by the operation.</param>
        /// <param name="architecture">The architecture used by the operation.</param>
        /// <returns>The formatted Windows description text.</returns>
        internal static string FormatWindowsDescription(
            string productName,
            string editionID,
            int majorVersion,
            int minorVersion,
            int buildNumber,
            bool isWorkstation,
            string architecture)
        {
            var description = productName?.Trim() ?? string.Empty;

            // Remove redundant vendor text, then append workstation/server and architecture details only when absent.
            if (description.StartsWith("Microsoft ", StringComparison.OrdinalIgnoreCase))
            {
                description = description.Substring("Microsoft ".Length);
            }

            if (isWorkstation
             && majorVersion == 10
             && minorVersion == 0
             && buildNumber >= 22000
             && description.StartsWith("Windows 10", StringComparison.OrdinalIgnoreCase))
            {
                description = $"Windows 11{description.Substring("Windows 10".Length)}";
            }

            if (string.IsNullOrWhiteSpace(description))
            {
                var version = majorVersion > 0
                    ? $" {majorVersion}.{Math.Max(0, minorVersion)}"
                    : string.Empty;
                var edition = editionID?.Trim() ?? string.Empty;

                description = isWorkstation
                    ? $"Windows{version}"
                    : $"Windows Server{version}";

                if (!string.IsNullOrWhiteSpace(edition))
                {
                    description += $" {edition}";
                }
            }

            description = AppendArchitecture(description, architecture);

            return buildNumber > 0
                ? $"{description} (Build {buildNumber})"
                : description;
        }

        #endregion

        #region Private

        /// <summary>
        /// Determines whether the current platform is Windows while exposing the result as a platform guard to code
        /// analysis.
        /// </summary>
        /// <returns><see langword="true"/> when the current platform is Windows; otherwise, <see langword="false"/>.</returns>
        private static string CreateDescription()
        {
            try
            {
                if (PlatformOperatingSystem.IsWindows())
                {
                    return GetWindowsDescription();
                }

                if (PlatformOperatingSystem.IsLinux())
                {
                    return GetLinuxDescription();
                }
            }
            catch
            {
            }

            return AppendArchitecture(
                RuntimeInformation.OSDescription,
                GetArchitectureDescription(RuntimeInformation.OSArchitecture));
        }

        /// <summary>
        /// Processes append architecture for the operating system description component.
        /// </summary>
        /// <param name="description">The description used by the operation.</param>
        /// <param name="architecture">The architecture used by the operation.</param>
        /// <returns>The value produced by append architecture.</returns>
        private static string AppendArchitecture(string description, string architecture)
        {
            description  = description?.Trim()  ?? string.Empty;
            architecture = architecture?.Trim() ?? string.Empty;

            if (string.IsNullOrWhiteSpace(description))
            {
                return architecture;
            }

            if (string.IsNullOrWhiteSpace(architecture)
             || description.Contains(architecture, StringComparison.OrdinalIgnoreCase))
            {
                return description;
            }

            return $"{description} {architecture}";
        }

        /// <summary>
        /// Retrieves architecture description.
        /// </summary>
        /// <param name="architecture">The architecture used by the operation.</param>
        /// <returns>The requested architecture description.</returns>
        private static string GetArchitectureDescription(Architecture architecture)
        {
            if ((int) architecture == 4)
            {
                return "Wasm";
            }

            return architecture switch
            {
                Architecture.X64   => "64-Bit",
                Architecture.X86   => "32-Bit",
                Architecture.Arm64 => "ARM64",
                Architecture.Arm   => "ARM",
                _                  => architecture.ToString(),
            };
        }

        /// <summary>
        /// Retrieves Linux description.
        /// </summary>
        /// <returns>The requested Linux description.</returns>
        private static string GetLinuxDescription()
        {
            var osReleaseContent = ReadFirstAvailableFile("/etc/os-release", "/usr/lib/os-release");
            var kernelVersion = ReadFirstAvailableFile("/proc/sys/kernel/osrelease").Trim();

            return FormatLinuxDescription(
                osReleaseContent,
                GetArchitectureDescription(RuntimeInformation.OSArchitecture),
                kernelVersion);
        }

        /// <summary>
        /// Retrieves Windows description.
        /// </summary>
        /// <returns>The requested Windows description.</returns>
        private static string GetWindowsDescription()
        {
            // Environment.OSVersion can be compatibility-shimmed. RtlGetVersion is preferred for
            // the actual kernel build, with registry product metadata used for the friendly name.
            string productName      = null;
            string editionID        = null;
            string installationType = null;
            var environmentVersion  = Environment.OSVersion.Version;
            var majorVersion        = environmentVersion.Major;
            var minorVersion        = environmentVersion.Minor;
            var buildNumber         = environmentVersion.Build;
            bool? isWorkstation     = null;
            try
            {
                var versionInfo = new OsVersionInfoEx
                {
                    OsVersionInfoSize = Marshal.SizeOf<OsVersionInfoEx>(),
                };

                if (NTDLL.RtlGetVersion(ref versionInfo) == 0)
                {
                    majorVersion  = versionInfo.MajorVersion;
                    minorVersion  = versionInfo.MinorVersion;
                    buildNumber   = versionInfo.BuildNumber;
                    isWorkstation = versionInfo.ProductType == WindowsProductTypeWorkstation;
                }
            }
            catch
            {
            }

            try
            {
                using var key = Registry.LocalMachine.OpenSubKey(WindowsCurrentVersionRegistryPath);

                productName      = key?.GetValue("ProductName"     )?.ToString();
                editionID        = key?.GetValue("EditionID"       )?.ToString();
                installationType = key?.GetValue("InstallationType")?.ToString();

                if (int.TryParse(key?.GetValue("CurrentBuildNumber")?.ToString(), out var registryBuildNumber))
                {
                    buildNumber = registryBuildNumber;
                }
            }
            catch
            {
            }

            var installationIsServer = installationType?.StartsWith("Server", StringComparison.OrdinalIgnoreCase) == true;
            var productIsServer      = StringExtensions.Contains(productName, "Server", StringComparison.OrdinalIgnoreCase);

            isWorkstation ??= !installationIsServer && !productIsServer;

            return FormatWindowsDescription(
                productName,
                editionID,
                majorVersion,
                minorVersion,
                buildNumber,
                isWorkstation.Value,
                GetArchitectureDescription(RuntimeInformation.OSArchitecture));
        }

        /// <summary>
        /// Parses os release.
        /// </summary>
        /// <param name="content">The content used by the operation.</param>
        /// <returns>The parsed os release value.</returns>
        private static Dictionary<string, string> ParseOsRelease(string content)
        {
            var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

            // Parse shell-style key/value lines without executing expansions; quoted values are unescaped by the dedicated helper.
            foreach (var line in (content ?? string.Empty).Split('\n'))
            {
                var trimmedLine = line.Trim();

                if (trimmedLine.Length == 0 || trimmedLine[0] == '#')
                {
                    continue;
                }

                var separatorIndex = trimmedLine.IndexOf('=');

                if (separatorIndex <= 0)
                {
                    continue;
                }

                var key   = trimmedLine.Substring(0, separatorIndex).Trim();
                var value = trimmedLine.Substring(separatorIndex + 1).Trim();

                if (value.Length >= 2
                 && ((value[0] == '"'  && value[value.Length - 1] == '"')
                  || (value[0] == '\'' && value[value.Length - 1] == '\'')))
                {
                    var quote = value[0];
                    value = value.Substring(1, value.Length - 2);

                    if (quote == '"')
                    {
                        value = value
                            .Replace("\\\"", "\"")
                            .Replace("\\\\", "\\");
                    }
                }

                values[key] = value;
            }

            return values;
        }

        /// <summary>
        /// Reads first available file from the underlying device or platform.
        /// </summary>
        /// <param name="paths">The paths used by the operation.</param>
        /// <returns>The first available file value read from the underlying device or platform.</returns>
        private static string ReadFirstAvailableFile(params string[] paths)
        {
            // Paths are ordered by platform preference. Inaccessible optional files are skipped so later fallbacks can
            // still describe the operating system.
            foreach (var path in paths)
            {
                try
                {
                    if (File.Exists(path))
                    {
                        return File.ReadAllText(path).Trim();
                    }
                }
                catch
                {
                }
            }

            return string.Empty;
        }

        #endregion
    }
}

#pragma warning restore CA1416
