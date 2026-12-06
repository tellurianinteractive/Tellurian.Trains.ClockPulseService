using Microsoft.Extensions.Options;
using Tellurian.Trains.ClockPulseApp.Service.Extensions;

namespace Tellurian.Trains.ClockPulseApp.Service.Settings;

internal sealed class PulseGeneratorSettingsValidator : IValidateOptions<PulseGeneratorSettings>
{
    public ValidateOptionsResult Validate(string? name, PulseGeneratorSettings options)
    {
        List<string> errors = [];
        if (string.IsNullOrWhiteSpace(options.ClockName)) errors.Add($"{nameof(options.ClockName)} must be given.");
        if (!Uri.TryCreate(options.ClockServerHref, UriKind.Absolute, out _)) errors.Add($"Clock server address '{options.ClockServerHref}' is not an absolute URL.");
        if (!options.AnalogueClockStartTime.TryAsTimeOnly(out _)) errors.Add($"{nameof(options.AnalogueClockStartTime)} '{options.AnalogueClockStartTime}' is not a time in HH:mm format.");
        if (options.PulseDurationMilliseconds <= 0) errors.Add($"{nameof(options.PulseDurationMilliseconds)} must be positive.");
        if (options.FastForwardIntervalMilliseconds <= 0) errors.Add($"{nameof(options.FastForwardIntervalMilliseconds)} must be positive.");
        if (options.ReconnectDelaySeconds < 0) errors.Add($"{nameof(options.ReconnectDelaySeconds)} must not be negative.");
        if (options.SessionEndedIndicationSeconds < 0) errors.Add($"{nameof(options.SessionEndedIndicationSeconds)} must not be negative.");
        if (!options.ZNServerSink.Disabled && options.ZNServerSink.DiscoverySeconds <= 0) errors.Add($"{nameof(options.ZNServerSink)}.{nameof(options.ZNServerSink.DiscoverySeconds)} must be positive.");
        if (!options.ZNServerSink.Disabled && !System.Net.IPAddress.TryParse(options.ZNServerSink.DiscoveryIPAddress, out _)) errors.Add($"{nameof(options.ZNServerSink)}.{nameof(options.ZNServerSink.DiscoveryIPAddress)} '{options.ZNServerSink.DiscoveryIPAddress}' is not an IP address.");
        var sse = options.ServerSentEventsSink;
        if (!sse.Disabled && !System.Net.IPAddress.TryParse(sse.IPAddress, out _)) errors.Add($"{nameof(options.ServerSentEventsSink)}.{nameof(sse.IPAddress)} '{sse.IPAddress}' is not an IP address.");
        if (!sse.Disabled && sse.PortNumber is <= 0 or > ushort.MaxValue) errors.Add($"{nameof(options.ServerSentEventsSink)}.{nameof(sse.PortNumber)} must be between 1 and {ushort.MaxValue}.");
        return errors.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(errors);
    }
}
