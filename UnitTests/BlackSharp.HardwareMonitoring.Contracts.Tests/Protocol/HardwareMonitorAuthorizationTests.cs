// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitoring.Contracts.Configuration;
using BlackSharp.HardwareMonitoring.Contracts.Protocol;
using BlackSharp.HardwareMonitoring.Contracts.Protocol.Messages;
using BlackSharp.HardwareMonitoring.Contracts.Reporting;
using System.Text.Json;

namespace BlackSharp.HardwareMonitoring.Contracts.Tests.Protocol
{
    /// <summary>
    /// Verifies the behavior of hardware monitor authorization.
    /// </summary>
    [TestClass]
    public sealed class HardwareMonitorAuthorizationTests
    {
        #region Public

        /// <summary>
        /// Verifies that local and administrator have all permissions.
        /// </summary>
        [TestMethod]
        public void GetPermissions_LocalAndAdministratorHaveAllPermissions()
        {
            // Act and assert
            Assert.AreEqual(
                HardwareMonitorPermissions.All,
                HardwareMonitorAuthorization.GetPermissions(HardwareMonitorAccessRole.Local));
            Assert.AreEqual(
                HardwareMonitorPermissions.All,
                HardwareMonitorAuthorization.GetPermissions(HardwareMonitorAccessRole.Administrator));
        }

        /// <summary>
        /// Verifies that absent and unknown roles cannot confer protocol permissions.
        /// </summary>
        /// <param name="role">The unrecognized role to evaluate.</param>
        [TestMethod]
        [DataRow(HardwareMonitorAccessRole.None)]
        [DataRow((HardwareMonitorAccessRole)int.MaxValue)]
        public void UnrecognizedRoleHasNoPermissions(HardwareMonitorAccessRole role)
        {
            // Act
            var permissions = HardwareMonitorAuthorization.GetPermissions(role);

            // Assert
            Assert.AreEqual(HardwareMonitorPermissions.None, permissions);
        }

        /// <summary>
        /// Verifies that user can only read export and configure delivery.
        /// </summary>
        [TestMethod]
        public void GetPermissions_UserCanOnlyReadExportAndConfigureDelivery()
        {
            // Act
            var permissions = HardwareMonitorAuthorization.GetPermissions(HardwareMonitorAccessRole.User);

            // Assert
            Assert.AreEqual(HardwareMonitorPermissions.User, permissions);

            Assert.IsTrue((permissions & HardwareMonitorPermissions.ReadMonitoringData) != 0);
            Assert.IsTrue((permissions & HardwareMonitorPermissions.ReadHardwareReports) != 0);
            Assert.IsTrue((permissions & HardwareMonitorPermissions.ConfigureDeliveryInterval) != 0);

            Assert.IsFalse((permissions & HardwareMonitorPermissions.ControlHardware) != 0);
            Assert.IsFalse((permissions & HardwareMonitorPermissions.ConfigureServiceUpdate) != 0);
            Assert.IsFalse((permissions & HardwareMonitorPermissions.ManageCredentials) != 0);
        }

        /// <summary>
        /// Verifies that serialized service options contain a matching credential hash and no plaintext token.
        /// </summary>
        [TestMethod]
        public void ServiceConfigurationContainsHashButNotPlaintextToken()
        {
            // Arrange
            const string token = "a-long-random-remote-client-token";
            var options        = CreateOptionsWithRemoteCredential(token);

            // Act
            var json = JsonSerializer.Serialize(options);

            // Assert
            Assert.DoesNotContain(token, json, StringComparison.Ordinal);
            using var document = JsonDocument.Parse(json);
            Assert.AreEqual(options.Credentials.Single().TokenHash,
                document.RootElement.GetProperty("Credentials")[0].GetProperty("TokenHash").GetString());

            Assert.IsTrue(HardwareMonitorAuthenticationToken.Verify(token, options.Credentials.Single().TokenHash));
        }

        /// <summary>
        /// Verifies that authentication token uses SHA3-512.
        /// </summary>
        [TestMethod]
        public void AuthenticationTokenUsesSHA3512()
        {
            // Act
            var tokenHash = HardwareMonitorAuthenticationToken.ComputeHash("token");

            // Assert
            Assert.AreEqual(64, Convert.FromBase64String(tokenHash).Length);

            Assert.IsTrue(HardwareMonitorAuthenticationToken.IsValidHash(tokenHash));
        }

