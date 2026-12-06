using Microsoft.Extensions.Configuration;
using Tellurian.Trains.ClockPulseApp.Service.Settings;
using Tellurian.Trains.ClockPulseApp.Service.Sinks;

namespace Tellurian.Trains.ClockPulseApp.Service.Tests;

[TestClass]
internal sealed class SettingsTests
{
    private readonly PulseGeneratorSettingsValidator _validator = new();

    [TestMethod]
    [DataRow("appsettings.json")]
    [DataRow("appsettings.Development.json")]
    public void EverySettingInShippedFileBindsToAProperty(string file)
    {
        var settings = ShippedSettings(file).Get<PulseGeneratorSettings>(options => options.ErrorOnUnknownConfiguration = true);

        Assert.IsNotNull(settings);
        Assert.IsTrue(_validator.Validate(null, settings).Succeeded, $"{file} must be valid.");
    }

    [TestMethod]
    public void ConfiguredValuesReplaceDefaults()
    {
        var settings = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["PulseGeneratorSettings:LocalServerHref"] = "http://clockserver:8080",
                ["PulseGeneratorSettings:RemoteServerHref"] = "https://remote.example",
                ["PulseGeneratorSettings:ReconnectDelaySeconds"] = "9",
                ["PulseGeneratorSettings:SerialPulseSink:DtrOnly"] = "true",
                ["PulseGeneratorSettings:RpiRelayBoardPulseSink:ClockStoppedPinUse"] = "Alarm",
                ["PulseGeneratorSettings:ZNServerSink:DiscoverySeconds"] = "7",
                ["PulseGeneratorSettings:ServerSentEventsSink:PortNumber"] = "30000",
            })
            .Build()
            .GetSection(nameof(PulseGeneratorSettings))
            .Get<PulseGeneratorSettings>()!;

        Assert.AreEqual("http://clockserver:8080", settings.ClockServerHref);
        Assert.AreEqual("https://remote.example", (settings with { UseRemoteClock = true }).ClockServerHref);
        Assert.AreEqual(9, settings.ReconnectDelaySeconds);
        Assert.IsTrue(settings.SerialPulseSink.DtrOnly);
        Assert.AreEqual(ClockStoppedPinUse.Alarm, settings.RpiRelayBoardPulseSink.ClockStoppedPinUse);
        Assert.AreEqual(7, settings.ZNServerSink.DiscoverySeconds);
        Assert.AreEqual(30000, settings.ServerSentEventsSink.PortNumber);
    }

    [TestMethod]
    public void InvalidSettingsAreReported()
    {
        var settings = new PulseGeneratorSettings
        {
            ClockName = " ",
            LocalServerHref = "localhost",
            AnalogueClockStartTime = "6:00",
            PulseDurationMilliseconds = 0,
            ReconnectDelaySeconds = -1,
            ZNServerSink = new() { Disabled = false, DiscoverySeconds = 0, DiscoveryIPAddress = "broadcast" },
            ServerSentEventsSink = new() { Disabled = false, IPAddress = "everyone", PortNumber = 70000 },
        };

        var result = _validator.Validate(null, settings);

        Assert.IsTrue(result.Failed);
        Assert.HasCount(9, result.Failures!);
    }

    private static IConfigurationSection ShippedSettings(string file) =>
        new ConfigurationBuilder()
            .AddJsonFile(Path.Combine(AppContext.BaseDirectory, "ShippedSettings", file))
            .Build()
            .GetSection(nameof(PulseGeneratorSettings));
}
