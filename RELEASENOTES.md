# Release Notes
## Release 4.1.2
Released 2026-12-17
- Uses the Fastclock 4.1.2 client package. No changes in how the service works.
## Release 4.1.1
Released 2026-12-17
- **`AnalogueTime.txt` survives a power loss.** It is written to a temporary file first and then replaces the old one, so cutting the power while it is written no longer leaves an empty file, which reset the analogue time to `AnalogueClockStartTime`.
- **License:** the Clock Integration Service is now licensed under the GNU General Public License version 3.
## Release 4.1.0
Released 2026-12-06
- **Reconnecting backs off.** When the connection to the Fastclock server is lost, the service connects again after 5 seconds, and waits longer after each failure, up to 2 minutes. A connection that worked starts the waits over. This uses the reconnect logic of the Fastclock 4.1 client package.
  - `ReconnectDelaySeconds` is no longer used. An `appsettings.json` that still has it works unchanged.
- **Fixed: updating with `deploy.sh` replaced your `appsettings.json`** with the default one, so the clock name and sink settings were lost. An update now keeps it, and puts the new defaults beside it as `appsettings.json.new`. A running service is stopped while the files are replaced and started again, and `-i` now starts the service, as documented.
- **A failing sink no longer floods the log.** Its first failure is logged as an error, and nothing more until the same call works again, which is logged once.
- **Fixed: ZNServerSink could miss a time change** that came while it was sending, and show the previous minute until the next change.
## Release 4.0.0
Released 2026-12-06
> The major version now follows the Fastclock release: Clock Integration Service 4.0 works with Fastclock 4.0 and later.
- **Updates arrive as they happen.** The service now keeps a connection open to the Fastclock server and receives each change as Server-Sent Events, instead of asking every two seconds.
  If the connection is lost, it connects again after `ReconnectDelaySeconds` (default 5), and each new connection starts with the clock's full status.
  > NOTE: This needs Fastclock 4.0 or later, both for a local clock server and the cloud clock. With an older server, the service logs that the clock was not found and keeps retrying.
  - `PollIntervalSeconds` is no longer used. An `appsettings.json` that still has it works unchanged.
  - The clock's list of users now shows *Clock Integration Service* instead of *Analogue Clocks*.
