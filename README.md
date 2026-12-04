# BlackSharp.HardwareMonitoring

<p align="center">
    <img src="Assets/BlackSharpHardwareMonitoringFull.png" width="192" height="192" alt="BlackSharp.HardwareMonitoring logo"/>
</p>

[![Windows](https://img.shields.io/badge/Windows-x64-0078D4?logo=windows)](#supported-platforms)
[![Linux](https://img.shields.io/badge/Linux-x64-FCC624?logo=linux&logoColor=black)](#supported-platforms)
[![Build](https://img.shields.io/github/actions/workflow/status/Blacktempel/BlackSharp.HardwareMonitoring/build.yml?branch=master&label=Build&logo=githubactions&logoColor=white)](https://github.com/Blacktempel/BlackSharp.HardwareMonitoring/actions/workflows/build.yml)
[![.NET Framework](https://img.shields.io/badge/Framework-4.7.2%20%7C%204.8.1-512BD4?logo=dotnet&logoColor=white&labelColor=555555)](#supported-net-versions)
[![.NET](https://img.shields.io/badge/8%20%7C%209%20%7C%2010%20%7C%2011-912BD4?logo=dotnet&logoColor=white&labelColor=555555)](#supported-net-versions)
[![GitHub Sponsors](https://img.shields.io/badge/GitHub%20Sponsors-Sponsor-EA4AAA?logo=githubsponsors&logoColor=white)](https://github.com/sponsors/Blacktempel)
[![PayPal](https://img.shields.io/badge/PayPal-Donate-003087?logo=paypal&logoColor=white)](https://paypal.me/Blacktempel)
[![License](https://img.shields.io/badge/License-MPL--2.0-FF7518)](LICENSE)
[![Latest release](https://img.shields.io/github/v/release/Blacktempel/BlackSharp.HardwareMonitoring?display_name=tag&label=Release&color=007EC6&logo=github&logoColor=white)](https://github.com/Blacktempel/BlackSharp.HardwareMonitoring/releases/latest)

**Reusable local and remote hardware monitoring for .NET on Windows and Linux.**

BlackSharp.HardwareMonitoring provides the contracts, managed client, service
runtime, hardware backend and update services needed to build monitoring
applications. Its client and service can run on different operating systems:
monitor a Linux machine from Windows, or a Windows machine from Linux, through
the same API.

The libraries power [MOSAIC](https://github.com/Blacktempel/BlackSharp.HardwareMonitor),
the BlackSharp desktop monitoring application. Developers can use the same
components in their own applications and service hosts.

## Key capabilities

- **Local monitoring** over OS-authenticated Windows named pipes or Linux
  Unix-domain sockets (.NET 8 or later on Linux)
- **Remote monitoring** over TCP, with role-based token authentication and
  optional TLS
- **Live hardware data** through full snapshots, incremental updates,
  configurable subscriptions and hardware or sensor filters
- **Service administration** with role-based permissions, remote configuration
  and diagnostic information
- **Pluggable backends** with polling, rediscovery and hardware-change
  propagation
- **BlackSharp.Hardware integration** for hardware discovery, sensors,
  reports, ACPI table snapshots and supported controls on Windows and Linux
- **Sensor history and warnings** with optional SQLite recording, recorded
  history queries and service-side warning rules
- **Application updates** with release lookup, downloads, checksum and
  optional signature verification, package application and rollback
  preparation

## Supported .NET versions

| Target | Support |
| --- | --- |
| .NET Framework 4.7.2 | ✅ |
| .NET Framework 4.8.1 | ✅ |
| .NET Standard 2.0 | ✅ |
| .NET 8 | ✅ |
| .NET 9 | ✅ |
| .NET 10 | ✅ |
| .NET 11 | ✅ |

## Choosing packages

Use `BlackSharp.HardwareMonitoring.Client` in an application that displays or
processes data from a local or remote service. A service host typically uses
`BlackSharp.HardwareMonitoring.Service` and adds
`BlackSharp.HardwareMonitoring.Backend.BlackSharp` to expose the
[BlackSharp.Hardware](https://github.com/Blacktempel/BlackSharp.Hardware)
providers. The contracts package supplies shared protocol types.
`BlackSharp.HardwareMonitoring.DataAccess` provides SQLite sensor-history
storage and export. `BlackSharp.HardwareMonitoring.ApplicationUpdates`
provides reusable update services. Required libraries are included through
package dependencies.

## Supported platforms

| Operating system | Support | Implementation |
| --- | --- | --- |
| Windows x64 | ✅ | Managed client and service; BlackSharp Windows hardware backend |
| Linux x64 | ✅ | Managed client and service; BlackSharp Linux hardware backend |
| Other | ⚠️ | Portable contracts, client and service core; complete hardware backend unavailable |

The client can connect across operating-system boundaries. Hardware discovery
and controls depend on the service machine, its hardware, native drivers and
permissions. Remote clients do not need local hardware access to view data from
that service.

For remote connections, use a strong authentication token and enable TLS on
untrusted networks. Grant administrative roles only where needed.

## Architecture

Applications connect through the managed client. Local IPC stays on one
machine; TCP can connect a client and service on different operating systems.
The service coordinates subscriptions and delegates hardware operations to a
registered backend.

```text
Application
    |
    v
Client (Windows/Linux) <-- local IPC or TCP --> Service (Windows/Linux)
                                           |
                                           v
                                   Hardware monitoring backend
```

The service and client exchange transport models from
`BlackSharp.HardwareMonitoring.Contracts`.

## Quick start

Create a client with connection and subscription options, then request the
initial hardware snapshot:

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
        UpdateMode     = HardwareMonitorUpdateMode.Delta,
    });

var snapshot = await client.DiscoverHardwareAsync(CancellationToken.None);

Console.WriteLine($"Received {snapshot.Hardware.Count} hardware items.");
```

This example assumes that a local service is already running. Match its port
and application identifier. For TCP, set `UseLocalTransport` to `false`,
configure the host, token and TLS options to match the remote listener.
Service hosts pass an OS-authenticated listener, backend factories and a remote
update launcher to `HardwareMonitorTcpServer`.

## Built with BlackSharp.HardwareMonitoring

### [MOSAIC _(BlackSharp.HardwareMonitor)_](https://github.com/Blacktempel/BlackSharp.HardwareMonitor)

MOSAIC turns these libraries into a cross-platform desktop application for
live sensors, hardware discovery, diagnostics and supported controls. Its
Avalonia client connects to a local or remote monitoring service, so Windows
users can monitor Linux systems and Linux users can monitor Windows systems.
It shows the client, service and hardware backend working together.

## Projects

| Project | NuGet package | Downloads | Purpose |
| --- | --- | --- | --- |
| [`BlackSharp.HardwareMonitoring.Contracts`](BlackSharp.HardwareMonitoring.Contracts/) | [![NuGet](https://img.shields.io/nuget/v/BlackSharp.HardwareMonitoring.Contracts?label=NuGet&logo=nuget&logoColor=white)](https://www.nuget.org/packages/BlackSharp.HardwareMonitoring.Contracts/) | [![Downloads](https://img.shields.io/nuget/dt/BlackSharp.HardwareMonitoring.Contracts?label=Downloads&logo=nuget&logoColor=white)](https://www.nuget.org/packages/BlackSharp.HardwareMonitoring.Contracts/) | Shared models, configuration and protocol contracts |
| [`BlackSharp.HardwareMonitoring.DataAccess`](BlackSharp.HardwareMonitoring.DataAccess/) | [![NuGet](https://img.shields.io/nuget/v/BlackSharp.HardwareMonitoring.DataAccess?label=NuGet&logo=nuget&logoColor=white)](https://www.nuget.org/packages/BlackSharp.HardwareMonitoring.DataAccess/) | [![Downloads](https://img.shields.io/nuget/dt/BlackSharp.HardwareMonitoring.DataAccess?label=Downloads&logo=nuget&logoColor=white)](https://www.nuget.org/packages/BlackSharp.HardwareMonitoring.DataAccess/) | Persistent sensor-history access and SQLite provider |
| [`BlackSharp.HardwareMonitoring.Client`](BlackSharp.HardwareMonitoring.Client/) | [![NuGet](https://img.shields.io/nuget/v/BlackSharp.HardwareMonitoring.Client?label=NuGet&logo=nuget&logoColor=white)](https://www.nuget.org/packages/BlackSharp.HardwareMonitoring.Client/) | [![Downloads](https://img.shields.io/nuget/dt/BlackSharp.HardwareMonitoring.Client?label=Downloads&logo=nuget&logoColor=white)](https://www.nuget.org/packages/BlackSharp.HardwareMonitoring.Client/) | Local IPC and remote TCP client |
| [`BlackSharp.HardwareMonitoring.Service`](BlackSharp.HardwareMonitoring.Service/) | [![NuGet](https://img.shields.io/nuget/v/BlackSharp.HardwareMonitoring.Service?label=NuGet&logo=nuget&logoColor=white)](https://www.nuget.org/packages/BlackSharp.HardwareMonitoring.Service/) | [![Downloads](https://img.shields.io/nuget/dt/BlackSharp.HardwareMonitoring.Service?label=Downloads&logo=nuget&logoColor=white)](https://www.nuget.org/packages/BlackSharp.HardwareMonitoring.Service/) | Reusable service runtime and backend orchestration |
| [`BlackSharp.HardwareMonitoring.Backend.BlackSharp`](BlackSharp.HardwareMonitoring.Backend.BlackSharp/) | [![NuGet](https://img.shields.io/nuget/v/BlackSharp.HardwareMonitoring.Backend.BlackSharp?label=NuGet&logo=nuget&logoColor=white)](https://www.nuget.org/packages/BlackSharp.HardwareMonitoring.Backend.BlackSharp/) | [![Downloads](https://img.shields.io/nuget/dt/BlackSharp.HardwareMonitoring.Backend.BlackSharp?label=Downloads&logo=nuget&logoColor=white)](https://www.nuget.org/packages/BlackSharp.HardwareMonitoring.Backend.BlackSharp/) | BlackSharp.Hardware adapter for the service |
| [`BlackSharp.HardwareMonitoring.ApplicationUpdates`](BlackSharp.HardwareMonitoring.ApplicationUpdates/) | [![NuGet](https://img.shields.io/nuget/v/BlackSharp.HardwareMonitoring.ApplicationUpdates?label=NuGet&logo=nuget&logoColor=white)](https://www.nuget.org/packages/BlackSharp.HardwareMonitoring.ApplicationUpdates/) | [![Downloads](https://img.shields.io/nuget/dt/BlackSharp.HardwareMonitoring.ApplicationUpdates?label=Downloads&logo=nuget&logoColor=white)](https://www.nuget.org/packages/BlackSharp.HardwareMonitoring.ApplicationUpdates/) | Release lookup, verification and package updates |

## Versioning

All project assemblies and all published NuGet packages use
[`HARDWARE_MONITORING.VERSION`](Versions/HARDWARE_MONITORING.VERSION) as their
single authoritative version. The release workflows validate this file before
creating the matching `<version>` Git tag and publishing the complete package
set. Preparing a new release therefore requires changing only this file.

Use packages from the same BlackSharp.HardwareMonitoring release together.
Compatibility with older package versions is not guaranteed.

## Build

Use [the Local solution](BlackSharp.HardwareMonitoring.Local.slnx) to debug
with sibling [BlackSharp.Driver](https://github.com/Blacktempel/BlackSharp.Driver)
and [BlackSharp.Hardware](https://github.com/Blacktempel/BlackSharp.Hardware)
checkouts. Use [the NuGet solution](BlackSharp.HardwareMonitoring.NuGet.slnx)
to build against their published packages. GitHub Actions uses this solution
and forces package references for those external dependencies.

Direct project builds prefer a local dependency when it exists. Set
`BlackSharpUseLocalProjects=false` to force package references for those dependencies.

## Troubleshooting and support

Connection failures may involve the host address, listening port, TLS
configuration, authentication token or service availability. Missing sensors
or controls depend on the hardware backend and the permissions of the service
machine. For native access problems, consult the
[BlackSharp.Driver troubleshooting guide](https://github.com/Blacktempel/BlackSharp.Driver)
and the [BlackSharp.Hardware documentation](https://github.com/Blacktempel/BlackSharp.Hardware).

When opening a [GitHub issue](https://github.com/Blacktempel/BlackSharp.HardwareMonitoring/issues),
include the package versions, client and service operating systems, .NET
versions, connection and TLS settings, relevant hardware and the complete
exception or diagnostic output. Remove authentication tokens and other secrets
before posting.

## Contributing

Everyone is welcome and encouraged to contribute. Bug reports, documentation,
tests, fixes and support for additional backends or platforms are valuable.
Follow the existing architecture, naming conventions, formatting and code
style. Include or update tests and documentation where applicable. Describe
the affected platforms and validation performed in a pull request.

### AI-assisted contributions

Transparency about the use of artificial intelligence is required. Changes
created entirely by AI must be clearly marked as **AI-generated** in the pull
request description. Changes to which an AI tool contributed must likewise be
marked as **AI-assisted**, even when they were subsequently reviewed or edited
by the contributor. The disclosure should identify the affected parts of the
change. Contributors remain responsible for understanding, reviewing and
testing their submissions, as well as for their correctness, security and
license compliance.

_AI tools have supported the development of this project. This includes visual
assets, documentation and unit testing._

## Support the project

Maintaining the client, service, update components and cross-platform hardware
integration takes engineering time, test hardware and infrastructure. The
wider BlackSharp stack also depends on a costly EV code-signing certificate
for trusted Windows driver releases.

BlackSharp.HardwareMonitoring remains free and open source. Donations are
entirely voluntary; if these libraries save you time or support your own
software, please consider contributing to their continued development:

[![GitHub Sponsors](https://img.shields.io/badge/GitHub%20Sponsors-Sponsor-EA4AAA?logo=githubsponsors&logoColor=white)](https://github.com/sponsors/Blacktempel)
[![PayPal](https://img.shields.io/badge/PayPal-Donate-003087?logo=paypal&logoColor=white)](https://paypal.me/Blacktempel)

## License

BlackSharp.HardwareMonitoring is licensed under the
[Mozilla Public License 2.0](LICENSE).
