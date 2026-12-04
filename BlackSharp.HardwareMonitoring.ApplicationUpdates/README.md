<h1 align="center">BlackSharp.HardwareMonitoring.ApplicationUpdates</h1>

<p align="center">
    <img src="https://raw.githubusercontent.com/Blacktempel/BlackSharp.HardwareMonitoring/HEAD/Assets/BlackSharpHardwareMonitoringFull.png" width="192" height="192" alt="BlackSharp.HardwareMonitoring.ApplicationUpdates logo"/>
</p>

[![NuGet](https://img.shields.io/nuget/v/BlackSharp.HardwareMonitoring.ApplicationUpdates?label=NuGet)](https://www.nuget.org/packages/BlackSharp.HardwareMonitoring.ApplicationUpdates/)
[![NuGet downloads](https://img.shields.io/nuget/dt/BlackSharp.HardwareMonitoring.ApplicationUpdates?label=Downloads)](https://www.nuget.org/packages/BlackSharp.HardwareMonitoring.ApplicationUpdates/)

`BlackSharp.HardwareMonitoring.ApplicationUpdates` provides reusable release,
download, verification and package-application services for apps.

## Features

- GitHub release lookup
- Platform package selection
- Update availability checks
- Progress reporting
- Package hash verification
- Optional Windows Authenticode verification
- Archive staging and application
- Backup and rollback preparation
- Update command-line argument handling

## Supported .NET versions

| .NET version | Support |
| --- | --- |
| .NET Framework 4.7.2 | ✅ |
| .NET Framework 4.8.1 | ✅ |
| .NET Standard 2.0 | ✅ |
| .NET 8 | ✅ |
| .NET 9 | ✅ |
| .NET 10 | ✅ |
| .NET 11 | ✅ |

## NuGet

```shell
dotnet add package BlackSharp.HardwareMonitoring.ApplicationUpdates
```

## Supported platforms

| Operating system | Support | Implementation |
| --- | --- | --- |
| Windows | ✅ | GitHub releases, package replacement and Authenticode checks |
| Linux | ✅ | GitHub releases, checksum verification and package replacement |
| Other | ❌ | Application package workflows are not currently provided |

GitHub downloads require a matching checksum asset. Windows hosts
can also enable Authenticode verification and restrict accepted signer
thumbprints or publisher subjects.

## Usage

Check whether the latest GitHub release has a matching package newer than the
running application.

```csharp
using BlackSharp.HardwareMonitoring.ApplicationUpdates.Releases;

using var updater = new GitHubReleaseUpdater("owner", "repository");

var result = await updater.CheckForUpdateAsync(new Version(1, 0, 0));

Console.WriteLine(result.IsUpdateAvailable
    ? $"Version {result.LatestVersion} is available."
    : "No newer matching package is available.");
```
