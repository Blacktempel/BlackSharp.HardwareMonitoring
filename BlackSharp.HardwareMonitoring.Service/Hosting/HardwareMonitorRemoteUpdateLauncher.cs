// SPDX-License-Identifier: MPL-2.0

using BlackSharp.Core.IO;
using BlackSharp.HardwareMonitoring.ApplicationUpdates.CommandLine;
using BlackSharp.HardwareMonitoring.ApplicationUpdates.Configuration;
using BlackSharp.HardwareMonitoring.ApplicationUpdates.Releases;
using BlackSharp.HardwareMonitoring.Contracts.Protocol;
using BlackSharp.HardwareMonitoring.Service.Updates;
using System.Diagnostics;
using System.Reflection;

namespace BlackSharp.HardwareMonitoring.Service.Hosting
{
    /// <summary>
    /// Provides the hardware monitor remote update launcher implementation used by the hardware monitoring system.
    /// </summary>
    public sealed class HardwareMonitorRemoteUpdateLauncher : IRemoteUpdateLauncher
    {
        #region Constructor

        /// <summary>
        /// Initializes a new instance of the <see cref="HardwareMonitorRemoteUpdateLauncher"/> class.
        /// </summary>
        /// <param name="statusFilePath">The status file path used by the operation.</param>
        /// <param name="product">The product used by the operation.</param>
        /// <exception cref="ArgumentException">Thrown when <paramref name="statusFilePath"/> is invalid.</exception>
        /// <exception cref="ArgumentNullException">
        /// Thrown when <paramref name="product"/> is <see langword="null"/>.
        /// </exception>
        public HardwareMonitorRemoteUpdateLauncher(string statusFilePath, ApplicationUpdateProduct product)
        {
            _statusFilePath = string.IsNullOrWhiteSpace(statusFilePath)
                ? throw new ArgumentException("A status file path is required.", nameof(statusFilePath))
                : Path.GetFullPath(statusFilePath);

            _product = product ?? throw new ArgumentNullException(nameof(product));

            ValidateProduct(_product);
        }

        #endregion

        #region Fields

        /// <summary>
        /// Stores the status file path state associated with this instance.
        /// </summary>
        private readonly string _statusFilePath;

        /// <summary>
        /// Stores the product state associated with this instance.
        /// </summary>
        private readonly ApplicationUpdateProduct _product;

        #endregion

        #region Public

        /// <inheritdoc/>
        public Task<bool> CancelAsync(string jobID, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (string.IsNullOrWhiteSpace(jobID))
            {
                return Task.FromResult(false);
            }

            var cancellationPath = GetCancellationPath(jobID);
            var directory        = Path.GetDirectoryName(cancellationPath);

            if (!string.IsNullOrWhiteSpace(directory))
            {
                Directory.CreateDirectory(directory);
            }

            // The updater process observes this marker asynchronously; the timestamp also helps diagnose stale requests.
            FileUtilities.WriteAllTextAtomic(cancellationPath, DateTimeOffset.UtcNow.ToString("O"));

            return Task.FromResult(true);
        }

        /// <inheritdoc/>
        public async Task<RemoteUpdateStatus> CheckAsync(
            RemoteUpdateRequest request,
            CancellationToken cancellationToken)
        {
            request ??= new RemoteUpdateRequest();

            var currentVersion = Assembly.GetEntryAssembly()?.GetName().Version
                ?? new Version(0, 0, 0, 0);

            using var updater = new GitHubReleaseUpdater(_product.Owner, _product.Repository, productToken: _product.ProductToken);

            var result = await updater
                .CheckForUpdateAsync(currentVersion, cancellationToken)
                .ConfigureAwait(false);

            // Repair intentionally reuses the current release even when no newer version exists.
            var available = result.IsUpdateAvailable || request.Repair;

            var state = available
                ? RemoteUpdateJobState.UpdateAvailable
                : RemoteUpdateJobState.NoUpdate;

            return new RemoteUpdateStatus
            {
                State            = state,
                Message          = string.Empty,
                CurrentVersion   = currentVersion.ToString(),
                AvailableVersion = result.LatestVersion?.ToString() ?? string.Empty,
                Repair           = request.Repair,
                UpdatedAt        = DateTimeOffset.UtcNow,
            };
        }

