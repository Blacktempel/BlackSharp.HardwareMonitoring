// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitoring.Contracts.Processes;
using System.Diagnostics;
using PlatformOperatingSystem = BlackSharp.Core.Platform.OperatingSystem;

namespace BlackSharp.HardwareMonitoring.Contracts.Tests.Processes
{
    /// <summary>
    /// Verifies the behavior of process start identity.
    /// </summary>
    [TestClass]
    public sealed class ProcessStartIdentityTests
    {
        #region Public

        /// <summary>
        /// Verifies that try get returns stable identity for current process.
        /// </summary>
        [TestMethod]
        public void TryGet_ReturnsStableIdentityForCurrentProcess()
        {
            // Act
            using Process process = Process.GetCurrentProcess();

            // Assert
            Assert.IsTrue(ProcessStartIdentity.TryGet(process, out var firstIdentity));
            Assert.IsTrue(ProcessStartIdentity.TryGet(process, out var secondIdentity));

            Assert.IsGreaterThan(0, firstIdentity);

            Assert.AreEqual(firstIdentity, secondIdentity);
        }

        /// <summary>
        /// Verifies that a Windows process object with no attached process has no start identity.
        /// </summary>
        [TestMethod]
        public void TryGet_DoesNotInventIdentityForAnUnassociatedWindowsProcess()
        {
            if (!PlatformOperatingSystem.IsWindows())
            {
                return;
            }

            // Arrange
            using var process = new Process();

            // Act
            var hasIdentity = ProcessStartIdentity.TryGet(process, out var identity);

            // Assert
            Assert.IsFalse(hasIdentity);
            Assert.AreEqual(0L, identity);
        }

        /// <summary>
        /// Verifies that try parse Linux proc stat reads field 22 after complex command.
        /// </summary>
        [TestMethod]
        public void TryParseLinuxProcStat_ReadsField22AfterComplexCommand()
        {
            // Arrange
            var fieldsAfterCommand = new string[21];

            fieldsAfterCommand[0] = "S";

            for (int index = 1; index < fieldsAfterCommand.Length; ++index)
            {
                fieldsAfterCommand[index] = "0";
            }

            fieldsAfterCommand[19] = "987654321";

            // Act
            var stat =
                "123 (worker ) command) " +
                string.Join(" ", fieldsAfterCommand);

            // Assert
            Assert.IsTrue(ProcessStartIdentity.TryParseLinuxProcStat(stat, out var startTime));
            Assert.AreEqual(987654321, startTime);
        }

        /// <summary>
        /// Verifies that try parse Linux proc stat rejects invalid input.
        /// </summary>
        /// <param name="stat">The stat used by the operation.</param>
        [TestMethod]
        [DataRow(null)]
        [DataRow("")]
        [DataRow("123 (worker) S 0 0")]
        [DataRow("123 worker S 0 0")]
        public void TryParseLinuxProcStat_RejectsInvalidInput(string stat)
        {
            // Act and assert
            Assert.IsFalse(ProcessStartIdentity.TryParseLinuxProcStat(stat, out _));
        }

        #endregion
    }
}
