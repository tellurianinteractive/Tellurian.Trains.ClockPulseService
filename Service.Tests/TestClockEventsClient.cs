using System.Runtime.CompilerServices;
using Tellurian.Trains.MeetingApp.Contracts.Events;

namespace Tellurian.Trains.ClockPulseApp.Service.Tests;

internal sealed record TestConnection(IReadOnlyList<ClockEvent> Events, Exception? Failure = null);

internal sealed record TestConnectionRequest(string ClockName, string? UserName, string? ClientVersion);

// Each call to ReadAsync plays the next connection: its events, then its failure if any.
// When all connections are played, ReadAsync waits until it is cancelled, like an idle live stream.
internal sealed class TestClockEventsClient(params TestConnection[] connections) : IClockEventsClient
{
    private readonly TestConnection[] _connections = connections;
    private readonly List<TestConnectionRequest> _requests = [];

    public IReadOnlyList<TestConnectionRequest> Requests => _requests;

    public async IAsyncEnumerable<ClockEvent> ReadAsync(string clockName, string? userName, string? clientVersion, [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        var index = _requests.Count;
        _requests.Add(new(clockName, userName, clientVersion));
        if (index >= _connections.Length)
        {
            await Task.Delay(Timeout.Infinite, cancellationToken);
            yield break;
        }
        var connection = _connections[index];
        foreach (var clockEvent in connection.Events)
        {
            await Task.Yield();
            yield return clockEvent;
        }
        if (connection.Failure is not null)
        {
            throw connection.Failure;
        }
    }
}