        /// <summary>
        /// Verifies that generated credentials are URL-safe and their hash matches only the original token.
        /// </summary>
        [TestMethod]
        public void GeneratedTokenRoundTripsThroughCredentialVerification()
        {
            // Act
            var token = HardwareMonitorAuthenticationToken.Create();
            var hash  = HardwareMonitorAuthenticationToken.ComputeHash(token);

            // Assert
            Assert.HasCount(43, token);
            Assert.IsTrue(token.All(character => character is >= 'a' and <= 'z' or >= 'A' and <= 'Z' or >= '0' and <= '9' or '-' or '_'));
            Assert.IsTrue(HardwareMonitorAuthenticationToken.IsValidHash(hash));
            Assert.IsTrue(HardwareMonitorAuthenticationToken.Verify(token, hash));
            Assert.IsFalse(HardwareMonitorAuthenticationToken.Verify(token + "-", hash));
            Assert.IsFalse(HardwareMonitorAuthenticationToken.Verify(string.Empty, hash));
        }

        /// <summary>
        /// Rejects missing, malformed or truncated credential hashes.
        /// </summary>
        /// <param name="hash">The value stored in the credentials.</param>
        [TestMethod]
        [DataRow("")]
        [DataRow("not-base64!")]
        [DataRow("YWJjZA==")]
        public void MalformedCredentialHashNeverAuthenticates(string hash)
        {
            // Act and assert
            Assert.IsFalse(HardwareMonitorAuthenticationToken.IsValidHash(hash));
            Assert.IsFalse(HardwareMonitorAuthenticationToken.Verify("valid-token-value", hash));
        }

        /// <summary>
        /// Verifies redaction of token hashes in credential information.
        /// </summary>
        [TestMethod]
        public void CredentialInformationDoesNotExposeTokenHash()
        {
            // Arrange
            var message = new ServiceConfigurationProtocolMessage
            {
                CredentialInfos =
                [
                    new HardwareMonitorCredentialInfo
                    {
                        ID   = "remote-user",
                        Name = "Remote user",
                        Role = HardwareMonitorAccessRole.User,
                    },
                ],
            };

            // Act
            var json = JsonSerializer.Serialize(message);

            // Assert
            Assert.DoesNotContain("TokenHash", json, StringComparison.Ordinal);
            Assert.DoesNotContain("AuthenticationToken", json, StringComparison.Ordinal);
        }

        /// <summary>
        /// Verifies redaction of credential and certificate secrets in exported service configuration.
        /// </summary>
        [TestMethod]
        public void BuildServiceConfiguration_ExcludesSecrets()
        {
            // Arrange
            const string token               = "another-long-random-remote-client-token";
            const string certificatePassword = "certificate-secret";

            var options = CreateOptionsWithRemoteCredential(token);

            options.ServerCertificatePassword = certificatePassword;

            // Act
            var report = HardwareMonitorConfigurationReportBuilder
                .BuildServiceConfiguration(options);

            // Assert
            Assert.DoesNotContain(token, report, StringComparison.Ordinal);
            Assert.DoesNotContain(options.Credentials.Single().TokenHash, report, StringComparison.Ordinal);
            Assert.DoesNotContain(certificatePassword, report, StringComparison.Ordinal);

            Assert.Contains("ServiceUpdateInterval", report, StringComparison.Ordinal);
            Assert.Contains("LogLevel", report, StringComparison.Ordinal);
        }

        /// <summary>
        /// Verifies the default service owner lifetime and polling behavior at zero subscribers.
        /// </summary>
        [TestMethod]
        public void ServiceDefaultsKeepOwnerLifetimeAndUpdateWithoutSubscribers()
        {
            // Act
            var options = new HardwareMonitorServiceOptions();

            // Assert
            Assert.IsFalse(options.KeepServiceRunningOnExit);
            Assert.IsFalse(options.StartWithOperatingSystem);
            Assert.AreEqual(HardwareMonitorServiceStartupPriority.Normal, options.ServiceStartupPriority);

            Assert.AreEqual(BlackSharp.Core.Logging.LogLevel.Error, options.LogLevel);

            Assert.IsTrue(options.UpdateWithoutSubscribers);

            Assert.AreEqual(string.Empty, options.BackendID);

            Assert.IsEmpty(options.Credentials);
        }

        #endregion

        #region Private

        /// <summary>
        /// Creates service options with one hashed TCP user credential.
        /// </summary>
        /// <param name="token">The token to hash.</param>
        /// <returns>The service options containing the credential.</returns>
        private static HardwareMonitorServiceOptions CreateOptionsWithRemoteCredential(string token)
        {
            return new HardwareMonitorServiceOptions
            {
                Credentials =
                [
                    new HardwareMonitorCredentialOptions
                    {
                        ID        = "user",
                        Name      = "Remote user",
                        Role      = HardwareMonitorAccessRole.User,
                        TokenHash = HardwareMonitorAuthenticationToken.ComputeHash(token),
                    },
                ],
            };
        }

        #endregion
    }
}
