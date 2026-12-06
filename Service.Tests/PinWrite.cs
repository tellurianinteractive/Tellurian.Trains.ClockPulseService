using System.Device.Gpio;

namespace Tellurian.Trains.ClockPulseApp.Service.Tests;

internal sealed record PinWrite(int Pin, PinValue Value);
