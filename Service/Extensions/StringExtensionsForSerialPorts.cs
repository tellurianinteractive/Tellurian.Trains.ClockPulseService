namespace Tellurian.Trains.ClockPulseApp.Service.Extensions;

internal static class StringExtensionsForSerialPorts
{
    private const string WindowsSerialPortPrefix = "COM";

    extension(string? name)
    {
        public bool IsValidSerialPortName() =>
            !string.IsNullOrWhiteSpace(name) && name.StartsWith(WindowsSerialPortPrefix, StringComparison.OrdinalIgnoreCase);
    }
}
