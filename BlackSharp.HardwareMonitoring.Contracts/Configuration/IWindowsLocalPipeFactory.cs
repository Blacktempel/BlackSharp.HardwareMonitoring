// SPDX-License-Identifier: MPL-2.0

using System.IO.Pipes;

namespace BlackSharp.HardwareMonitoring.Contracts.Configuration
{
    /// <summary>
    /// Supplies replacement instances of a Windows local service pipe.
    /// </summary>
    internal interface IWindowsLocalPipeFactory
    {
        #region Public

        /// <summary>
        /// Creates a pipe instance ready to receive a connection.
        /// </summary>
        /// <returns>The waiting pipe instance.</returns>
        NamedPipeServerStream CreateWaitingPipe();

        #endregion
    }
}
