using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using System.Threading.Channels;

namespace Shipments.Grpc.Tracking;

public sealed record Shipment(string Number, string Carrier, ShipmentStatus Status, DateTime UpdatedAt);

// In-memory stand-in for the database and the status-change feed.
public sealed class ShipmentStore
{
    private readonly ConcurrentDictionary<string, Shipment> _shipments = new()
    {
        ["10000001"] = new Shipment("10000001", "Carrier A", ShipmentStatus.Created, DateTime.UtcNow)
    };

    private readonly ConcurrentDictionary<Guid, Watcher> _watchers = new();

    public Shipment? Find(string number) => _shipments.GetValueOrDefault(number);

    public bool ChangeStatus(string number, ShipmentStatus status)
    {
        if (!_shipments.TryGetValue(number, out var current))
        {
            return false;
        }

        var updated = current with { Status = status, UpdatedAt = DateTime.UtcNow };
        _shipments[number] = updated;

        foreach (var watcher in _watchers.Values.Where(w => w.Number == number))
        {
            watcher.Channel.Writer.TryWrite(updated);
        }

        return true;
    }

    public async IAsyncEnumerable<Shipment> WatchAsync(
        string number,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        var id = Guid.NewGuid();
        var channel = Channel.CreateBounded<Shipment>(new BoundedChannelOptions(100)
        {
            FullMode = BoundedChannelFullMode.DropOldest
        });

        _watchers[id] = new Watcher(number, channel);

        try
        {
            await foreach (var shipment in channel.Reader.ReadAllAsync(cancellationToken))
            {
                yield return shipment;
            }
        }
        finally
        {
            _watchers.TryRemove(id, out _);
        }
    }

    private sealed record Watcher(string Number, Channel<Shipment> Channel);
}
