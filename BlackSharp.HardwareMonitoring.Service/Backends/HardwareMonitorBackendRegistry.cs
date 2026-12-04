// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitoring.Contracts.Configuration;

namespace BlackSharp.HardwareMonitoring.Service.Backends
{
    /// <summary>
    /// Provides the hardware monitor backend registry implementation used by the hardware monitoring system.
    /// </summary>
    public sealed class HardwareMonitorBackendRegistry
    {
        #region Constructor

        /// <summary>
        /// Initializes a new instance of the <see cref="HardwareMonitorBackendRegistry"/> class.
        /// </summary>
        /// <param name="factories">The factories used by the operation.</param>
        public HardwareMonitorBackendRegistry(IEnumerable<IHardwareMonitorBackendFactory> factories)
        {
            if (factories == null)
            {
                throw new ArgumentNullException(nameof(factories));
            }

            _factories = factories.ToDictionary(
                factory => factory.ID,
                StringComparer.OrdinalIgnoreCase);
        }

        #endregion

        #region Fields

        /// <summary>
        /// Stores the known factories entries used by this component.
        /// </summary>
        private readonly IReadOnlyDictionary<string, IHardwareMonitorBackendFactory> _factories;

        #endregion

        #region Properties

        /// <summary>
        /// Gets the backend IDs associated with this instance.
        /// </summary>
        public IReadOnlyCollection<string> BackendIDs => _factories.Keys.ToArray();

        #endregion

        #region Public

        /// <summary>
        /// Processes create for the hardware monitor backend registry component.
        /// </summary>
        /// <param name="backendID">The backend identifier.</param>
        /// <param name="options">The options that control the operation.</param>
        /// <returns>The value produced by create.</returns>
        /// <exception cref="InvalidOperationException">
        /// Thrown when the object is not in a state that permits this operation.
        /// </exception>
        public IHardwareMonitorBackend Create(string backendID, HardwareMonitorServiceOptions options)
        {
            if (!_factories.TryGetValue(backendID ?? string.Empty, out var factory))
            {
                throw new InvalidOperationException(
                    $"The hardware monitoring backend '{backendID}' is not registered.");
            }

            return factory.Create(options);
        }

        /// <summary>
        /// Determines whether registered.
        /// </summary>
        /// <param name="backendID">The backend identifier.</param>
        /// <returns>
        /// <see langword="true"/> when the requested condition is satisfied; otherwise, <see langword="false"/>.
        /// </returns>
        public bool IsRegistered(string backendID)
        {
            return _factories.ContainsKey(backendID ?? string.Empty);
        }

        #endregion
    }
}
