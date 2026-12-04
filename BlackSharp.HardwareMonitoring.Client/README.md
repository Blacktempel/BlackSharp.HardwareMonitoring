<h1 align="center">BlackSharp.HardwareMonitoring.Client</h1>

<p align="center">
    <img src="https://raw.githubusercontent.com/Blacktempel/BlackSharp.HardwareMonitoring/HEAD/Assets/BlackSharpHardwareMonitoringFull.png" width="192" height="192" alt="BlackSharp.HardwareMonitoring.Client logo"/>
</p>

[![NuGet](https://img.shields.io/nuget/v/BlackSharp.HardwareMonitoring.Client?label=NuGet)](https://www.nuget.org/packages/BlackSharp.HardwareMonitoring.Client/)
[![NuGet downloads](https://img.shields.io/nuget/dt/BlackSharp.HardwareMonitoring.Client?label=Downloads)](https://www.nuget.org/packages/BlackSharp.HardwareMonitoring.Client/)

`BlackSharp.HardwareMonitoring.Client` connects applications to local or remote
hardware-monitoring services over TCP or OS-authenticated local IPC.

## Features

- OS-authenticated local IPC
- TCP service connections with token authentication and optional TLS
- Full and delta snapshot updates
- Configurable update intervals
- Hardware and sensor filtering
- Reconnection on subsequent requests
- Latency diagnostics
- In-memory sensor history and recorded-history queries
- Hardware reports, ACPI table snapshots and sensor warning rules
- Remote service administration
- Remote update requests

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
dotnet add package BlackSharp.HardwareMonitoring.Client
```

## Supported platforms

| Operating system | Support | Implementation |
| --- | --- | --- |
| Windows | ✅ | TCP, TLS and local named pipes on every supported .NET target |
| Linux   | ✅ | TCP and TLS; local Unix-domain sockets on .NET 8 or later |
| Other   | ✅ | Managed TCP and TLS client |

The target service decides which hardware and administration operations are
available to the authenticated role.

For local IPC, set `HardwareMonitorConnectionOptions.UseLocalTransport` and
match the service's port and `LocalTransportApplicationID`. For TCP, set
`UseLocalTransport` to `false` and configure the host, port, token and TLS
options. TCP connections to loopback use the same authentication rules as
other TCP connections.

## Usage

Connect to an already running local service and request the first hardware
snapshot. Supply an `IHardwareMonitorLocalServiceManager` if the client should
start a service that it manages.

```csharp
using BlackSharp.HardwareMonitoring.Client.Transport;
using BlackSharp.HardwareMonitoring.Contracts.Configuration;
using BlackSharp.HardwareMonitoring.Contracts.Protocol;

using var client = new TcpHardwareMonitorClient(
    new HardwareMonitorConnectionOptions
    {
        UseLocalTransport = true,
    },
    null,
    new HardwareMonitorSubscriptionOptions
    {
        UpdateInterval = TimeSpan.FromSeconds(1),
    });

var snapshot = await client.DiscoverHardwareAsync(CancellationToken.None);

Console.WriteLine($"Received {snapshot.Hardware.Count} hardware items.");
```
