// SPDX-License-Identifier: MPL-2.0

using BlackSharp.Core.Extensions;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using PlatformOperatingSystem = BlackSharp.Core.Platform.OperatingSystem;

namespace BlackSharp.HardwareMonitoring.ApplicationUpdates.Releases
{
    /// <summary>
    /// Provides the git hub release info implementation used by the hardware monitoring system.
    /// </summary>
    public sealed class GitHubReleaseInfo
    {
        #region Fields

        /// <summary>
        /// Stores the shared version regex state used across component instances.
        /// </summary>
        private static readonly Regex    s_versionRegex         = new(@"(?<!\d)(\d+(?:\.\d+){1,3})(?!\d)", RegexOptions.Compiled | RegexOptions.CultureInvariant);

        /// <summary>
        /// Stores the shared source asset name regex state used across component instances.
        /// </summary>
        private static readonly Regex    s_sourceAssetNameRegex = new(
            @"(^|[\s._-])(source|src|sourcecode|source-code)([\s._-]|$)",
            RegexOptions.Compiled | RegexOptions.CultureInvariant |
                RegexOptions.IgnoreCase);

        /// <summary>
        /// Stores the known package extensions entries used by this component.
        /// </summary>
        private static readonly string[] s_packageExtensions    =
        [
            ".7z",
            ".zip",
            ".rar",
            ".tar",
            ".tar.gz",
            ".tar.bz2",
            ".tar.xz",
            ".tar.zst",
            ".tar.lz",
            ".tgz",
            ".tbz2",
            ".txz",
            ".tzst",
            ".tlz",
            ".gz",
            ".bz2",
            ".xz",
            ".zst",
            ".lz",
            ".arc",
            ".arj",
        ];

        #endregion

        #region Properties

        /// <summary>
        /// Gets or sets the assets associated with this instance.
        /// </summary>
        public IReadOnlyList<GitHubReleaseAsset> Assets { get; init; } = Array.Empty<GitHubReleaseAsset>();

        /// <summary>
        /// Gets or sets the release notes.
        /// </summary>
        public string ReleaseNotes { get; init; } = string.Empty;

        /// <summary>
        /// Gets or sets the tag name.
        /// </summary>
        public string TagName { get; init; } = string.Empty;

        /// <summary>
        /// Gets or sets the version.
        /// </summary>
        public Version Version { get; init; } = new Version(0, 0, 0, 0);

        #endregion

        #region Public

        /// <summary>
        /// Processes select package asset for the git hub release info component.
        /// </summary>
        /// <param name="productToken">The product token used by the operation.</param>
        /// <returns>The value produced by select package asset.</returns>
        public GitHubReleaseAsset SelectPackageAsset(string productToken = null)
        {
            return SelectPackageAsset(GetCurrentOperatingSystemToken(), GetCurrentArchitectureToken(), productToken);
        }

        /// <summary>
        /// Processes select package asset for the git hub release info component.
        /// </summary>
        /// <param name="operatingSystemToken">The operating system token used by the operation.</param>
        /// <param name="architectureToken">The architecture token used by the operation.</param>
        /// <param name="productToken">The product token used by the operation.</param>
        /// <returns>The value produced by select package asset.</returns>
        public GitHubReleaseAsset SelectPackageAsset(
            string operatingSystemToken,
            string architectureToken,
            string productToken = null)
        {
            var candidates = Assets.Where(IsPackageAsset);

            if (!string.IsNullOrWhiteSpace(productToken))
            {
                candidates = candidates.Where(asset =>
                    StringExtensions.Contains(asset.Name, productToken, StringComparison.OrdinalIgnoreCase));
            }

            if (!string.IsNullOrWhiteSpace(operatingSystemToken))
            {
                candidates = candidates.Where(asset => !ContainsDifferentOperatingSystemToken(asset.Name, operatingSystemToken));
            }

            if (!string.IsNullOrWhiteSpace(architectureToken))
            {
                candidates = candidates.Where(asset => !ContainsDifferentArchitectureToken(asset.Name, architectureToken));
            }

            return candidates
                .OrderByDescending(asset => GetAssetScore(asset, operatingSystemToken, architectureToken))
                .ThenBy(asset => asset.Name, StringComparer.OrdinalIgnoreCase)
                .FirstOrDefault();
        }

