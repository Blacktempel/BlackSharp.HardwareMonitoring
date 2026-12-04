// SPDX-License-Identifier: MPL-2.0

namespace BlackSharp.HardwareMonitoring.ApplicationUpdates.Releases
{
    /// <summary>
    /// Represents git hub release asset data.
    /// </summary>
    /// <param name="Name">The name used by the operation.</param>
    /// <param name="DownloadUrl">The download url used by the operation.</param>
    /// <param name="Size">The size used by the operation.</param>
    public sealed record GitHubReleaseAsset(string Name, string DownloadUrl, long? Size);
}
