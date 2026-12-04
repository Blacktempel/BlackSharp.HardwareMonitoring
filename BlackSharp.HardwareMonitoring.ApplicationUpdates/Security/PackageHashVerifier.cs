// SPDX-License-Identifier: MPL-2.0

using BlackSharp.Core.Extensions;
using BlackSharpSha3_512 = BlackSharp.Core.Security.Cryptography.SHA3_512;

namespace BlackSharp.HardwareMonitoring.ApplicationUpdates.Security
{
    /// <summary>
    /// Provides the package hash verifier implementation used by the hardware monitoring system.
    /// </summary>
    public sealed class PackageHashVerifier
    {
        #region Public

        /// <summary>
        /// Processes verify for the package hash verifier component.
        /// </summary>
        /// <param name="packagePath">The package path used by the operation.</param>
        /// <param name="expectedHashText">The expected hash text used by the operation.</param>
        /// <exception cref="FileNotFoundException">Thrown when the operation cannot be completed.</exception>
        /// <exception cref="InvalidDataException">Thrown when the operation cannot be completed.</exception>
        public void Verify(string packagePath, string expectedHashText)
        {
            if (string.IsNullOrWhiteSpace(packagePath) || !File.Exists(packagePath))
            {
                throw new FileNotFoundException("The update package was not found.", packagePath);
            }

            var expectedHash = ParseHash(expectedHashText, Path.GetFileName(packagePath));
            byte[] actualHash;

            using (FileStream stream = File.OpenRead(packagePath))
            using (var hashAlgorithm = new BlackSharpSha3_512())
            {
                actualHash = hashAlgorithm.ComputeHash(stream);
            }

            if (!FixedTimeEquals(actualHash, expectedHash))
            {
                throw new InvalidDataException("The update package hash does not match its release metadata.");
            }
        }

        /// <summary>
        /// Processes verify file for the package hash verifier component.
        /// </summary>
        /// <param name="packagePath">The package path used by the operation.</param>
        /// <param name="checksumFilePath">The checksum file path used by the operation.</param>
        /// <exception cref="FileNotFoundException">Thrown when the operation cannot be completed.</exception>
        public void VerifyFile(string packagePath, string checksumFilePath)
        {
            if (string.IsNullOrWhiteSpace(checksumFilePath) || !File.Exists(checksumFilePath))
            {
                throw new FileNotFoundException("The checksum file was not found.", checksumFilePath);
            }

            Verify(packagePath, File.ReadAllText(checksumFilePath));
        }

        #endregion

        #region Private

        /// <summary>
        /// Parses hash.
        /// </summary>
        /// <param name="hashText">The hash text used by the operation.</param>
        /// <param name="packageFileName">The package file name used by the operation.</param>
        /// <returns>The parsed hash entries.</returns>
        /// <exception cref="FormatException">Thrown when the operation cannot be completed.</exception>
        /// <exception cref="InvalidDataException">Thrown when the operation cannot be completed.</exception>
        private static byte[] ParseHash(string hashText, string packageFileName)
        {
            var lines = (hashText ?? string.Empty)
                .Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries)
                .Select(line => line.Trim())
                .Where(line => line.Length > 0)
                .ToArray();

            var matchingLine = lines.FirstOrDefault(line =>
                StringExtensions.Contains(line, packageFileName, StringComparison.OrdinalIgnoreCase));

            var value = (matchingLine ?? lines.FirstOrDefault() ?? string.Empty)
                .Split((char[])null, StringSplitOptions.RemoveEmptyEntries)
                .FirstOrDefault()
                ?? string.Empty;

            if (value.Length != BlackSharpSha3_512.KeccakLaneSizeInBits * 2
             || value.Any(character => !Uri.IsHexDigit(character)))
            {
                throw new InvalidDataException("The release checksum is invalid.");
            }

            var hash = new byte[BlackSharpSha3_512.KeccakLaneSizeInBits];

            for (int index = 0; index < hash.Length; ++index)
            {
                hash[index] = Convert.ToByte(value.Substring(index * 2, 2), 16);
            }

            return hash;
        }

        /// <summary>
        /// Compares two byte arrays in constant time with respect to their contents.
        /// </summary>
        /// <param name="left">The left operand.</param>
        /// <param name="right">The right operand.</param>
        /// <returns><see langword="true"/> when the arrays contain identical bytes; otherwise, <see langword="false"/>.</returns>
        private static bool FixedTimeEquals(byte[] left, byte[] right)
        {
            if (left.Length != right.Length)
            {
                return false;
            }

            int difference = 0;

            for (int index = 0; index < left.Length; ++index)
            {
                difference |= left[index] ^ right[index];
            }

            return difference == 0;
        }

        #endregion
    }
}
