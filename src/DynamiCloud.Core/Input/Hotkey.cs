namespace DynamiCloud.Core.Input;

[Flags]
public enum HotkeyModifiers
{
    None = 0,
    Alt = 0x1,
    Ctrl = 0x2,
    Shift = 0x4,
    Win = 0x8,
}

/// <summary>
/// Atajo global (RF-15) en texto legible: "Ctrl+Alt+I", "Ctrl+Shift+F5".
/// Exige al menos un modificador para no robar teclas normales a otras aplicaciones.
/// Teclas admitidas: A–Z, 0–9, F1–F24 y Espacio. Los valores coinciden con RegisterHotKey.
/// </summary>
public readonly record struct Hotkey(HotkeyModifiers Modifiers, int VirtualKey, string KeyName)
{
    private static readonly (string Name, HotkeyModifiers Flag)[] ModifierNames =
    [
        ("Ctrl", HotkeyModifiers.Ctrl), ("Control", HotkeyModifiers.Ctrl),
        ("Alt", HotkeyModifiers.Alt),
        ("Shift", HotkeyModifiers.Shift), ("Mayús", HotkeyModifiers.Shift),
        ("Win", HotkeyModifiers.Win),
    ];

    public static bool TryParse(string? text, out Hotkey hotkey)
    {
        hotkey = default;
        if (string.IsNullOrWhiteSpace(text))
            return false;

        var parts = text.Split('+', StringSplitOptions.TrimEntries);
        var modifiers = HotkeyModifiers.None;
        foreach (var part in parts[..^1])
        {
            var match = ModifierNames.FirstOrDefault(m => string.Equals(m.Name, part, StringComparison.OrdinalIgnoreCase));
            if (match.Flag == HotkeyModifiers.None || modifiers.HasFlag(match.Flag))
                return false; // modificador desconocido o repetido
            modifiers |= match.Flag;
        }
        if (modifiers == HotkeyModifiers.None || !TryParseKey(parts[^1], out var vk, out var name))
            return false;

        hotkey = new Hotkey(modifiers, vk, name);
        return true;
    }

    private static bool TryParseKey(string key, out int virtualKey, out string name)
    {
        virtualKey = 0;
        name = key.ToUpperInvariant();
        if (key.Length == 1 && char.IsAsciiLetterOrDigit(key[0]))
        {
            virtualKey = char.ToUpperInvariant(key[0]); // VK_A..VK_Z y VK_0..VK_9 coinciden con ASCII
            return true;
        }
        if (string.Equals(key, "Space", StringComparison.OrdinalIgnoreCase)
            || string.Equals(key, "Espacio", StringComparison.OrdinalIgnoreCase))
        {
            virtualKey = 0x20;
            name = "Space";
            return true;
        }
        if (name.Length is 2 or 3 && name[0] == 'F' && int.TryParse(name.AsSpan(1), out var n) && n is >= 1 and <= 24)
        {
            virtualKey = 0x70 + n - 1; // VK_F1 = 0x70
            return true;
        }
        return false;
    }

    /// <summary>Forma canónica: modificadores en orden Ctrl, Alt, Shift, Win.</summary>
    public override string ToString()
    {
        var parts = new List<string>(5);
        if (Modifiers.HasFlag(HotkeyModifiers.Ctrl)) parts.Add("Ctrl");
        if (Modifiers.HasFlag(HotkeyModifiers.Alt)) parts.Add("Alt");
        if (Modifiers.HasFlag(HotkeyModifiers.Shift)) parts.Add("Shift");
        if (Modifiers.HasFlag(HotkeyModifiers.Win)) parts.Add("Win");
        parts.Add(KeyName);
        return string.Join('+', parts);
    }
}
