<h1 align="center">BlackSharp.HardwareMonitoring.DataAccess</h1>

<p align="center">
    <img src="https://raw.githubusercontent.com/Blacktempel/BlackSharp.HardwareMonitoring/HEAD/Assets/BlackSharpHardwareMonitoringFull.png" width="192" height="192" alt="BlackSharp.HardwareMonitoring.DataAccess logo"/>
</p>

[![NuGet](https://img.shields.io/nuget/v/BlackSharp.HardwareMonitoring.DataAccess?label=NuGet)](https://www.nuget.org/packages/BlackSharp.HardwareMonitoring.DataAccess/)
[![NuGet downloads](https://img.shields.io/nuget/dt/BlackSharp.HardwareMonitoring.DataAccess?label=Downloads)](https://www.nuget.org/packages/BlackSharp.HardwareMonitoring.DataAccess/)

`BlackSharp.HardwareMonitoring.DataAccess` provides persistent sensor-history
data access for monitoring services and offline analysis tools. The built-in
SQLite implementation shares one database format between service recordings
and portable history exports. The repository interfaces allow a service host
to register additional storage providers.

## Features

- Versioned sensor-history database schema
- Time-range queries with sample limits and peak and gap preservation
- Portable SQLite export and read-only access to history databases
- Hardware metadata stored separately from timestamped sensor values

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
dotnet add package BlackSharp.HardwareMonitoring.DataAccess
```

## Supported platforms

| Operating system | Support |
| --- | --- |
| Windows | ✅ |
| Linux | ✅ |
| Other platforms supported by SQLite | ✅ |

## Usage

Open an exported history database and query a sensor:

```csharp
using BlackSharp.HardwareMonitoring.DataAccess.Sqlite;

var database = await SensorHistoryDatabase.OpenAsync("sensor-history.db", CancellationToken.None);
var endUtc   = DateTime.UtcNow;

var readings = await database.ReadAsync(
    "hardware-id",
    "sensor-id",
    endUtc.AddMinutes(-15),
    endUtc,
    maximumSamples: 512,
    cancellationToken: CancellationToken.None);
```
