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

**Program.cs** sets up DI and registers `Worker` as a `BackgroundService`. **Worker.cs** starts **ClockEventsReceiver.cs**, which reads the clock's event stream (`IClockEventsClient` from the Contracts package), applies each event to a `ClockStatusBuilder`, and writes the built `ClockStatus` to a channel that keeps only the latest status. The Worker passes each status to **PulseGenerator.cs**. Receiving is separate from processing, so a long fast-forward never delays reading the stream (missed heartbeats would drop the connection). On a lost connection the receiver waits `ReconnectDelaySeconds` and reconnects with a new builder; each connection starts with a full snapshot. The pulse generator determines whether to pulse (positive/negative/zero voltage), fast-forward (when >1 minute behind), or do nothing, then delegates to sinks.

### Sink System

Sinks implement `IPulseSink` (required, since all sinks are held as `IPulseSink`) plus any of `IControlSink`, `IStatusSink`, `ITimeSink` (24-hour Fastclock time, used by time-based sinks like ZNServerSink), `IAnalogueClockStatus`, and are instantiated based on `appsettings.json` configuration. Each sink translates logical signals to hardware I/O:

- **SerialPortSink** — DTR/RTS serial lines
- **RpiRelayBoardSink** — GPIO via Waveshare RPi Relay Board (pins 20, 21, 26)
- **UdpBroadcastSink** — ASCII UDP packets
- **ZNServerSink** — FREMO ZN protocol (UDP discovery)
- **LoggingSink** — Console output for debugging

### Key Design Details

- Pulse polarity alternates: even minutes = positive, odd = negative (configurable via `FlipPolarity`)
- Analogue clock time is persisted to `AnalogueTime.txt` for recovery across restarts
- Worker accepts CLI args: `-r` for reset, `-t HH:mm` for time override
- One failing sink does not affect others — errors are handled per-sink
- External dependency: `Tellurian.Trains.MeetingApp.Contracts` provides the `ClockStatus` model, the SSE client and `ClockStatusBuilder` for the Fastclock API

### Test Setup

Tests use **MSTest** with **Moq** for mocking. Test helpers `MonitoringPulseSink`, `FailingPulseSink`, `TestClockEventsClient` (plays scripted SSE connections) and `RecordingLogger` are in the test project for observing and fault-testing pulse behavior.

### Deployment

`Service/Scripts/deploy.sh` handles Linux deployment with optional systemd service installation (`-i` flag). The build produces self-contained executables for win-x64, win-arm64, linux-arm, linux-arm64, with automatic ZIP packaging on publish.

## Code Review

Reviews and the definition of done follow the user-level `tellurian-review` skill, the strict baseline common to all Tellurian.Trains repos. Rules in this file add to it; where they contradict it, raise the conflict.
