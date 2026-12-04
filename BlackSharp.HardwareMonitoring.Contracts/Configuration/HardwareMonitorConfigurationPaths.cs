// SPDX-License-Identifier: MPL-2.0

using BlackSharp.Core.Interop.Linux.Native;
using Microsoft.Win32.SafeHandles;
using System.Collections.Concurrent;

using PlatformOperatingSystem = BlackSharp.Core.Platform.OperatingSystem;

namespace BlackSharp.HardwareMonitoring.Contracts.Configuration
{
    /// <summary>
    /// Provides the hardware monitor configuration paths implementation used by the hardware monitoring system.
    /// </summary>
    public static class HardwareMonitorConfigurationPaths
    {
        #region Fields

        /// <summary>
        /// Defines the fixed settings file name value used by this component.
        /// </summary>
        public const string SettingsFileName                 = "settings.json";

        /// <summary>
        /// Defines the fixed service settings file name value used by this component.
        /// </summary>
        public const string ServiceSettingsFileName          = "service.json";

        /// <summary>
        /// Defines the fixed app logs directory name value used by this component.
        /// </summary>
        public const string AppLogsDirectoryName             = "AppLogs";

        /// <summary>
        /// Defines the fixed hardware tree state file name value used by this component.
        /// </summary>
        public const string HardwareTreeStateFileName        = "hardware-tree-state.json";

        /// <summary>
        /// Defines the fixed remote update status file name value used by this component.
        /// </summary>
        public const string RemoteUpdateStatusFileName       = "remote-update-status.json";

        /// <summary>
        /// Keeps the protected Linux service log directories open while file-based loggers use them.
        /// </summary>
        private static readonly ConcurrentDictionary<string, Lazy<SafeFileHandle>> s_linuxServiceLogDirectories =
            new(StringComparer.Ordinal);

        #endregion

        #region Public

        /// <summary>
        /// Retrieves configuration directory.
        /// </summary>
        /// <returns>The requested configuration directory.</returns>
        public static string GetConfigurationDirectory()
        {
            var localData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);

            if (string.IsNullOrWhiteSpace(localData))
            {
                localData = AppContext.BaseDirectory;
            }

            return Path.Combine(localData, "BlackSharp", "HardwareMonitor");
        }

        /// <summary>
        /// Retrieves service settings path.
        /// </summary>
        /// <param name="configurationDirectory">The configuration directory used by the operation.</param>
        /// <returns>The requested service settings path.</returns>
        public static string GetServiceSettingsPath(string configurationDirectory)
        {
            return Path.Combine(GetConfigurationDirectory(configurationDirectory), ServiceSettingsFileName);
        }

        /// <summary>
        /// Retrieves log directory.
        /// </summary>
        /// <param name="configurationDirectory">The configuration directory used by the operation.</param>
        /// <returns>The requested log directory.</returns>
        public static string GetLogDirectory(string configurationDirectory)
        {
            return Path.Combine(GetConfigurationDirectory(configurationDirectory), AppLogsDirectoryName);
        }

        /// <summary>
        /// Gets the directory path to pass to service log writers.
        /// </summary>
        /// <param name="configurationDirectory">The service configuration directory.</param>
        /// <returns>A path that refers to the protected directory for a Linux root service, or the on-disk path.</returns>
        public static string GetServiceLogDirectory(string configurationDirectory)
        {
            return GetServiceLogDirectory(configurationDirectory, null);
        }

        /// <summary>
        /// Gets the service log directory and prepares a protected child directory (for Linux).
        /// </summary>
        /// <param name="configurationDirectory">The service configuration directory.</param>
        /// <param name="childDirectoryName">The name of the child directory to prepare, or null.</param>
        /// <returns>The path to pass to service log writers.</returns>
        public static string GetServiceLogDirectory(string configurationDirectory, string childDirectoryName)
        {
            var directory = Path.Combine(GetLogDirectory(configurationDirectory), "Service");

            if (!PlatformOperatingSystem.IsLinux() || LibC.geteuid() != 0)
            {
                return directory;
            }

            var handle = s_linuxServiceLogDirectories.GetOrAdd(
                directory, path => new Lazy<SafeFileHandle>(() => LinuxServiceLogDirectory.Open(path))).Value;

            if (childDirectoryName != null)
            {
                LinuxServiceLogDirectory.EnsureChildDirectory(handle, directory, childDirectoryName);
            }

            return LinuxServiceLogDirectory.GetDescriptorPath(handle);
        }

        /// <summary>
        /// Gets the service audit log path.
        /// </summary>
        /// <param name="configurationDirectory">The service configuration directory.</param>
        /// <returns>The path for the service audit log writer.</returns>
        public static string GetServiceAuditLogPath(string configurationDirectory)
        {
            return Path.Combine(GetServiceLogDirectory(configurationDirectory), "service-audit.log");
        }

        /// <summary>
        /// Retrieves settings path.
        /// </summary>
        /// <param name="configurationDirectory">The configuration directory used by the operation.</param>
        /// <returns>The requested settings path.</returns>
        public static string GetSettingsPath(string configurationDirectory)
        {
            return Path.Combine(GetConfigurationDirectory(configurationDirectory), SettingsFileName);
        }

        /// <summary>
        /// Retrieves hardware tree state path.
        /// </summary>
        /// <param name="configurationDirectory">The configuration directory used by the operation.</param>
        /// <returns>The requested hardware tree state path.</returns>
        public static string GetHardwareTreeStatePath(string configurationDirectory)
        {
            return Path.Combine(GetConfigurationDirectory(configurationDirectory), HardwareTreeStateFileName);
        }

        /// <summary>
        /// Retrieves remote update status path.
        /// </summary>
        /// <param name="configurationDirectory">The configuration directory used by the operation.</param>
        /// <returns>The requested remote update status path.</returns>
        public static string GetRemoteUpdateStatusPath(string configurationDirectory)
        {
            return Path.Combine(GetConfigurationDirectory(configurationDirectory), RemoteUpdateStatusFileName);
        }

        #endregion

        #region Private

        /// <summary>
        /// Retrieves configuration directory.
        /// </summary>
        /// <param name="configurationDirectory">The configuration directory used by the operation.</param>
        /// <returns>The requested configuration directory.</returns>
        private static string GetConfigurationDirectory(string configurationDirectory)
        {
            return string.IsNullOrWhiteSpace(configurationDirectory)
                 ? GetConfigurationDirectory()
                 : Path.GetFullPath(configurationDirectory);
        }

        #endregion
    }
}
