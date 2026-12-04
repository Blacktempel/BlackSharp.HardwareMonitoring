// SPDX-License-Identifier: MPL-2.0

namespace BlackSharp.HardwareMonitoring.ApplicationUpdates.Security
{
    /// <summary>
    /// Represents authenticode verification result data.
    /// </summary>
    /// <param name="FilePath">The file path used by the operation.</param>
    /// <param name="Subject">The subject used by the operation.</param>
    /// <param name="Thumbprint">The thumbprint used by the operation.</param>
    public sealed record AuthenticodeVerificationResult(string FilePath, string Subject, string Thumbprint);
}
