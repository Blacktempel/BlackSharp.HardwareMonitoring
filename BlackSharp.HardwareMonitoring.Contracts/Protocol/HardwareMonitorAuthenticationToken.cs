// SPDX-License-Identifier: MPL-2.0

using System.Security.Cryptography;
using System.Text;
using SHA3_512 = BlackSharp.Core.Security.Cryptography.SHA3_512;

namespace BlackSharp.HardwareMonitoring.Contracts.Protocol
{
    /// <summary>
    /// Provides the hardware monitor authentication token implementation used by the hardware monitoring system.
    /// </summary>
    public static class HardwareMonitorAuthenticationToken
    {
        #region Public

        /// <summary>
        /// Processes create for the hardware monitor authentication token component.
        /// </summary>
        /// <returns>The value produced by create.</returns>
        public static string Create()
        {
            var bytes = new byte[32];

            using (var generator = RandomNumberGenerator.Create())
            {
                generator.GetBytes(bytes);
            }

            return Convert.ToBase64String(bytes)
                .TrimEnd('=')
                .Replace('+', '-')
                .Replace('/', '_');
        }

        /// <summary>
        /// Computes hash.
        /// </summary>
        /// <param name="token">The token used by the operation.</param>
        /// <returns>The computed hash value.</returns>
        public static string ComputeHash(string token)
        {
            return Convert.ToBase64String(SHA3_512.HashData(Encoding.UTF8.GetBytes(token ?? string.Empty)));
        }

        /// <summary>
        /// Processes verify for the hardware monitor authentication token component.
        /// </summary>
        /// <param name="token">The token used by the operation.</param>
        /// <param name="expectedHash">The expected hash used by the operation.</param>
        /// <returns>
        /// <see langword="true"/> when the requested condition is satisfied; otherwise, <see langword="false"/>.
        /// </returns>
        public static bool Verify(string token, string expectedHash)
        {
            if (string.IsNullOrWhiteSpace(token) || string.IsNullOrWhiteSpace(expectedHash))
            {
                return false;
            }

            byte[] actual;
            byte[] expected;

            try
            {
                actual   = Convert.FromBase64String(ComputeHash(token));
                expected = Convert.FromBase64String(expectedHash);
            }
            catch (FormatException)
            {
                return false;
            }

            return FixedTimeEquals(actual, expected);
        }

        /// <summary>
        /// Determines whether valid hash.
        /// </summary>
        /// <param name="tokenHash">The token hash used by the operation.</param>
        /// <returns>
        /// <see langword="true"/> when the requested condition is satisfied; otherwise, <see langword="false"/>.
        /// </returns>
        public static bool IsValidHash(string tokenHash)
        {
            if (string.IsNullOrWhiteSpace(tokenHash))
            {
                return false;
            }

            try
            {
                return Convert.FromBase64String(tokenHash).Length == SHA3_512.KeccakLaneSizeInBits;
            }
            catch (FormatException)
            {
                return false;
            }
        }

        #endregion

        #region Private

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
