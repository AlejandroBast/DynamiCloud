using DynamiCloud.Application.Events;
using Microsoft.Extensions.Logging.Abstractions;

namespace DynamiCloud.Application.Tests;

public class EventBusTests
{
    private sealed record Ping(int Value);
    private sealed record Pong;

    private readonly EventBus _bus = new(NullLogger<EventBus>.Instance);

    [Fact]
    public void Delivers_only_to_subscribers_of_the_type()
    {
        var pings = new List<int>();
        var pongs = 0;
        _bus.Subscribe<Ping>(p => pings.Add(p.Value));
        _bus.Subscribe<Pong>(_ => pongs++);

        _bus.Publish(new Ping(1));
        _bus.Publish(new Ping(2));

        Assert.Equal([1, 2], pings);
        Assert.Equal(0, pongs);
    }

    [Fact]
    public void Disposing_subscription_stops_delivery()
    {
        var count = 0;
        var sub = _bus.Subscribe<Ping>(_ => count++);
        _bus.Publish(new Ping(1));
        sub.Dispose();
        sub.Dispose();
        _bus.Publish(new Ping(2));
        Assert.Equal(1, count);
    }

    [Fact]
    public void Failing_handler_does_not_block_others()
    {
        var received = false;
        _bus.Subscribe<Ping>(_ => throw new InvalidOperationException("boom"));
        _bus.Subscribe<Ping>(_ => received = true);

        _bus.Publish(new Ping(1));

        Assert.True(received);
    }

    [Fact]
    public void Publishing_without_subscribers_is_a_no_op()
    {
        _bus.Publish(new Pong());
    }
}