        /// <inheritdoc/>
        public Task LaunchAsync(RemoteUpdateRequest request, string jobID, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var startInfo = CreateUpdaterStartInfo(request, jobID);

            using var process = Process.Start(startInfo)
                ?? throw new InvalidOperationException("The remote updater could not be started.");

            return Task.CompletedTask;
        }

        #endregion

        #region Internal

        /// <summary>
        /// Selects the updater executable and builds its command line.
        /// </summary>
        /// <param name="request">The requested update options, or <see langword="null"/> to use defaults.</param>
        /// <param name="jobID">The identifier included in the updater arguments.</param>
        /// <returns>The updater process configuration.</returns>
        /// <exception cref="FileNotFoundException">The updater or calling application path was not found.</exception>
        internal ProcessStartInfo CreateUpdaterStartInfo(RemoteUpdateRequest request, string jobID)
        {
            request ??= new RemoteUpdateRequest();

            var updaterExecutablePath = Path.Combine(AppContext.BaseDirectory, _product.UpdaterExecutableName);
            var updaterAssemblyPath   = Path.Combine(AppContext.BaseDirectory, _product.UpdaterAssemblyName);

            // Prefer the native apphost for the current platform and fall back to dotnet plus the updater assembly.
            ProcessStartInfo startInfo;

            if (File.Exists(updaterExecutablePath))
            {
                startInfo = new ProcessStartInfo
                {
                    FileName         = updaterExecutablePath,
                    UseShellExecute  = false,
                    WorkingDirectory = AppContext.BaseDirectory,
                };
            }
            else if (File.Exists(updaterAssemblyPath))
            {
                startInfo = new ProcessStartInfo
                {
                    FileName         = "dotnet",
                    UseShellExecute  = false,
                    WorkingDirectory = AppContext.BaseDirectory,
                };

                ServiceFrameworkCompatibility.AddProcessArgument(startInfo, updaterAssemblyPath);
            }
            else
            {
                throw new FileNotFoundException("The updater executable was not found.", updaterExecutablePath);
            }

            var hasRunningProductUI = HasRunningProductUI();

            ServiceFrameworkCompatibility.AddProcessArgument(startInfo,    UpdateCommandLine.StartRemoteUpdateArg);
            ServiceFrameworkCompatibility.AddProcessArgument(startInfo, $"{UpdateCommandLine.CallingApplicationArg          }=" + (hasRunningProductUI ? ResolveApplicationPath() : ResolveServicePath()));
            ServiceFrameworkCompatibility.AddProcessArgument(startInfo, $"{UpdateCommandLine.RemoteUpdateJobIDArg           }={jobID}");
            ServiceFrameworkCompatibility.AddProcessArgument(startInfo, $"{UpdateCommandLine.RemoteUpdateStatusPathArg      }={_statusFilePath}");
            ServiceFrameworkCompatibility.AddProcessArgument(startInfo, $"{UpdateCommandLine.RepositoryOwnerArg             }={_product.Owner}");
            ServiceFrameworkCompatibility.AddProcessArgument(startInfo, $"{UpdateCommandLine.RepositoryNameArg              }={_product.Repository}");
            ServiceFrameworkCompatibility.AddProcessArgument(startInfo, $"{UpdateCommandLine.LanguageArg                    }=" + System.Globalization.CultureInfo.CurrentUICulture.Name);
            ServiceFrameworkCompatibility.AddProcessArgument(startInfo, $"{UpdateCommandLine.RemoteUpdateCancellationPathArg}={GetCancellationPath(jobID)}");
            ServiceFrameworkCompatibility.AddProcessArgument(startInfo, $"{UpdateCommandLine.UserCancellationTimeoutArg     }=" + Math.Min(Math.Max(request.UserCancellationTimeoutSeconds, 5), 300));

            if (!hasRunningProductUI)
            {
                ServiceFrameworkCompatibility.AddProcessArgument(startInfo, UpdateCommandLine.SkipUserOptOutArg);
            }

            if (request.Repair)
            {
                ServiceFrameworkCompatibility.AddProcessArgument(startInfo, UpdateCommandLine.RepairArg);
            }

            return startInfo;
        }

