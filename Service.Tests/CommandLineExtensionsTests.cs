using Tellurian.Trains.ClockPulseApp.Service.Extensions;

namespace Tellurian.Trains.ClockPulseApp.Service.Tests;

[TestClass]
internal sealed class CommandLineExtensionsTests
{
    private static readonly TimeOnly DefaultStartTime = new(6, 0);

    [TestMethod]
    public void NoArgumentsKeepsSavedTime()
    {
        var options = Array.Empty<string>().AsCommandLineOptions(DefaultStartTime);

        Assert.IsFalse(options.ResetOnStart);
        Assert.AreEqual(DefaultStartTime, options.RestartTime);
    }

    [TestMethod]
    [DataRow("-r")]
    [DataRow("-R")]
    public void ResetOptionResetsToDefaultStartTime(string option)
    {
        var options = new[] { option }.AsCommandLineOptions(DefaultStartTime);

        Assert.IsTrue(options.ResetOnStart);
        Assert.AreEqual(DefaultStartTime, options.RestartTime);
    }

    [TestMethod]
    public void TimeOptionResetsToGivenTime()
    {
        var options = new[] { "-t", "07:30" }.AsCommandLineOptions(DefaultStartTime);

        Assert.IsTrue(options.ResetOnStart);
        Assert.AreEqual(new TimeOnly(7, 30), options.RestartTime);
        Assert.IsNull(options.InvalidStartTime);
    }

    [TestMethod]
    public void TimeOptionWithoutTimeResetsToDefaultStartTime()
    {
        var options = new[] { "-t" }.AsCommandLineOptions(DefaultStartTime);

        Assert.IsTrue(options.ResetOnStart);
        Assert.AreEqual(DefaultStartTime, options.RestartTime);
    }

    [TestMethod]
    [DataRow("7:30")]
    [DataRow("25:00")]
    [DataRow("-r")]
    public void InvalidTimeIsReportedAndDefaultStartTimeUsed(string time)
    {
        var options = new[] { "-t", time }.AsCommandLineOptions(DefaultStartTime);

        Assert.IsTrue(options.ResetOnStart);
        Assert.AreEqual(DefaultStartTime, options.RestartTime);
        Assert.AreEqual(time, options.InvalidStartTime);
    }
}
