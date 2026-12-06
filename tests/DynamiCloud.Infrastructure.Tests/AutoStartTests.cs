using DynamiCloud.Infrastructure.Startup;
using Microsoft.Win32;

namespace DynamiCloud.Infrastructure.Tests;

/// <summary>Usa una subclave propia de HKCU para no tocar el inicio real del usuario.</summary>
public sealed class AutoStartTests : IDisposable
{
    private const string TestRoot = @"Software\DynamiCloudTests";
    private readonly string _key = $@"{TestRoot}\{Guid.NewGuid():N}\Run";

    public void Dispose()
    {
        Registry.CurrentUser.DeleteSubKeyTree(Path.GetDirectoryName(_key)!, throwOnMissingSubKey: false);
        using var root = Registry.CurrentUser.OpenSubKey(TestRoot);
        if (root is { SubKeyCount: 0 })
        {
            root.Dispose();
            Registry.CurrentUser.DeleteSubKey(TestRoot, throwOnMissingSubKey: false);
        }
    }

    [Fact]
    public void Enable_and_disable_roundtrip()
    {
        var autoStart = new AutoStart(_key, @"C:\Apps\DynamiCloud\DynamiCloud.exe");
        Assert.False(autoStart.IsEnabled);

        autoStart.SetEnabled(true);
        Assert.True(autoStart.IsEnabled);
        using (var key = Registry.CurrentUser.OpenSubKey(_key))
            Assert.Equal("\"C:\\Apps\\DynamiCloud\\DynamiCloud.exe\"", key!.GetValue(AutoStart.ValueName));

        autoStart.SetEnabled(false);
        Assert.False(autoStart.IsEnabled);
    }

    [Fact]
    public void Remove_without_entry_does_not_throw()
    {
        AutoStart.Remove(_key);
        new AutoStart(_key, @"C:\x.exe").SetEnabled(false);
    }

    [Fact]
    public void Prefers_velopack_launcher_over_versioned_folder()
    {
        var root = Path.Combine(Path.GetTempPath(), "DynamiCloudTests", Guid.NewGuid().ToString("N"));
        var current = Path.Combine(root, "current");
        Directory.CreateDirectory(current);
        try
        {
            var inner = Path.Combine(current, "DynamiCloud.exe");
            Assert.Equal(inner, AutoStart.ResolveExecutable(inner)); // sin lanzador

            var launcher = Path.Combine(root, "DynamiCloud.exe");
            File.WriteAllText(launcher, "");
            Assert.Equal(launcher, AutoStart.ResolveExecutable(inner));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void Non_velopack_path_is_kept() =>
        Assert.Equal(@"C:\dev\bin\DynamiCloud.exe", AutoStart.ResolveExecutable(@"C:\dev\bin\DynamiCloud.exe"));
}
