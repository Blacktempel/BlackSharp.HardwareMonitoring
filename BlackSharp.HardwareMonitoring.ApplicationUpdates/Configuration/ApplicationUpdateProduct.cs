// SPDX-License-Identifier: MPL-2.0

namespace BlackSharp.HardwareMonitoring.ApplicationUpdates.Configuration
{
    /// <summary>
    /// Provides the application update product implementation used by the hardware monitoring system.
    /// </summary>
    public sealed class ApplicationUpdateProduct
    {
        #region Properties

        /// <summary>
        /// Gets or sets the application assembly name.
        /// </summary>
        public string ApplicationAssemblyName { get; init; } = string.Empty;

        /// <summary>
        /// Gets or sets the application executable name.
        /// </summary>
        public string ApplicationExecutableName { get; init; } = string.Empty;

        /// <summary>
        /// Gets or sets the owner.
        /// </summary>
        public string Owner { get; init; } = string.Empty;

        /// <summary>
        /// Gets or sets the product token.
        /// </summary>
        public string ProductToken { get; init; } = string.Empty;

        /// <summary>
        /// Gets or sets the repository.
        /// </summary>
        public string Repository { get; init; } = string.Empty;

        /// <summary>
        /// Gets or sets the service assembly name.
        /// </summary>
        public string ServiceAssemblyName { get; init; } = string.Empty;

        /// <summary>
        /// Gets or sets the service executable name.
        /// </summary>
        public string ServiceExecutableName { get; init; } = string.Empty;

        /// <summary>
        /// Gets or sets the updater assembly name.
        /// </summary>
        public string UpdaterAssemblyName { get; init; } = string.Empty;

        /// <summary>
        /// Gets or sets the updater executable name.
        /// </summary>
        public string UpdaterExecutableName { get; init; } = string.Empty;

        #endregion
    }
}
