// SPDX-License-Identifier: MPL-2.0

namespace BlackSharp.HardwareMonitoring.ApplicationUpdates.Releases
{
    /// <summary>
    /// Represents update check result data.
    /// </summary>
    /// <param name="IsUpdateAvailable">The is update available used by the operation.</param>
    /// <param name="CurrentVersion">The current version used by the operation.</param>
    /// <param name="LatestVersion">The latest version used by the operation.</param>
    /// <param name="ReleaseNotes">The release notes used by the operation.</param>
    /// <param name="Asset">The asset used by the operation.</param>
    public sealed record UpdateCheckResult(
        bool IsUpdateAvailable,
        Version CurrentVersion,
        Version LatestVersion,
        string ReleaseNotes,
        GitHubReleaseAsset Asset);
}
