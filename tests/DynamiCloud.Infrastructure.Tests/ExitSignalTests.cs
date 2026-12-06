using DynamiCloud.Infrastructure;

namespace DynamiCloud.Infrastructure.Tests;

public class ExitSignalTests
{
    private readonly string _name = "DynamiCloudTests.Exit." + Guid.NewGuid().ToString("N");

    [Fact]
    public void Request_without_listener_returns_false() =>
        Assert.False(ExitSignal.Request(_name));

    [Fact]
    public void Request_reaches_the_listener_once()
    {
        var calls = 0;
        using var received = new ManualResetEventSlim();
        using (ExitSignal.Listen(() => { Interlocked.Increment(ref calls); received.Set(); }, _name))
        {
            Assert.True(ExitSignal.Request(_name));
            Assert.True(received.Wait(TimeSpan.FromSeconds(5)));
            ExitSignal.Request(_name);
            Thread.Sleep(200);
        }
        Assert.Equal(1, calls);
    }

    [Fact]
    public void Disposed_listener_no_longer_receives()
    {
        ExitSignal.Listen(() => { }, _name).Dispose();
        Assert.False(ExitSignal.Request(_name));
    }
}
