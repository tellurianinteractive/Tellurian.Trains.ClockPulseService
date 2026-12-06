using Microsoft.Extensions.Logging;
using Tellurian.Trains.ClockPulseApp.Service.Sinks;

namespace Tellurian.Trains.ClockPulseApp.Service.Tests;

[TestClass]
internal sealed class SerialPortSinkTests
{
    private readonly RecordingLogger _logger = new();

    [TestMethod]
    public async Task InitializeOpensPort()
    {
        using var port = new TestSerialPort();
        using var target = new SerialPortSink(port, dtrOnly: false, _logger);

        await target.InitializeAsync(new TimeOnly(6, 0));

        Assert.IsTrue(port.IsOpen);
    }

    [TestMethod]
    public async Task PositiveSetsDtrNegativeSetsRtsZeroClearsBoth()
    {
        using var port = new TestSerialPort();
        using var target = await CreateInitializedTargetAsync(port, dtrOnly: false);

        await target.PositiveVoltageAsync();
        Assert.IsTrue(port.DtrEnable);
        Assert.IsFalse(port.RtsEnable);

        await target.NegativeVoltageAsync();
        Assert.IsFalse(port.DtrEnable);
        Assert.IsTrue(port.RtsEnable);

        await target.ZeroVoltageAsync();
        Assert.IsFalse(port.DtrEnable);
        Assert.IsFalse(port.RtsEnable);
    }

    [TestMethod]
    public async Task DtrOnlyUsesDtrForNegativePulses()
    {
        using var port = new TestSerialPort();
        using var target = await CreateInitializedTargetAsync(port, dtrOnly: true);

        await target.NegativeVoltageAsync();

        Assert.IsTrue(port.DtrEnable);
        Assert.IsFalse(port.RtsEnable);
    }

    [TestMethod]
    public async Task PortThatCannotOpenIsLoggedAndPulsesAreIgnored()
    {
        using var port = new TestSerialPort(new UnauthorizedAccessException("In use."));
        using var target = await CreateInitializedTargetAsync(port, dtrOnly: false);

        await target.PositiveVoltageAsync();

        Assert.IsFalse(port.DtrEnable);
        Assert.Contains(e => e.Level == LogLevel.Critical && e.Exception is UnauthorizedAccessException, _logger.Entries);
    }

    private async Task<SerialPortSink> CreateInitializedTargetAsync(TestSerialPort port, bool dtrOnly)
    {
        var target = new SerialPortSink(port, dtrOnly, _logger);
        await target.InitializeAsync(new TimeOnly(6, 0));
        return target;
    }
}