- **New ServerSentEventsSink** broadcasts the clock's Server-Sent Events over UDP on the local network, in the same format as the Fastclock server, so apps on the same Wi-Fi can follow the clock without connecting to the server. It resends the full clock state at every heartbeat for apps that start listening later. See [Sinks](https://github.com/tellurianinteractive/Tellurian.Trains.ClockPulseService/wiki/Sinks).
- **Analogue clocks always catch up with the game time**, also while the clock is stopped, for example after the clock is reset to a new session. They never follow real time.
- **ZNServerSink sends game time only.** Before, it also sent real time when the Fastclock showed real time.
- **Start and stop indications**, such as the RPi Relay Board lamp or alarm and the UDP characters, are given once per change. A break now also shows as stopped, as do pauses and real-time mode.
- **For sink developers:** the sink interfaces now carry the Fastclock events as they are. See [Writing a Sink](https://github.com/tellurianinteractive/Tellurian.Trains.ClockPulseService/wiki/Writing-a-Sink).
- **Fixed: `LocalServerHref` and `RemoteServerHref` were ignored.** Since release 1.11.0 the service always used the default addresses, whatever `appsettings.json` said. The settings now work as documented.
- **Fixed: the `-r` and `-t` command line options did nothing** once `AnalogueTime.txt` existed. They now reset the analogue time as documented, and `-R` works too.
  `-t` without a time, or with an invalid time such as `7:30`, no longer stops the service: it logs a warning and uses `AnalogueClockStartTime`.
- **Fixed: SerialPortSink never opened the serial port**, so no pulses reached the clocks. `DtrOnly` also works again: it uses DTR for both positive and negative pulses.
- **Fixed: ZNServerSink discovery.**
  - Discovery now keeps trying for `DiscoverySeconds` (new setting, default 5) instead of giving up after half a second, and no longer stops at once on Windows when no ZN server is listening.
  - A ZN server that starts after the service is now found: discovery is retried every minute until a server answers.
  - A time change no longer waits while the ZN server is being looked for, so pulses to the other sinks are not delayed. The latest time is sent as soon as the server is found.
- **Fixed: analogue clocks fast-forwarded at 12:59 to 1:00** on 12-hour clocks, and at 23:59 to 00:00 on 24-hour clocks. They now get a single ordinary pulse.
- **Fixed: a sink that failed when fast-forwarding started or stopped stopped the pulses to all sinks.** Now only that sink is affected, as for all other signals.
- **A damaged `AnalogueTime.txt` no longer stops the service.** If the file cannot be read or does not hold a valid time, the service logs a warning and starts from `AnalogueClockStartTime`. A status with an invalid time is also logged and skipped.
- **Invalid settings are reported at startup**, with a message naming each wrong setting, instead of failing later. For example a negative `ReconnectDelaySeconds`, a server address that is not a URL, or an `AnalogueClockStartTime` that is not `HH:mm`.
- **Log levels in `appsettings.json` now take effect.** Before, they were ignored and the service always logged at Information level.
- Maintenance: stricter code analysis, more and faster tests, and CI on every push and pull request.
## Release 2.0.1
Release date 2026-11-25
- **Fixed ZNServerSink time with 12-hour analogue clocks.** When `Use12HourClock` was set, the ZN server could get the wrong time: 06:00 instead of 18:00, and times that drifted across noon. It could also start from the saved analogue clock time instead of the Fastclock time.
  The ZN server now always gets the Fastclock time in 24-hour format, sent each time the time changes.
- **New optional sink interface `ITimeSink`** for sinks that need the actual Fastclock time instead of minute pulses. See [Writing a Sink](https://github.com/tellurianinteractive/Tellurian.Trains.ClockPulseService/wiki/Writing-a-Sink).
## Release 2.0.0
Release date 2026-11-25
> The major version marks the new name. The release is backwards compatible; see below.
- **Renamed to Clock Integration Service** (formerly *Clock Pulse Service*). The service now does more than drive analogue clocks with pulses. For example, it also sends the time to FREMO ZN servers.
  - The README now lists the available sinks and who contributed them.
  - Background, installation, configuration and sink details have moved to the [wiki](https://github.com/tellurianinteractive/Tellurian.Trains.ClockPulseService/wiki).
  - Log output and the systemd service description now use the new name.
- **Backwards compatible**: you can update an existing installation without changes. These stay the same:
  - The `appsettings.json` format, including all section and setting names. Your existing file still works.
  - `AnalogueTime.txt` and the `-r` and `-t` command line options.
  - The executable name `Tellurian.Trains.ClockPulseApp.Service`.
  - On Linux, the systemd unit `clockpulse.service` and the default installation folder `/opt/clockpulse`, so `deploy.sh` updates an existing installation.
  - The download ZIP names (`clockpulseservice-<platform>.zip`) and the GitHub repository address.
  > NOTE: The only visible difference is that log lines are tagged *Clock Integration Service* instead of *Tellurian.Trains.ClockPulseApp.Service.Worker*.
  If you filter or search logs by the old name, update the filter.
- **Upgraded to .NET 11** with the latest Microsoft packages.
- **Updated Tellurian.Trains.MeetingApp.Contracts** to 3.9.0.
## Release 1.14.0
Release date 2026-03-26
- **Updated components** to latest release.
- **Upgraded test framework** to Microsoft Testing Platform with MSTest SDK.
- **Added CI/CD** with GitHub Actions for automated releases on version bump.
- **Deployment** now publishes to GitHub Releases instead of folder publishing.
## Release 1.13.1
Release date 2025-11-24
- **Upgrade to .NET10** with latest Microsoft packages.
- **Deployment for Linux 32-bit ARM** changed name of zip folder from linux-arm-32 to to **linux-arm** to match runtime identifier used in .NET.
## Release 1.13.0
Release date 2025-06-24
- **Upgrade to .NET9** with latest Microsoft packages.
- **ZNServerSink** added. Thanks to Dirkjan Kaper.
- **UdpBroadcast** sink renamed to **UdpBroadcastSink**. If you use this sink, the name change is a ***breaking change***. You need to change the name in *appsettings.json*.
## Release 1.12.0
Release date 2025-09-16
- **Security update** with latest external components.
## Release 1.11.0
Release date 2024-03-25:
- **Simplified settings**, where you only sets *clock name* and optionally set if cloud clock shoud be used.
  > NOTE that the *RemoteClockTimeHref* is now obsolete and replaced by new settings in *appsettings.json*,
so you need to update this file.
- **Better documentation** in the *appsettings.json* file.
- **Updated wiring** of the *RPI Relay Board*.

## Release 1.10.0 
Release date 2024-02-21:
- **Upgrade to .NET8** with latest Microsoft packages.
- **API update** to latest version of the Fastclock API to handle *session break*.

## Release 1.9.0
Release date 2024-01-11:
- **Upgrade to .NET8** with latest Microsoft packages.
- **API update** to latest version of the Fastclock API.
- **Clock started/stopped indication** for the *RPI Relay Board* can now be configured for red/green or alarm indication.
  - *Red/green* means that the third relay can be used separate indication when clock is running and when stopped.
  - *Alarm* means that a single attention indication is striggered for a few seconds when clock is started or stopped.

## Release 1.8.0
Release date 2023-07-15:
- **Security update** with latest Microsoft packages.
- **API update** to latest version of the Fastclock API.

## Release 1.7.1
Release date 2023-06-24:
- **Bug fix** of stopped criteria.

## Release 1.7.0
Release date 2023-06-18:
- **Rpi Relay Board** sink now uses relay 1 to signal when the clock is stopped
  and relay 2 & 3 to control pulses to clocks.
  During the pause between pulses, the clock wires are shortcut.
  > NOTE: Wiring has changed. Zero voltage is now when both relays are in the **same** position. 
  > This is to prevent current from flowing when both relays are off. 
- **Session completed** can now be detected by sinks. The event is sent some seconds
  after the clock stopped, so that a *stopped indicator* can be active during this time.
  The duration of the session ended signal can be set in *appsettings.json*.

## Release 1.6.0
Release date 2023-05-02:
- **Rpi Relay Board Sink** now shortcuts the clock wires when voltage becomes zero
  to reduce inductive spikes in the clock circuit.
  Thanks to Claudia M�hl for the information.

## Release 1.5.5
Release date 2023-04-27:
- **Parallelized notifications** to sinks.
- **Time restrictions** for sink methods documented for those who implement a sink.
- **Analogue time** logging is now presented in better sync with how pulses influence an analogue clock.
- **RPI Relay Board** sink implementation changed to eliminate need of extra relays.
  - Relay 1 is now *voltage on* and is acitvated for each pulse.
  - Relay 2 and 3 controls *polarity* and feeds the RUT clocks.
  Relay 2 & 3 is activated 250 ms before relay 1 to ensure that polarity is set
  before voltage is turned on.
- Interface **IControlSink** is not any longer inherited in *IPulseSink*, 
  because initialization and clean-up is not needed for all type of implementations.
  Implementation of *IControlSink* is optional.
- **Actual analouge time** as displayed on clocks can now be given when starting the app.
  The time must be in format *hh:mm*.
  Example: 
    ```./Tellurian.Trains.ClockPulseApp.Service -t 10:35```

## Release 1.4.0
Release date 2022-07-22:
- **Improved analouge clock synchronisation** with the option to flip polarity in *appsettings.json*.
- **More robust error handling** for example that sinks that casuses errors does not influence other parts of the application.

## Release 1.3.0
Release date 2022-03-31:
- **Monitoring of clock running or not** through the new sink type *IStatusSink*. 
If this interface is optional to implement in a sink. 
You can control indicators whether the clock is running or not.
- **Analogue time initialisation** is now in a separate file *AnalogueTime.txt*. While this file can be manual edited, it will be overwritten
with the current analouge time. This makes restart of the service better, because it *remebers* the last analogue time.
If the file does not exist or for some reason cannon be written, the *AnalogueClockStartTime* in *appsettings.json* will be used.

END OF RELEASE NOTE
