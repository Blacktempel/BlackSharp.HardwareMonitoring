<h1 align="center">BlackSharp.HardwareMonitoring.Contracts</h1>

<p align="center">
    <img src="https://raw.githubusercontent.com/Blacktempel/BlackSharp.HardwareMonitoring/HEAD/Assets/BlackSharpHardwareMonitoringFull.png" width="192" height="192" alt="BlackSharp.HardwareMonitoring.Contracts logo"/>
</p>

[![NuGet](https://img.shields.io/nuget/v/BlackSharp.HardwareMonitoring.Contracts?label=NuGet)](https://www.nuget.org/packages/BlackSharp.HardwareMonitoring.Contracts/)
[![NuGet downloads](https://img.shields.io/nuget/dt/BlackSharp.HardwareMonitoring.Contracts?label=Downloads)](https://www.nuget.org/packages/BlackSharp.HardwareMonitoring.Contracts/)

`BlackSharp.HardwareMonitoring.Contracts` defines the transport-neutral models,
configuration and protocol used by hardware-monitoring clients and services.

## Features

- Hardware, sensor and control models
- Full snapshots and incremental deltas
- Connection, local IPC and subscription options
- Authentication roles and permissions
- Service configuration models
- Protocol messages and capabilities
- Remote update contracts
- ACPI table snapshots, sensor warning rules and recorded-history models
- JSON hardware data export and sensor-history database metadata
- Unit and enumeration mappings
- Configuration reports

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
dotnet add package BlackSharp.HardwareMonitoring.Contracts
```

## Supported platforms

| Operating system | Support | Implementation |
| --- | --- | --- |
| Windows | ✅ | Shared contracts and OS-authenticated named pipes |
| Linux | ✅ | Shared contracts and OS-authenticated Unix-domain sockets on .NET 8 or later |
| Other | ✅ | Shared contracts; no built-in local IPC transport |

## Usage

Configure a client for an OS-authenticated local connection. The default port
and application identifier must match those of the service.

```csharp
using BlackSharp.HardwareMonitoring.Contracts.Configuration;
using BlackSharp.HardwareMonitoring.Contracts.Protocol;

var connection = new HardwareMonitorConnectionOptions
{
    UseLocalTransport = true,
    Port              = HardwareMonitorProtocolDefaults.Port,
};

var subscription = new HardwareMonitorSubscriptionOptions
{
    UpdateMode     = HardwareMonitorUpdateMode.Delta,
    UpdateInterval = TimeSpan.FromSeconds(1),
};
```
