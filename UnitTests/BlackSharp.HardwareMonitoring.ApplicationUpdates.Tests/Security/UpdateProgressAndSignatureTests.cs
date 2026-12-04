// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitoring.ApplicationUpdates.Progress;
using BlackSharp.HardwareMonitoring.ApplicationUpdates.Security;

namespace BlackSharp.HardwareMonitoring.ApplicationUpdates.Tests.Security
{
    /// <summary>
    /// Verifies the behavior of update progress and signature.
    /// </summary>
    [TestClass]
    public sealed class UpdateProgressAndSignatureTests
    {
        #region Public

        /// <summary>
        /// Verifies that with percent clamps progress into display range.
        /// </summary>
        [TestMethod]
        public void WithPercent_ClampsProgressIntoDisplayRange()
        {
            // Act and assert
            Assert.AreEqual(0.0  , UpdateProgress.WithPercent(UpdateProgressKind.Downloading, "low", -5).Percent  );
            Assert.AreEqual(42.5 , UpdateProgress.WithPercent(UpdateProgressKind.Downloading, "mid", 42.5).Percent);
            Assert.AreEqual(100.0, UpdateProgress.WithPercent(UpdateProgressKind.Downloading, "high", 120).Percent);

            Assert.IsNull(UpdateProgress.Indeterminate(UpdateProgressKind.Extracting, "working").Percent);
        }

        /// <summary>
        /// Verifies that normalize thumbprint removes common separators.
        /// </summary>
        [TestMethod]
        public void NormalizeThumbprint_RemovesCommonSeparators()
        {
            // Act and assert
            Assert.AreEqual("AABBCCDDEE", AuthenticodeVerifier.NormalizeThumbprint("aa bb:cc dd ee"));
            Assert.AreEqual(string.Empty, AuthenticodeVerifier.NormalizeThumbprint(null)            );
        }

        /// <summary>
        /// Verifies that binary signature verifier skips disabled verification.
        /// </summary>
        [TestMethod]
        public void BinarySignatureVerifierSkipsDisabledVerification()
        {
            // Arrange
            var verifier = new BinarySignatureVerifier();

            // Act and assert
            verifier.VerifyDirectory(
                Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N")),
                new SignatureVerificationOptions());
        }

        /// <summary>
        /// Verifies signature-verification completion for an empty enabled directory.
        /// </summary>
        [TestMethod]
        public void BinarySignatureVerifier_EmptyDirectoryCompletes()
        {
            // Act
            var directory = Path.Combine(
                Path.GetTempPath(),
                "BlackSharp.HardwareMonitoring.ApplicationUpdates.Tests",
                Guid.NewGuid().ToString("N"));
            var progress = new ProgressRecorder();

            // Assert
            try
            {
                Directory.CreateDirectory(directory);

                File.WriteAllText(Path.Combine(directory, "notes.txt"), "not a binary");

                new BinarySignatureVerifier().VerifyDirectory(
                    directory,
                    new SignatureVerificationOptions
                    {
                        Enabled            = true,
                        TrustedThumbprints = new[] { "aa bb" },
                    },
                    progress);

                var last = progress.Values.Single();

                Assert.AreEqual(UpdateProgressKind.Verifying, last.Kind);
                Assert.AreEqual(100.0, last.Percent.GetValueOrDefault(), 0.0001);
            }
            finally
            {
                if (Directory.Exists(directory))
                {
                    Directory.Delete(directory, true);
                }
            }
        }

        #endregion

        #region Nested Types

        /// <summary>
        /// Provides the progress recorder implementation used by the hardware monitoring system.
        /// </summary>
        sealed class ProgressRecorder : IProgress<UpdateProgress>
        {
            #region Properties

            /// <summary>
            /// Gets the values associated with this instance.
            /// </summary>
            public List<UpdateProgress> Values { get; } = new List<UpdateProgress>();

            #endregion

            #region Public

            /// <summary>
            /// Verifies that report.
            /// </summary>
            /// <param name="value">The value to use for report.</param>
            public void Report(UpdateProgress value)
            {
                Values.Add(value);
            }

            #endregion
        }

        #endregion
    }
}
