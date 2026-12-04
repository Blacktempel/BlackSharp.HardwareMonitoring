<h1 align="center">BlackSharp.HardwareMonitoring.Backend.BlackSharp</h1>

<p align="center">
    <img src="https://raw.githubusercontent.com/Blacktempel/BlackSharp.HardwareMonitoring/HEAD/Assets/BlackSharpHardwareMonitoringFull.png" width="192" height="192" alt="BlackSharp.HardwareMonitoring.Backend.BlackSharp logo"/>
</p>

[![NuGet](https://img.shields.io/nuget/v/BlackSharp.HardwareMonitoring.Backend.BlackSharp?label=NuGet)](https://www.nuget.org/packages/BlackSharp.HardwareMonitoring.Backend.BlackSharp/)
[![NuGet downloads](https://img.shields.io/nuget/dt/BlackSharp.HardwareMonitoring.Backend.BlackSharp?label=Downloads)](https://www.nuget.org/packages/BlackSharp.HardwareMonitoring.Backend.BlackSharp/)

`BlackSharp.HardwareMonitoring.Backend.BlackSharp` adapts `BlackSharp.Hardware` to
the reusable hardware-monitoring service backend contract.

## Features

- BlackSharp provider composition
- Hardware discovery and refresh
- Protocol snapshot conversion
- Hardware option filtering
- Sensor visibility filtering
- Rediscovery configuration
- Fan-control forwarding
- ACPI table snapshots
- Timing diagnostics
- Diagnostic report generation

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
dotnet add package BlackSharp.HardwareMonitoring.Backend.BlackSharp
```

## Supported platforms

| Operating system | Support | Implementation |
| --- | --- | --- |
| Windows | ✅ | BlackSharp Windows hardware providers |
| Linux | ✅ | BlackSharp Linux hardware providers |
| Other | ❌ | Complete backend discovery is not currently implemented |

## Usage

Create the backend through its factory and pass the options for the hardware
you want to discover.

```csharp
using BlackSharp.HardwareMonitoring.Backend.BlackSharp.Factories;
using BlackSharp.HardwareMonitoring.Contracts.Configuration;

var options = new HardwareMonitorServiceOptions();
var factory = new BlackSharpHardwareMonitorBackendFactory();

using var backend = factory.Create(options);
var snapshot      = await backend.DiscoverHardwareAsync(CancellationToken.None);

Console.WriteLine($"Discovered {snapshot.Hardware.Count} hardware items.");
```