        /// <summary>
        /// Processes select sha 3 checksum asset for the git hub release info component.
        /// </summary>
        /// <param name="packageAsset">The package asset used by the operation.</param>
        /// <returns>The value produced by select sha 3 checksum asset.</returns>
        public GitHubReleaseAsset SelectSha3ChecksumAsset(GitHubReleaseAsset packageAsset)
        {
            if (packageAsset == null)
            {
                throw new ArgumentNullException(nameof(packageAsset));
            }

            var packageName = packageAsset.Name ?? string.Empty;

            var exactNames = new[]
            {
                packageName + ".sha3-512",
                packageName + ".sha3",
                packageName + ".sha3sum",
            };

            return Assets.FirstOrDefault(asset => exactNames.Contains(asset.Name, StringComparer.OrdinalIgnoreCase))
                ?? Assets.FirstOrDefault(asset =>
                    string.Equals(asset.Name, "SHA3-512SUMS", StringComparison.OrdinalIgnoreCase)
                 || string.Equals(asset.Name, "SHA3SUMS", StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>
        /// Attempts to parse version tag.
        /// </summary>
        /// <param name="tagName">The tag name used by the operation.</param>
        /// <param name="version">When this method returns, contains the version result.</param>
        /// <returns><see langword="true"/> when the operation succeeds; otherwise, <see langword="false"/>.</returns>
        public static bool TryParseVersionTag(string tagName, out Version version)
        {
            version = null;

            // Accept conventional v-prefixed tags and strip prerelease/build suffixes before using
            // System.Version for the numeric comparison.
            if (string.IsNullOrWhiteSpace(tagName))
            {
                return false;
            }

            var normalized = tagName.Trim();

            if (normalized.StartsWith("v", StringComparison.OrdinalIgnoreCase))
            {
                normalized = normalized.Substring(1);
            }

            var suffixIndex = normalized.IndexOfAny(['-', '+']);

            if (suffixIndex >= 0)
            {
                normalized = normalized.Substring(0, suffixIndex);
            }

            if (Version.TryParse(normalized, out version))
            {
                return true;
            }

            var match = s_versionRegex.Match(tagName);

            return match.Success && Version.TryParse(match.Value, out version);
        }

        #endregion

        #region Private

        /// <summary>
        /// Retrieves current architecture token.
        /// </summary>
        /// <returns>The requested current architecture token.</returns>
        private static string GetCurrentArchitectureToken()
        {
            return RuntimeInformation.ProcessArchitecture switch
            {
                Architecture.X64   => "x64",
                Architecture.X86   => "x86",
                Architecture.Arm64 => "arm64",
                Architecture.Arm   => "arm",
                _                  => string.Empty,
            };
        }

        /// <summary>
        /// Retrieves current operating system token.
        /// </summary>
        /// <returns>The requested current operating system token.</returns>
        private static string GetCurrentOperatingSystemToken()
        {
            if (PlatformOperatingSystem.IsWindows())
            {
                return "win";
            }

            if (PlatformOperatingSystem.IsLinux())
            {
                return "linux";
            }

            return string.Empty;
        }

        /// <summary>
        /// Retrieves asset score.
        /// </summary>
        /// <param name="asset">The asset used by the operation.</param>
        /// <param name="operatingSystemToken">The operating system token used by the operation.</param>
        /// <param name="architectureToken">The architecture token used by the operation.</param>
        /// <returns>The requested asset score.</returns>
        private static int GetAssetScore(GitHubReleaseAsset asset, string operatingSystemToken, string architectureToken)
        {
            var name  = asset.Name ?? string.Empty;
            int score = 0;

            // Rank exact OS/architecture/package tokens above generic archives and penalize symbols or source bundles.
            if (!string.IsNullOrWhiteSpace(operatingSystemToken)
             && ContainsToken(name, operatingSystemToken))
            {
                score += 300;
            }

            if (!string.IsNullOrWhiteSpace(operatingSystemToken)
             && ContainsDifferentOperatingSystemToken(name, operatingSystemToken))
            {
                score -= 1000;
            }

            if (!string.IsNullOrWhiteSpace(architectureToken)
             && ContainsToken(name, architectureToken))
            {
                score += 150;
            }

            if (!string.IsNullOrWhiteSpace(architectureToken)
             && ContainsDifferentArchitectureToken(name, architectureToken))
            {
                score -= 750;
            }

            if (name.EndsWith(".7z", StringComparison.OrdinalIgnoreCase))
            {
                score += 30;
            }

            if (name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
            {
                score += 20;
            }

            if (StringExtensions.Contains(name, "debug"  , StringComparison.OrdinalIgnoreCase)
             || StringExtensions.Contains(name, "symbols", StringComparison.OrdinalIgnoreCase)
             || StringExtensions.Contains(name, "pdb"    , StringComparison.OrdinalIgnoreCase))
            {
                score -= 500;
            }

            return score;
        }

        /// <summary>
        /// Determines whether different architecture token.
        /// </summary>
        /// <param name="name">The human-readable name associated with the target object.</param>
        /// <param name="expectedToken">The expected token used by the operation.</param>
        /// <returns>
        /// <see langword="true"/> when the requested condition is satisfied; otherwise, <see langword="false"/>.
        /// </returns>
        private static bool ContainsDifferentArchitectureToken(string name, string expectedToken)
        {
            string[] architectureTokens = ["x64", "x86", "arm64", "arm"];

            return architectureTokens.Any(token =>
                !string.Equals(token, expectedToken, StringComparison.OrdinalIgnoreCase)
             && ContainsToken(name, token));
        }

        /// <summary>
        /// Determines whether different operating system token.
        /// </summary>
        /// <param name="name">The human-readable name associated with the target object.</param>
        /// <param name="expectedToken">The expected token used by the operation.</param>
        /// <returns>
        /// <see langword="true"/> when the requested condition is satisfied; otherwise, <see langword="false"/>.
        /// </returns>
        private static bool ContainsDifferentOperatingSystemToken(string name, string expectedToken)
        {
            string[] operatingSystemTokens = ["win", "windows", "linux"];

            return operatingSystemTokens.Any(token =>
                !IsEquivalentOperatingSystemToken(token, expectedToken)
             && ContainsToken(name, token));
        }

        /// <summary>
        /// Determines whether token.
        /// </summary>
        /// <param name="value">The value to use for contains token.</param>
        /// <param name="token">The token used by the operation.</param>
        /// <returns>
        /// <see langword="true"/> when the requested condition is satisfied; otherwise, <see langword="false"/>.
        /// </returns>
        private static bool ContainsToken(string value, string token)
        {
            return Regex.IsMatch(
                value ?? string.Empty,
                $@"(^|[\s._-]){Regex.Escape(token)}([\s._-]|$)",
                RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);
        }

        /// <summary>
        /// Determines whether equivalent operating system token.
        /// </summary>
        /// <param name="token">The token used by the operation.</param>
        /// <param name="expectedToken">The expected token used by the operation.</param>
        /// <returns>
        /// <see langword="true"/> when the requested condition is satisfied; otherwise, <see langword="false"/>.
        /// </returns>
        private static bool IsEquivalentOperatingSystemToken(string token, string expectedToken)
        {
            if (string.Equals(token, expectedToken, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            return string.Equals(expectedToken, "win", StringComparison.OrdinalIgnoreCase)
                && string.Equals(token, "windows", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// Determines whether package asset.
        /// </summary>
        /// <param name="asset">The asset used by the operation.</param>
        /// <returns>
        /// <see langword="true"/> when the requested condition is satisfied; otherwise, <see langword="false"/>.
        /// </returns>
        private static bool IsPackageAsset(GitHubReleaseAsset asset)
        {
            return !string.IsNullOrWhiteSpace(asset.DownloadUrl)
                && !IsSourceAssetName(asset.Name)
                && s_packageExtensions.Any(extension => asset.Name.EndsWith(extension, StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>
        /// Determines whether source asset name.
        /// </summary>
        /// <param name="name">The human-readable name associated with the target object.</param>
        /// <returns>
        /// <see langword="true"/> when the requested condition is satisfied; otherwise, <see langword="false"/>.
        /// </returns>
        private static bool IsSourceAssetName(string name)
        {
            return !string.IsNullOrWhiteSpace(name)
                && s_sourceAssetNameRegex.IsMatch(Path.GetFileNameWithoutExtension(name));
        }

        #endregion
    }
}
