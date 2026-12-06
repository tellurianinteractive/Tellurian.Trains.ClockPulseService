using Tellurian.Trains.ClockPulseApp.Service.Extensions;

namespace Tellurian.Trains.ClockPulseApp.Service.Tests;

[TestClass]
internal sealed class TimeExtensionsTests
{
    [TestMethod]
    public void NullTimeThrows() => Assert.Throws<FormatException>(() => ((string?)null).AsTimeOnly());

    [TestMethod]
    [DataRow("ABC-")]
    [DataRow("12345")]
    [DataRow("7:30")]
    [DataRow("25:00")]
    public void InvalidTimeThrows(string time) => Assert.Throws<FormatException>(() => time.AsTimeOnly());

    [TestMethod]
    public void ParsesTime() => Assert.AreEqual(new TimeOnly(12, 15), "12:15".AsTimeOnly());

    [TestMethod]
    public void ParsesTimeWithSurroundingWhitespace() => Assert.AreEqual(new TimeOnly(6, 30), " 06:30\n".AsTimeOnly());

    [TestMethod]
    public void TryAsTimeOnlyRejectsInvalidTime() => Assert.IsFalse("6:00".TryAsTimeOnly(out _));

    [TestMethod]
    [DataRow("00:30", 12, 30)]
    [DataRow("12:30", 12, 30)]
    [DataRow("18:05", 6, 5)]
    public void ParsesTimeAsTwelveHour(string time, int hour, int minute) =>
        Assert.AreEqual(new TimeOnly(hour, minute), time.AsTimeOnly(use12Hour: true));

    [TestMethod]
    public void AddOneMinuteWrapsAt1259OnTwelveHourClock() => Assert.AreEqual(new TimeOnly(1, 0), new TimeOnly(12, 59).AddOneMinute(is12Hour: true));

    [TestMethod]
    public void AddOneMinuteWrapsAtMidnight() => Assert.AreEqual(new TimeOnly(0, 0), new TimeOnly(23, 59).AddOneMinute());

    [TestMethod]
    [DataRow(7, 39, 7, 40, false)]
    [DataRow(23, 59, 0, 0, false)]
    [DataRow(12, 59, 1, 0, true)]
    [DataRow(11, 59, 12, 0, true)]
    public void IsOneMinuteAfter(int hour, int minute, int otherHour, int otherMinute, bool is12Hour) =>
        Assert.IsTrue(new TimeOnly(hour, minute).IsOneMinuteAfter(new TimeOnly(otherHour, otherMinute), is12Hour));

    [TestMethod]
    [DataRow(7, 40, 7, 42)]
    [DataRow(7, 40, 7, 39)]
    public void IsNotOneMinuteAfter(int hour, int minute, int otherHour, int otherMinute) =>
        Assert.IsFalse(new TimeOnly(hour, minute).IsOneMinuteAfter(new TimeOnly(otherHour, otherMinute)));

    [TestMethod]
    public void IsInSyncWithSameTime() => Assert.IsTrue(new TimeOnly(7, 40).IsInSyncWith(new TimeOnly(7, 40)));

    [TestMethod]
    [DataRow(0, 5, false, "00:05")]
    [DataRow(0, 5, true, "12:05")]
    [DataRow(18, 5, true, "06:05")]
    [DataRow(18, 5, false, "18:05")]
    public void FormatsTime(int hour, int minute, bool is12Hour, string expected) =>
        Assert.AreEqual(expected, new TimeOnly(hour, minute).AsString(is12Hour));
}
