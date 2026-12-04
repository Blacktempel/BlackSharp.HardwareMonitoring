// SPDX-License-Identifier: MPL-2.0

using BlackSharp.Core.Extensions;
using BlackSharp.HardwareMonitoring.ApplicationUpdates.Progress;

namespace BlackSharp.HardwareMonitoring.ApplicationUpdates.Security
{
    /// <summary>
    /// Provides the binary signature verifier implementation used by the hardware monitoring system.
    /// </summary>
    public sealed class BinarySignatureVerifier
    {
        #region Fields

        /// <summary>
        /// Stores the known binary extensions entries used by this component.
        /// </summary>
        private static readonly HashSet<string> s_binaryExtensions = new(StringComparer.OrdinalIgnoreCase)
        {
            ".dll",
            ".exe",
            ".msi",
            ".sys",
        };

        #endregion

        #region Public

        /// <summary>
        /// Processes verify directory for the binary signature verifier component.
        /// </summary>
        /// <param name="directory">The directory used by the operation.</param>
        /// <param name="options">The options that control the operation.</param>
        /// <param name="progress">The progress used by the operation.</param>
        /// <param name="cancellationToken">A token that signals when the operation should be canceled.</param>
        /// <exception cref="InvalidOperationException">
        /// Thrown when the object is not in a state that permits this operation.
        /// </exception>
        public void VerifyDirectory(
            string directory,
            SignatureVerificationOptions options,
            IProgress<UpdateProgress> progress = null,
            CancellationToken cancellationToken = default)
        {
            // Verify every payload file and retain all failures; stopping at the first invalid signature would hide the rest of a damaged package.
            if (options?.Enabled != true)
            {
                return;
            }

            var binaryFiles = Directory
                .EnumerateFiles(directory, "*", SearchOption.AllDirectories)
                .Where(IsBinaryFile)
                .OrderBy(file => file, StringComparer.OrdinalIgnoreCase)
                .ToArray();

            var trustedThumbprints = new HashSet<string>(
                options.TrustedThumbprints
                    .Where(thumbprint => !string.IsNullOrWhiteSpace(thumbprint))
                    .Select(AuthenticodeVerifier.NormalizeThumbprint),
                StringComparer.OrdinalIgnoreCase);

            // Verify every packaged binary against the configured Authenticode signer set.
            for (int index = 0; index < binaryFiles.Length; ++index)
            {
                cancellationToken.ThrowIfCancellationRequested();

                var file = binaryFiles[index];

                progress?.Report(
                    UpdateProgress.WithPercent(
                        UpdateProgressKind.Verifying,
                        $"Verifying signature: {Path.GetFileName(file)}",
                        binaryFiles.Length == 0
                            ? 100.0
                            : (double)index / binaryFiles.Length * 100.0));

                var result = AuthenticodeVerifier.VerifyFile(file);

                if (trustedThumbprints.Count > 0
                 && !trustedThumbprints.Contains(result.Thumbprint))
                {
                    throw new InvalidOperationException(
                        $"Signature thumbprint is not trusted for '{file}'.");
                }

            if (!string.IsNullOrWhiteSpace(options.TrustedPublisherSubject)
             && !StringExtensions.Contains(
                    result.Subject,
                    options.TrustedPublisherSubject,
                    StringComparison.OrdinalIgnoreCase))
                {
                    throw new InvalidOperationException(
                        $"Signature publisher is not trusted for '{file}'.");
                }
            }

            progress?.Report(UpdateProgress.WithPercent(UpdateProgressKind.Verifying, "Signature verification completed.", 100.0));
        }

        #endregion

        #region Private

        /// <summary>
        /// Determines whether binary file.
        /// </summary>
        /// <param name="file">The file used by the operation.</param>
        /// <returns>
        /// <see langword="true"/> when the requested condition is satisfied; otherwise, <see langword="false"/>.
        /// </returns>
        private static bool IsBinaryFile(string file)
        {
            return s_binaryExtensions.Contains(Path.GetExtension(file));
        }

        #endregion
    }
}
