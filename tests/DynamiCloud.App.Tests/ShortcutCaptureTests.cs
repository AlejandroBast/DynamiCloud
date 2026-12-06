using System.Windows.Input;
using static DynamiCloud.App.ShortcutCapture;

namespace DynamiCloud.App.Tests;

public class ShortcutCaptureTests
{
    [Theory]
    [InlineData(Key.K, ModifierKeys.Control | ModifierKeys.Alt, "Ctrl+Alt+K")]
    [InlineData(Key.D5, ModifierKeys.Shift | ModifierKeys.Windows, "Shift+Win+5")]
    [InlineData(Key.F12, ModifierKeys.Control, "Ctrl+F12")]
    [InlineData(Key.Space, ModifierKeys.Alt, "Alt+Space")]
    [InlineData(Key.K, ModifierKeys.None, "K")] // la validación lo rechaza después
    public void Builds_the_combination_text(Key key, ModifierKeys modifiers, string expected) =>
        Assert.Equal(new Result.Combination(expected), Describe(key, modifiers));

    [Theory]
    [InlineData(Key.LeftCtrl)]
    [InlineData(Key.RightAlt)]
    [InlineData(Key.LeftShift)]
    [InlineData(Key.LWin)]
    public void Modifiers_alone_wait_for_a_key(Key key) =>
        Assert.IsType<Result.Waiting>(Describe(key, ModifierKeys.Control));

    [Theory]
    [InlineData(Key.Back)]
    [InlineData(Key.Delete)]
    public void Backspace_or_delete_clears(Key key) =>
        Assert.IsType<Result.Clear>(Describe(key, ModifierKeys.None));

    [Theory]
    [InlineData(Key.NumPad1)]
    [InlineData(Key.OemComma)]
    [InlineData(Key.Enter)]
    public void Other_keys_are_unsupported(Key key) =>
        Assert.IsType<Result.Unsupported>(Describe(key, ModifierKeys.Control | ModifierKeys.Alt));
}
