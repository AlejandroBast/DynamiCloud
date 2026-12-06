using System.Windows.Input;
using System.Windows.Media;
using CommunityToolkit.Mvvm.Input;
using DynamiCloud.Core.Activities;

namespace DynamiCloud.App.ViewModels;

/// <summary>Datos de una actividad listos para enlazar en la vista.</summary>
public sealed class ActivityViewModel
{
    public ActivityViewModel(ActivityContent content, Action<string>? invokeAction = null)
    {
        Title = content.Title;
        Subtitle = content.Subtitle;
        Glyph = content.Glyph ?? string.Empty;
        Trailing = content.Trailing;
        Progress = Math.Clamp(content.Progress ?? 0, 0, 1);
        HasProgress = content.Progress is not null;
        AccentBrush = ResolveAccent(content.Accent);
        Actions = content.Actions?.Items
            .Select(a => new ActionViewModel(a, invokeAction))
            .ToArray() ?? [];
    }

    public string Title { get; }
    public string? Subtitle { get; }
    public bool HasSubtitle => !string.IsNullOrEmpty(Subtitle);
    public string Glyph { get; }
    public string? Trailing { get; }
    public double Progress { get; }
    public bool HasProgress { get; }

    /// <summary>En formato compacto, la barra de progreso ocupa el lugar del título.</summary>
    public bool ShowTitleInline => !HasProgress;

    public Brush AccentBrush { get; }

    public IReadOnlyList<ActionViewModel> Actions { get; }

    public bool HasActions => Actions.Count > 0;

    private static Brush ResolveAccent(ActivityAccent accent)
    {
        var key = accent switch
        {
            ActivityAccent.Green => "GreenBrush",
            ActivityAccent.Blue => "BlueBrush",
            ActivityAccent.Red => "RedBrush",
            ActivityAccent.Orange => "OrangeBrush",
            _ => "PureWhiteBrush",
        };
        return System.Windows.Application.Current?.TryFindResource(key) as Brush ?? Brushes.White;
    }
}

/// <summary>Botón de acción de una actividad (anterior, reproducir, siguiente…).</summary>
public sealed class ActionViewModel(ActivityAction action, Action<string>? invoke)
{
    public string Glyph { get; } = action.Glyph;
    public string Label { get; } = action.Label;
    public double Size { get; } = action.IsPrimary ? 22 : 16;
    public ICommand Command { get; } = new RelayCommand(() => invoke?.Invoke(action.Id));
}
