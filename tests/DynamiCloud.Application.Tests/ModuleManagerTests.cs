using DynamiCloud.Application.Modules;
using DynamiCloud.Core.Modules;
using Microsoft.Extensions.Logging.Abstractions;

namespace DynamiCloud.Application.Tests;

public class ModuleManagerTests
{
    private sealed class FakeModule(string id, bool failOnStart = false) : IDynamiCloudModule
    {
        public string Id => id;
        public string Name => id;
        public List<string> Calls { get; } = [];

        public Task InitializeAsync(CancellationToken ct) { Calls.Add("init"); return Task.CompletedTask; }

        public Task StartAsync(CancellationToken ct)
        {
            Calls.Add("start");
            return failOnStart ? throw new InvalidOperationException("boom") : Task.CompletedTask;
        }

        public Task StopAsync(CancellationToken ct) { Calls.Add("stop"); return Task.CompletedTask; }
    }

    [Fact]
    public async Task Faulted_module_does_not_stop_others()
    {
        var bad = new FakeModule("bad", failOnStart: true);
        var good = new FakeModule("good");
        var manager = new ModuleManager([bad, good], NullLogger<ModuleManager>.Instance);

        await manager.StartAllAsync(CancellationToken.None);

        Assert.Equal(ModuleState.Faulted, manager.GetState("bad"));
        Assert.Equal(ModuleState.Running, manager.GetState("good"));
    }

    [Fact]
    public async Task Disabled_modules_are_not_started_nor_stopped()
    {
        var off = new FakeModule("off");
        var on = new FakeModule("on");
        var manager = new ModuleManager([off, on], NullLogger<ModuleManager>.Instance);

        await manager.StartAllAsync(CancellationToken.None, id => id != "off");
        await manager.StopAllAsync(CancellationToken.None);

        Assert.Empty(off.Calls);
        Assert.Equal(ModuleState.Disabled, manager.GetState("off"));
        Assert.Equal(["init", "start", "stop"], on.Calls);
    }

    [Fact]
    public async Task Stop_only_affects_running_modules()
    {
        var bad = new FakeModule("bad", failOnStart: true);
        var good = new FakeModule("good");
        var manager = new ModuleManager([bad, good], NullLogger<ModuleManager>.Instance);

        await manager.StartAllAsync(CancellationToken.None);
        await manager.StopAllAsync(CancellationToken.None);

        Assert.DoesNotContain("stop", bad.Calls);
        Assert.Equal(["init", "start", "stop"], good.Calls);
        Assert.Equal(ModuleState.Stopped, manager.GetState("good"));
    }

    [Fact]
    public void Unknown_module_reports_created()
    {
        var manager = new ModuleManager([], NullLogger<ModuleManager>.Instance);
        Assert.Equal(ModuleState.Created, manager.GetState("nope"));
    }
}
