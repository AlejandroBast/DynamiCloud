using DynamiCloud.Application.Updates;
using DynamiCloud.Core.Events;
using DynamiCloud.Core.Settings;
using DynamiCloud.Core.Updates;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;

namespace DynamiCloud.Application.Tests;

public class AutoUpdateSchedulerTests
{
    private sealed class MemorySettings(AppSettings initial) : ISettingsStore
    {
        public AppSettings Current { get; private set; } = initial;
        public event EventHandler<AppSettings>? Changed;

        public void Update(Func<AppSettings, AppSettings> change)
        {
            var updated = change(Current).Normalize();
            if (updated == Current)
                return;
            Current = updated;
            Changed?.Invoke(this, updated);
        }
    }

    private sealed class CountingUpdates : IUpdateService
    {
        public bool IsSupported { get; set; } = true;
        public UpdateCheckStatus Status { get; set; } = UpdateCheckStatus.UpToDate;
        public int Checks { get; private set; }
        public int Downloads { get; private set; }
        public string CurrentVersion => "0.1.0";

        public Task<UpdateCheckResult> CheckAsync(CancellationToken ct)
        {
            Checks++;
            return Task.FromResult(new UpdateCheckResult(Status, Status == UpdateCheckStatus.Available ? "0.2.0" : null));
        }

        public Task DownloadAsync(IProgress<int>? progress, CancellationToken ct)
        {
            Downloads++;
            return Task.CompletedTask;
        }

        public void ApplyAndRestart() { }
    }

    private static readonly DateTimeOffset Now = DateTimeOffset.Parse("2026-12-06T10:00:00Z");

    private readonly FakeTimeProvider _time = new(Now);
    private readonly CountingUpdates _updates = new();
    private readonly CoreHarness _core = new();
    private readonly List<ActivityPosted> _posted = [];
    private MemorySettings _settings = new(AppSettings.Default);

    private AutoUpdateScheduler Create()
    {
        _core.Bus.Subscribe<ActivityPosted>(_posted.Add);
        var coordinator = new UpdateCoordinator(_updates, _core.Bus, NullLogger<UpdateCoordinator>.Instance);
        return new AutoUpdateScheduler(coordinator, _settings, _time, NullLogger<AutoUpdateScheduler>.Instance);
    }

    private void UseSettings(Func<UpdateSettings, UpdateSettings> change) =>
        _settings = new MemorySettings(AppSettings.Default with { Updates = change(AppSettings.Default.Updates) });

    [Fact]
    public void First_check_waits_for_startup_delay()
    {
        var scheduler = Create();
        scheduler.Start();

        _time.Advance(AutoUpdateScheduler.MinimumDelay - TimeSpan.FromSeconds(1));
        Assert.Equal(0, _updates.Checks);

        _time.Advance(TimeSpan.FromSeconds(1));
        Assert.Equal(1, _updates.Checks);
        Assert.Equal(_time.GetUtcNow(), _settings.Current.Updates.LastCheck);
    }

    [Fact]
    public void Checks_at_most_once_per_interval()
    {
        var scheduler = Create();
        scheduler.Start();
        _time.Advance(AutoUpdateScheduler.MinimumDelay);
        Assert.Equal(1, _updates.Checks);

        _time.Advance(TimeSpan.FromHours(23));
        Assert.Equal(1, _updates.Checks);

        _time.Advance(TimeSpan.FromHours(1));
        Assert.Equal(2, _updates.Checks);
    }

    [Fact]
    public void Recent_check_before_restart_is_respected()
    {
        UseSettings(u => u with { LastCheck = Now - TimeSpan.FromHours(20) });
        var scheduler = Create();
        scheduler.Start();

        Assert.Equal(Now + TimeSpan.FromHours(4), scheduler.NextCheck);
        _time.Advance(TimeSpan.FromHours(3));
        Assert.Equal(0, _updates.Checks);
        _time.Advance(TimeSpan.FromHours(1));
        Assert.Equal(1, _updates.Checks);
    }

    [Fact]
    public void Disabled_auto_check_never_checks_until_enabled()
    {
        UseSettings(u => u with { AutoCheck = false });
        var scheduler = Create();
        scheduler.Start();

        _time.Advance(TimeSpan.FromDays(3));
        Assert.Equal(0, _updates.Checks);
        Assert.Null(scheduler.NextCheck);

        _settings.Update(s => s with { Updates = s.Updates with { AutoCheck = true } });
        _time.Advance(AutoUpdateScheduler.MinimumDelay);
        Assert.Equal(1, _updates.Checks);
    }

    [Fact]
    public void Development_build_does_not_schedule()
    {
        _updates.IsSupported = false;
        var scheduler = Create();
        scheduler.Start();

        _time.Advance(TimeSpan.FromDays(2));
        Assert.Equal(0, _updates.Checks);
        Assert.Null(scheduler.NextCheck);
    }

    [Fact]
    public void Silent_when_up_to_date_and_notifies_when_available()
    {
        var scheduler = Create();
        scheduler.Start();
        _time.Advance(AutoUpdateScheduler.MinimumDelay);
        Assert.Equal(1, _updates.Checks);
        Assert.Empty(_posted);

        _updates.Status = UpdateCheckStatus.Available;
        _time.Advance(TimeSpan.FromHours(24));
        Assert.Equal(2, _updates.Checks);
        var notice = Assert.Single(_posted);
        Assert.Equal("0.2.0", notice.Activity.Content.Trailing);
        Assert.Equal(0, _updates.Downloads);
    }

    [Fact]
    public void Auto_install_only_downloads()
    {
        UseSettings(u => u with { AutoInstall = true });
        _updates.Status = UpdateCheckStatus.Available;
        var scheduler = Create();
        scheduler.Start();

        _time.Advance(AutoUpdateScheduler.MinimumDelay);
        Assert.Equal(1, _updates.Downloads);
    }

    [Fact]
    public void Future_last_check_is_ignored()
    {
        var delay = AutoUpdateScheduler.ComputeDelay(
            new UpdateSettings { LastCheck = Now + TimeSpan.FromDays(10) }, Now, TimeSpan.FromMinutes(2));
        Assert.Equal(TimeSpan.FromMinutes(2), delay);
    }

    [Fact]
    public void Changing_interval_reschedules()
    {
        UseSettings(u => u with { LastCheck = Now - TimeSpan.FromHours(2) });
        var scheduler = Create();
        scheduler.Start();
        Assert.Equal(Now + TimeSpan.FromHours(22), scheduler.NextCheck);

        _settings.Update(s => s with { Updates = s.Updates with { CheckIntervalHours = 1 } });
        Assert.Equal(Now + AutoUpdateScheduler.MinimumDelay, scheduler.NextCheck);
    }
}