        #endregion

        #region Private

        /// <summary>
        /// Validates product.
        /// </summary>
        /// <param name="product">The product used by the operation.</param>
        /// <exception cref="ArgumentException">Thrown when <paramref name="product"/> is invalid.</exception>
        private static void ValidateProduct(ApplicationUpdateProduct product)
        {
            if (string.IsNullOrWhiteSpace(product.Owner)
             || string.IsNullOrWhiteSpace(product.Repository)
             || string.IsNullOrWhiteSpace(product.ProductToken)
             || string.IsNullOrWhiteSpace(product.UpdaterAssemblyName)
             || string.IsNullOrWhiteSpace(product.UpdaterExecutableName))
            {
                throw new ArgumentException("Complete application update product metadata is required.", nameof(product));
            }
        }

        /// <summary>
        /// Retrieves cancellation path.
        /// </summary>
        /// <param name="jobID">The job identifier.</param>
        /// <returns>The requested cancellation path.</returns>
        private string GetCancellationPath(string jobID)
        {
            return _statusFilePath + "." + jobID + ".cancel";
        }

        /// <summary>
        /// Determines whether running product UI.
        /// </summary>
        /// <returns>
        /// <see langword="true"/> when the requested condition is satisfied; otherwise, <see langword="false"/>.
        /// </returns>
        private bool HasRunningProductUI()
        {
            // Match both process name and installation directory so an unrelated copy of the
            // product does not block this installation's update.
            var processName = Path.GetFileNameWithoutExtension(_product.ApplicationExecutableName);

            if (string.IsNullOrWhiteSpace(processName))
            {
                processName = Path.GetFileNameWithoutExtension(_product.ApplicationAssemblyName);
            }

            // Inspect every product UI process and dispose its handle after checking liveness.
            foreach (var process in Process.GetProcessesByName(processName))
            {
                using (process)
                {
                    try
                    {
                        var path = process.MainModule?.FileName;

                        if (!string.IsNullOrWhiteSpace(path)
                         && string.Equals(
                                Path.GetDirectoryName(Path.GetFullPath(path)),
                                Path.GetFullPath(AppContext.BaseDirectory).TrimEnd(
                                    Path.DirectorySeparatorChar,
                                    Path.AltDirectorySeparatorChar),
                                StringComparison.OrdinalIgnoreCase))
                        {
                            return true;
                        }
                    }
                    catch
                    {
                    }
                }
            }

            return false;
        }

        /// <summary>
        /// Resolves service path.
        /// </summary>
        /// <returns>The resolved service path value.</returns>
        /// <exception cref="FileNotFoundException">Thrown when the operation cannot be completed.</exception>
        private string ResolveServicePath()
        {
            var executablePath = Path.Combine(AppContext.BaseDirectory, _product.ServiceExecutableName);

            if (File.Exists(executablePath))
            {
                return executablePath;
            }

            var assemblyPath = Path.Combine(AppContext.BaseDirectory, _product.ServiceAssemblyName);

            if (File.Exists(assemblyPath))
            {
                return assemblyPath;
            }

            throw new FileNotFoundException("The service executable was not found.", executablePath);
        }

        /// <summary>
        /// Resolves application path.
        /// </summary>
        /// <returns>The resolved application path value.</returns>
        /// <exception cref="FileNotFoundException">Thrown when the operation cannot be completed.</exception>
        private string ResolveApplicationPath()
        {
            var executablePath = Path.Combine(AppContext.BaseDirectory, _product.ApplicationExecutableName);

            if (File.Exists(executablePath))
            {
                return executablePath;
            }

            var assemblyPath = Path.Combine(AppContext.BaseDirectory, _product.ApplicationAssemblyName);

            if (File.Exists(assemblyPath))
            {
                return assemblyPath;
            }

            throw new FileNotFoundException("The application executable was not found.", executablePath);
        }

        #endregion
    }
}
