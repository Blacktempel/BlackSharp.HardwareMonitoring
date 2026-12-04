// SPDX-License-Identifier: MPL-2.0

using BlackSharp.Core.Interop.Windows.Native;
using BlackSharp.Core.Interop.Windows.Structures;
using System.Runtime.InteropServices;
using System.Security.Cryptography.X509Certificates;
using PlatformOperatingSystem = BlackSharp.Core.Platform.OperatingSystem;
using Win32ErrorCodes = BlackSharp.Core.Interop.Windows.Win32ErrorCodes;

namespace BlackSharp.HardwareMonitoring.ApplicationUpdates.Security
{
    /// <summary>
    /// Provides the authenticode verifier implementation used by the hardware monitoring system.
    /// </summary>
    public static class AuthenticodeVerifier
    {
        #region Fields

        /// <summary>
        /// Stores the shared win trust action generic verify V 2 state used across component instances.
        /// </summary>
        private static readonly Guid s_winTrustActionGenericVerifyV2 =
            new("00AAC56B-CD44-11d0-8CC2-00C04FC295EE");

        /// <summary>
        /// Defines the fixed WTD CHOICE FILE value used by this component.
        /// </summary>
        private const uint WTD_CHOICE_FILE        = 1;

        /// <summary>
        /// Defines the fixed WTD REVOKE WHOLECHAIN value used by this component.
        /// </summary>
        private const uint WTD_REVOKE_WHOLECHAIN  = 1;

        /// <summary>
        /// Defines the fixed WTD STATEACTION CLOSE value used by this component.
        /// </summary>
        private const uint WTD_STATEACTION_CLOSE  = 2;

        /// <summary>
        /// Defines the fixed WTD STATEACTION VERIFY value used by this component.
        /// </summary>
        private const uint WTD_STATEACTION_VERIFY = 1;

        /// <summary>
        /// Defines the fixed WTD UI NONE value used by this component.
        /// </summary>
        private const uint WTD_UI_NONE            = 2;

        #endregion

        #region Public

        /// <summary>
        /// Processes verify file for the authenticode verifier component.
        /// </summary>
        /// <param name="filePath">The file path used by the operation.</param>
        /// <returns>The value produced by verify file.</returns>
        /// <exception cref="PlatformNotSupportedException">Thrown when the operation cannot be completed.</exception>
        public static AuthenticodeVerificationResult VerifyFile(string filePath)
        {
            if (!PlatformOperatingSystem.IsWindows())
            {
                throw new PlatformNotSupportedException("Authenticode verification is only available on Windows.");
            }

            VerifyWinTrust(filePath);

            // CreateFromSignedFile is the platform API for extracting an embedded Authenticode certificate; the
            // certificate loaders accept certificate files instead of signed binaries.
#pragma warning disable SYSLIB0057
            using X509Certificate certificate = X509Certificate.CreateFromSignedFile(filePath);
#pragma warning restore SYSLIB0057

            using var certificate2 = new X509Certificate2(certificate);

            return new AuthenticodeVerificationResult(
                filePath,
                certificate2.Subject,
                NormalizeThumbprint(certificate2.Thumbprint));
        }

        /// <summary>
        /// Normalizes thumbprint.
        /// </summary>
        /// <param name="thumbprint">The thumbprint used by the operation.</param>
        /// <returns>The normalized thumbprint value.</returns>
        public static string NormalizeThumbprint(string thumbprint)
        {
            return string.IsNullOrWhiteSpace(thumbprint)
                 ? string.Empty
                 : thumbprint.Replace(" ", string.Empty)
                    .Replace(":", string.Empty)
                    .ToUpperInvariant();
        }

        #endregion

        #region Private

        /// <summary>
        /// Processes verify win trust for the authenticode verifier component.
        /// </summary>
        /// <param name="filePath">The file path used by the operation.</param>
        /// <exception cref="InvalidOperationException">
        /// Thrown when the object is not in a state that permits this operation.
        /// </exception>
        private static void VerifyWinTrust(string filePath)
        {
            var fileInfo = new WinTrustFileInfo
            {
                Size     = (uint)Marshal.SizeOf<WinTrustFileInfo>(),
                FilePath = filePath,
            };

            var fileInfoPointer = Marshal.AllocHGlobal(Marshal.SizeOf<WinTrustFileInfo>());

            try
            {
                // WinTrust consumes a native WINTRUST_FILE_INFO pointer nested inside WINTRUST_DATA.
                Marshal.StructureToPtr(fileInfo, fileInfoPointer, false);

                var trustData = new WinTrustData
                {
                    Size             = (uint)Marshal.SizeOf<WinTrustData>(),
                    UiChoice         = WTD_UI_NONE,
                    RevocationChecks = WTD_REVOKE_WHOLECHAIN,
                    UnionChoice      = WTD_CHOICE_FILE,
                    File             = fileInfoPointer,
                    StateAction      = WTD_STATEACTION_VERIFY,
                };

                var action = s_winTrustActionGenericVerifyV2;
                var result = WinTrust.WinVerifyTrust(IntPtr.Zero, ref action, ref trustData);

                // Every VERIFY state must be closed, including failed verification, to release provider resources.
                trustData.StateAction = WTD_STATEACTION_CLOSE;

                _ = WinTrust.WinVerifyTrust(IntPtr.Zero, ref action, ref trustData);

                if (result != Win32ErrorCodes.Success)
                {
                    throw new InvalidOperationException(
                        $"Authenticode verification failed for '{filePath}' (0x{result:X8}).");
                }
            }
            finally
            {
                Marshal.DestroyStructure<WinTrustFileInfo>(fileInfoPointer);

                Marshal.FreeHGlobal(fileInfoPointer);
            }
        }

        #endregion
    }
}
