<h1 align="center">BlackSharp.HardwareMonitoring.Service</h1>

<p align="center">
    <img src="https://raw.githubusercontent.com/Blacktempel/BlackSharp.HardwareMonitoring/HEAD/Assets/BlackSharpHardwareMonitoringFull.png" width="192" height="192" alt="BlackSharp.HardwareMonitoring.Service logo"/>
</p>

[![NuGet](https://img.shields.io/nuget/v/BlackSharp.HardwareMonitoring.Service?label=NuGet)](https://www.nuget.org/packages/BlackSharp.HardwareMonitoring.Service/)
[![NuGet downloads](https://img.shields.io/nuget/dt/BlackSharp.HardwareMonitoring.Service?label=Downloads)](https://www.nuget.org/packages/BlackSharp.HardwareMonitoring.Service/)

`BlackSharp.HardwareMonitoring.Service` provides the reusable runtime for hosting
hardware-monitoring backends over local IPC and optional TCP.

## Features

- Pluggable hardware backends
- Polling and rediscovery coordination
- Snapshot subscriptions over IPC and TCP
- Full and delta delivery modes
- Authentication and authorization
- Service configuration updates
- Remote update coordination
- Rolling file logging
- Startup-registration abstractions
- Timing diagnostics
- Sensor warnings, recorded-history queries and optional SQLite recording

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
dotnet add package BlackSharp.HardwareMonitoring.Service
```

## Supported platforms

| Operating system | Support | Implementation |
| --- | --- | --- |
| Windows | ✅ | Named-pipe listener and optional TCP |
| Linux | ✅ | Unix-domain socket listener on .NET 8 or later and optional TCP |
| Other | ⚠️ | Portable service core; the host must provide a local listener |

The host supplies backend factories, an OS-authenticated local listener and an
`IRemoteUpdateLauncher`. It can create the listener with
`HardwareMonitorLocalTransport.Listen` using the service port, the authorized
Windows account SID or Linux UID and the application identifier. The built-in
listener requires an elevated Windows process or Linux root.

The server opens TCP only when `AllowRemoteConnections` is enabled. TCP
clients authenticate with configured credentials; the local role is assigned
only to IPC clients.

## Usage

Use the BlackSharp.Core logger for a rolling log in a service host.

```csharp
using BlackSharp.Core.Logging;

var logger = new Logger(
    "Logs/HardwareMonitor.log",
    minimumLevel: LogLevel.Info,
    maximumFileSizeBytes: 5 * 1024 * 1024,
    retainedFileCount: 5);

logger.Log(
    LogLevel.Info,
    "Service",
    "Hardware monitoring started.");
```

Construct `HardwareMonitorTcpServer` and call `RunAsync` to run a service host.
The server creates its backend registry and polling coordinator from the
supplied factories and service options.
