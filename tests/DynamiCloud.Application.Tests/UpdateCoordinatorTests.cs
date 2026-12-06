using DynamiCloud.Application.Updates;
using DynamiCloud.Core.Events;
using DynamiCloud.Core.Updates;
using Microsoft.Extensions.Logging.Abstractions;

namespace DynamiCloud.Application.Tests;

public class UpdateCoordinatorTests
{
    private sealed class FakeUpdates : IUpdateService
    {
        public UpdateCheckResult NextResult { get; set; } = new(UpdateCheckStatus.UpToDate);
        public Exception? DownloadError { get; set; }
        public int Downloads { get; private set; }
        public int Applies { get; private set; }

        public bool IsSupported => true;
        public string CurrentVersion => "0.0.2";

        public Task<UpdateCheckResult> CheckAsync(CancellationToken ct) => Task.FromResult(NextResult);

        public Task DownloadAsync(IProgress<int>? progress, CancellationToken ct)
        {
            Downloads++;
            if (DownloadError is not null)
                throw DownloadError;
            progress?.Report(100);
            return Task.CompletedTask;
        }

        public void ApplyAndRestart() => Applies++;
    }

    private readonly FakeUpdates _updates = new();
    private readonly CoreHarness _core = new();
    private readonly List<ActivityPosted> _posted = [];
    private readonly UpdateCoordinator _coordinator;

    public UpdateCoordinatorTests()
    {
        _core.Bus.Subscribe<ActivityPosted>(_posted.Add);
        _coordinator = new UpdateCoordinator(_updates, _core.Bus, NullLogger<UpdateCoordinator>.Instance);
    }

    [Fact]
    public async Task Up_to_date_notifies_without_download()
    {
        await _coordinator.CheckAsync();

        Assert.Equal(UpdateState.UpToDate, _coordinator.State);
        Assert.False(_coordinator.CanDownload);
        Assert.Contains(_posted, p => p.Activity.Key == UpdateCoordinator.ActivityKey);
    }

    [Fact]
    public async Task Available_requires_explicit_download_and_install()
    {
        _updates.NextResult = new UpdateCheckResult(UpdateCheckStatus.Available, "0.0.3");

        await _coordinator.CheckAsync();
        Assert.Equal(UpdateState.Available, _coordinator.State);
        Assert.Equal("0.0.3", _coordinator.AvailableVersion);
        Assert.Equal(0, _updates.Downloads);

        await _coordinator.DownloadAsync();
        Assert.Equal(UpdateState.ReadyToInstall, _coordinator.State);
        Assert.Equal(0, _updates.Applies);

        _coordinator.InstallAndRestart();
        Assert.Equal(1, _updates.Applies);
    }

    [Fact]
    public async Task Download_is_ignored_when_nothing_is_available()
    {
        await _coordinator.DownloadAsync();
        _coordinator.InstallAndRestart();

        Assert.Equal(0, _updates.Downloads);
        Assert.Equal(0, _updates.Applies);
    }

    [Fact]
    public async Task Failed_download_keeps_current_version()
    {
        _updates.NextResult = new UpdateCheckResult(UpdateCheckStatus.Available, "0.0.3");
        _updates.DownloadError = new InvalidDataException("checksum mismatch");

        await _coordinator.CheckAsync();
        await _coordinator.DownloadAsync();

        Assert.Equal(UpdateState.Failed, _coordinator.State);
        _coordinator.InstallAndRestart();
        Assert.Equal(0, _updates.Applies);
    }

    [Fact]
    public async Task Not_installed_reports_not_supported()
    {
        _updates.NextResult = new UpdateCheckResult(UpdateCheckStatus.NotSupported);
        await _coordinator.CheckAsync();
        Assert.Equal(UpdateState.NotSupported, _coordinator.State);
    }
}
