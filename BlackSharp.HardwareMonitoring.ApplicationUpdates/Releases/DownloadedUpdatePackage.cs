// SPDX-License-Identifier: MPL-2.0

namespace BlackSharp.HardwareMonitoring.ApplicationUpdates.Releases
{
    /// <summary>
    /// Represents downloaded update package data.
    /// </summary>
    /// <param name="FilePath">The file path used by the operation.</param>
    /// <param name="ChecksumFilePath">The checksum file path used by the operation.</param>
    /// <param name="Release">The release used by the operation.</param>
    /// <param name="Asset">The asset used by the operation.</param>
    public sealed record DownloadedUpdatePackage(
        string FilePath,
        string ChecksumFilePath,
        GitHubReleaseInfo Release,
        GitHubReleaseAsset Asset);
}
