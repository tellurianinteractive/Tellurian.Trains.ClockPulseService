# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Build and Test Commands

```bash
# Build
dotnet build

# Run tests
dotnet test

# Run a single test
dotnet test --filter "FullyQualifiedName~Service.Tests.PulseGeneratorTests.TestMethodName"

# Publish for a specific platform (e.g., linux-arm for Raspberry Pi)
dotnet publish Service/Service.csproj -c Release -r linux-arm --self-contained

# Run the service locally
dotnet run --project Service
```

## Architecture

This is Clock Integration Service (formerly Clock Pulse Service), a .NET 11.0 Worker Service that receives Server-Sent Events from the Fastclock API and forwards time and clock status to sinks: analogue clock pulses, FREMO ZN servers, UDP broadcast, etc. User documentation lives in `README.md` (sinks and contributors) and the GitHub wiki (source pages in `wiki/`). Solution file: `Clock Pulse Service.slnx`.

### Core Flow

**Program.cs** sets up DI (settings through `IOptions<PulseGeneratorSettings>`, `TimeProvider`, host logging) and registers `Worker` as a `BackgroundService`. **Worker.cs** initializes **PulseGenerator.cs**, starts its analogue clock loop, and starts **ClockEventsReceiver.cs**, which follows the clock's event stream with `ClockEventsFollower` from the Contracts package and writes every event to a channel. The follower connects again whenever the connection is lost, waiting 5 s after the first failure and longer after each one, up to 2 minutes; the receiver logs each `ClockUnavailable` and does not pass it on. Each connection starts with a full snapshot. The Worker passes each event to `PulseGenerator.HandleAsync`, which passes it to the sinks once per change (record equality filters out the snapshot a reconnect repeats; `connected` and `heartbeat` always pass), and queues each new *game* time for the analogue clock loop. That loop (`RunAnalogueClocksAsync`) pulses once when game time is one minute ahead of the analogue clocks, fast-forwards when further ahead (also while the clock is stopped), and never follows real time. It runs separately, so a fast-forward never delays events to the other sinks; `NotifyAsync` serializes sink calls between the two.

### Sink System

Sinks implement `IPulseSink` (required, since all sinks are held as `IPulseSink`) plus any of `IControlSink` (also `connected` and `heartbeat` events), `IStatusSink` (`state`, `configuration` and `message` events), `ITimeSink` (`time` events, game or real time), `IAnalogueClockStatus`. Apart from the pulse and fast-forward signals, sinks get the Fastclock events as they are; the added methods have default no-op implementations. Started/stopped/completed indicators use `ClockIndicationTracker`. Sinks are instantiated based on `appsettings.json` configuration. Each sink translates logical signals to hardware I/O:

- **SerialPortSink** — DTR/RTS serial lines, through `ISerialPort` (`SerialPortAdapter` in production)
- **RpiRelayBoardSink** — GPIO via Waveshare RPi Relay Board (pins 20, 21, 26), through `IGpioController` (`GpioControllerAdapter` in production)
- **ServerSentEventsSink** — rebroadcasts the SSE events over UDP, one event per datagram in SSE text format (`event: <name>\ndata: <json>\n\n`, the server's names and JSON); resends the latest snapshot at every heartbeat for clients that join later
- **UdpBroadcastSink** — ASCII UDP packets
- **ZNServerSink** — FREMO ZN protocol, game time only (UDP discovery, retried for `DiscoverySeconds`; a monitor rediscovers every minute while not connected, or when nothing has been sent to the server for 5 minutes; `TimeChangedAsync` never waits for a discovery in progress)
- **LoggingSink** — Console output for debugging

All types are `internal`; settings are `sealed record`s in `Service/Settings`, validated at startup by `PulseGeneratorSettingsValidator`. `PulseGenerator.NotifyAsync` is the single place that calls sinks: it isolates each sink's failures, logs the first failure of each sink and call as an error, and logs nothing more until that call works again.

### Key Design Details

- Pulse polarity alternates: the pulse that moves the analogue clocks to an even minute is positive, to an odd minute negative (swapped by `FlipPolarity`)
- Analogue clock time is persisted to `AnalogueTime.txt` for recovery across restarts (the path is a `PulseGenerator` parameter, so tests use their own files)
- Worker accepts CLI args: `-r` for reset, `-t HH:mm` for time override (parsed by `CommandLineExtensions`; an invalid time is logged and ignored)
- One failing sink does not affect others — errors are handled per-sink
- External dependency: `Tellurian.Trains.MeetingApp.Contracts` provides the Fastclock event types, the SSE client (`IClockEventsClient`) and `ClockEventsFollower`, which reconnects

### Test Setup

Tests use **MSTest** (`MSTest.Sdk`, Microsoft Testing Platform) with hand-written test doubles, no mocking library. Test classes are `internal sealed` (`[assembly: DiscoverInternals]`) and run in parallel at method level, so tests share no state: each `PulseGenerator` test has its own analogue time file, and the UDP tests bind ephemeral loopback ports. Helpers:
- `MonitoringPulseSink` — records the pulses and events a sink receives
- `TestEvents` — builds Fastclock events and snapshots
- `FailingPulseSink` — throws from every sink method, for fault isolation tests
- `InstantTimeProvider` — fires every timer at once, so pulse durations and delays take no real time; `FakeTimeProvider` (Microsoft.Extensions.TimeProvider.Testing) where a test must control when time passes
- `ShippedSettings/` — links to the service's appsettings files; `SettingsTests` binds them with `ErrorOnUnknownConfiguration`, so a setting name that matches no property fails a test
- `TestClockEventsClient` — plays scripted SSE connections
- `TestGpioController`, `TestSerialPort` — hardware doubles
- `RecordingLogger` — captures log entries for assertions

### Deployment

`Service/Scripts/deploy.sh` handles Linux deployment with optional systemd service installation (`-i` flag, which also (re)starts it). On an update it stops a running service while copying, keeps the installed `appsettings.json` and writes the new defaults to `appsettings.json.new`. The build produces self-contained executables for win-x64, win-arm64, linux-arm, linux-arm64, with automatic ZIP packaging on publish.

## Code Review

Reviews and the definition of done follow the user-level `tellurian-review` skill, the strict baseline common to all Tellurian.Trains repos. Rules in this file add to it; where they contradict it, raise the conflict.
