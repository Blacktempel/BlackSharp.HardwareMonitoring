// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitoring.Contracts.Telemetry;

namespace BlackSharp.HardwareMonitoring.Contracts.Tests.Telemetry
{
    /// <summary>
    /// Verifies the storage authenticity telemetry values and warning classification.
    /// </summary>
    [TestClass]
    public sealed class StorageAuthenticityStatusExtensionsTests
    {
        #region Public

        /// <summary>
        /// Verifies the numeric code, parsing result and warning classification for a defined finding.
        /// </summary>
        /// <param name="status">The finding under test.</param>
        /// <param name="expectedRawValue">The corresponding numeric telemetry value.</param>
        /// <param name="expectedWarning">Whether the finding is a warning.</param>
        [TestMethod]
        [DataRow(StorageAuthenticityStatus.Unavailable       , "0", false)]
        [DataRow(StorageAuthenticityStatus.NoDiscrepancy     , "1", false)]
        [DataRow(StorageAuthenticityStatus.ControllerMismatch, "2", true )]
        [DataRow(StorageAuthenticityStatus.IdentityMismatch  , "3", true )]
        [DataRow(StorageAuthenticityStatus.KnownFirmware     , "4", true )]
        public void DefinedStatusRoundTripsWithStableNumericCode(
            StorageAuthenticityStatus status,
            string expectedRawValue,
            bool expectedWarning)
        {
            // Act
            var rawValue = status.ToRawValue();
            var parsed   = StorageAuthenticityStatusExtensions.TryParseRawValue(expectedRawValue, out var result);
            var warning  = result.IsWarning();

            // Assert
            Assert.AreEqual(expectedRawValue, rawValue);

            Assert.IsTrue(parsed);

            Assert.AreEqual(status, result);
            Assert.AreEqual(expectedWarning, warning);
        }

        /// <summary>
        /// Verifies that missing, malformed and unknown values do not decode to a warning.
        /// </summary>
        /// <param name="rawValue">The invalid telemetry value.</param>
        [TestMethod]
        [DataRow(null)]
        [DataRow("")]
        [DataRow("2 ")]
        [DataRow("02")]
        [DataRow("+2")]
        [DataRow("2\0")]
        [DataRow("2,3")]
        [DataRow("KnownFirmware")]
        [DataRow("5")]
        public void InvalidCodeDoesNotDecodeToWarning(string rawValue)
        {
            // Act
            var parsed = StorageAuthenticityStatusExtensions.TryParseRawValue(rawValue, out var result);

            // Assert
            Assert.IsFalse(parsed);

            Assert.AreEqual(StorageAuthenticityStatus.Unavailable, result);

            Assert.IsFalse(result.IsWarning());
        }

        #endregion
    }
}
