using DynamiCloud.Core.Input;
using DynamiCloud.Core.Settings;

namespace DynamiCloud.Core.Tests;

public class HotkeyTests
{
    [Theory]
    [InlineData("Ctrl+Alt+I", HotkeyModifiers.Ctrl | HotkeyModifiers.Alt, 0x49, "Ctrl+Alt+I")]
    [InlineData(" alt + control + h ", HotkeyModifiers.Ctrl | HotkeyModifiers.Alt, 0x48, "Ctrl+Alt+H")]
    [InlineData("Win+Shift+5", HotkeyModifiers.Shift | HotkeyModifiers.Win, 0x35, "Shift+Win+5")]
    [InlineData("Ctrl+F12", HotkeyModifiers.Ctrl, 0x7B, "Ctrl+F12")]
    [InlineData("Mayús+Alt+Espacio", HotkeyModifiers.Alt | HotkeyModifiers.Shift, 0x20, "Alt+Shift+Space")]
    public void Parses_and_prints_canonical_form(string text, HotkeyModifiers modifiers, int vk, string canonical)
    {
        Assert.True(Hotkey.TryParse(text, out var hotkey));
        Assert.Equal(modifiers, hotkey.Modifiers);
        Assert.Equal(vk, hotkey.VirtualKey);
        Assert.Equal(canonical, hotkey.ToString());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("I")]              // sin modificador capturaría la tecla en todo el sistema
    [InlineData("Ctrl+Alt")]       // sin tecla
    [InlineData("Ctrl+Ctrl+I")]
    [InlineData("Ctrl+I+J")]
    [InlineData("Ctrl+F25")]
    [InlineData("Ctrl+Ñ")]
    [InlineData("Hyper+I")]
    public void Rejects_invalid_text(string? text) =>
        Assert.False(Hotkey.TryParse(text, out _));

    [Fact]
    public void Shortcut_settings_normalize_to_canonical_text()
    {
        var s = new ShortcutSettings
        {
            ToggleExpand = "alt+ctrl+k",
            ToggleHidden = "  ",
            DoNotDisturb = "nada",
        }.Normalize();

        Assert.Equal("Ctrl+Alt+K", s.ToggleExpand);
        Assert.Equal("", s.ToggleHidden);                                  // vacío = desactivado
        Assert.Equal(ShortcutSettings.DefaultDoNotDisturb, s.DoNotDisturb); // no válido = por defecto
    }

    [Fact]
    public void Missing_shortcut_section_gets_defaults()
    {
        var s = (AppSettings.Default with { Shortcuts = null! }).Normalize();
        Assert.True(s.Shortcuts.Enabled);
        Assert.Equal(ShortcutSettings.DefaultToggleExpand, s.Shortcuts.ToggleExpand);
    }
}
