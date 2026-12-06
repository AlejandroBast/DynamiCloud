using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using DynamiCloud.App.Interop;
using DynamiCloud.App.ViewModels;
using DynamiCloud.Core.Island;
using DynamiCloud.Core.Settings;
using Microsoft.Win32;

namespace DynamiCloud.App;

/// <summary>
/// Ventana flotante de la isla. La lógica de estados vive en Core/Application;
/// aquí solo se traducen los cambios de <see cref="IslandViewModel.State"/> en animaciones
/// de tamaño, radio y opacidad del contenido (AnimationEngine básico).
/// </summary>
public partial class MainWindow : Window
{
    private static readonly TimeSpan ContentFadeOut = TimeSpan.FromMilliseconds(110);
    private static readonly TimeSpan ContentFadeIn = TimeSpan.FromMilliseconds(200);
    private const double HoverScale = 1.04;
    private const double SideMargin = 12;
    // Alto de la ventana sin el margen superior: cabe la isla expandida (160) con holgura.
    private const double BaseHeight = 182;

    private readonly IslandViewModel _viewModel;
    private readonly ISettingsStore _settings;
    private AppSettings _applied;
    private readonly Dictionary<IslandState, FrameworkElement> _panels;
    private IslandState _shown = IslandState.Idle;

    public MainWindow(IslandViewModel viewModel, ISettingsStore settings)
    {
        InitializeComponent();
        _viewModel = viewModel;
        _settings = settings;
        _applied = settings.Current;
        DataContext = viewModel;
        ApplySettings(_applied);

        _panels = new()
        {
            [IslandState.Active] = ActivePanel,
            [IslandState.Expanded] = ExpandedPanel,
            [IslandState.Temporary] = TemporaryPanel,
            [IslandState.Split] = SplitPanel,
            [IslandState.Alert] = AlertPanel,
        };

        viewModel.PropertyChanged += OnViewModelPropertyChanged;

        SourceInitialized += (_, _) => ApplyNoActivateStyle();
        Loaded += (_, _) =>
        {
            PositionWindow();
            ShowState(viewModel.State);
        };
        SystemEvents.DisplaySettingsChanged += OnDisplaySettingsChanged;
        SystemParameters.StaticPropertyChanged += OnSystemParametersChanged;
        settings.Changed += OnSettingsChanged;
        Closed += (_, _) =>
        {
            settings.Changed -= OnSettingsChanged;
            viewModel.PropertyChanged -= OnViewModelPropertyChanged;
            SystemEvents.DisplaySettingsChanged -= OnDisplaySettingsChanged;
            SystemParameters.StaticPropertyChanged -= OnSystemParametersChanged;
        };
    }

    /// <summary>Sin animaciones si Windows las tiene desactivadas o el usuario lo ha elegido.</summary>
    private bool ReducedMotion =>
        !SystemParameters.ClientAreaAnimation || !_applied.Animations.Enabled || _applied.Animations.ReducedMotion;

    // ---------------------------------------------------------------- Configuración

    private void OnSettingsChanged(object? sender, AppSettings settings) =>
        Dispatcher.BeginInvoke(() =>
        {
            _applied = settings;
            ApplySettings(settings);
            PositionWindow();
        });

    /// <summary>Apariencia y comportamiento de la ventana (SPECIFICATION.md §11).</summary>
    private void ApplySettings(AppSettings settings)
    {
        var appearance = settings.Appearance;
        Topmost = settings.Behavior.AlwaysOnTop;
        Opacity = appearance.Opacity;
        if (ColorConverter.ConvertFromString(appearance.Background) is Color color)
        {
            var brush = new SolidColorBrush(color);
            brush.Freeze();
            Island.Background = brush;
        }
        Island.Margin = new Thickness(0, appearance.TopMargin, 0, 0);
        Height = BaseHeight + appearance.TopMargin;
        Island.HorizontalAlignment = appearance.Position switch
        {
            "TopLeft" => HorizontalAlignment.Left,
            "TopRight" => HorizontalAlignment.Right,
            _ => HorizontalAlignment.Center,
        };
    }

    // ---------------------------------------------------------------- Ventana

    /// <summary>Evita que la isla robe el foco y la oculta de Alt+Tab.</summary>
    private void ApplyNoActivateStyle()
    {
        var hwnd = new WindowInteropHelper(this).Handle;
        var exStyle = NativeMethods.GetWindowLongPtr(hwnd, NativeMethods.GWL_EXSTYLE);
        NativeMethods.SetWindowLongPtr(hwnd, NativeMethods.GWL_EXSTYLE,
            exStyle | NativeMethods.WS_EX_NOACTIVATE | NativeMethods.WS_EX_TOOLWINDOW);
    }

    /// <summary>
    /// Ancla la ventana arriba (centro, izquierda o derecha) del área de trabajo del monitor
    /// elegido (RF-12). Si no está conectado, se usa el principal.
    /// </summary>
    private void PositionWindow()
    {
        var hwnd = new WindowInteropHelper(this).Handle;
        var display = DisplayLayout.Choose(Displays.GetAll(), _applied.Appearance.Display);
        if (hwnd == 0 || display is null)
        {
            var area = SystemParameters.WorkArea;
            Left = area.Left + (area.Width - Width) / 2;
            Top = area.Top;
            return;
        }
        var (x, y) = DisplayLayout.WindowOrigin(display, Width, _applied.Appearance.Position, SideMargin);
        Displays.MoveWindow(hwnd, x, y);
    }

    /// <summary>
    /// Al pasar a un monitor con otra escala, WPF reescala la ventana; se recoloca con el
    /// nuevo tamaño para que la isla siga centrada.
    /// </summary>
    protected override void OnDpiChanged(DpiScale oldDpi, DpiScale newDpi)
    {
        base.OnDpiChanged(oldDpi, newDpi);
        Dispatcher.BeginInvoke(PositionWindow);
    }

    /// <summary>Abre el menú de la isla junto al cursor (desde la bandeja del sistema).</summary>
    public void ShowMenuAtCursor()
    {
        var menu = Island.ContextMenu;
        menu.PlacementTarget = Island;
        menu.Placement = PlacementMode.MousePoint;
        menu.IsOpen = true;
    }

    private void OnDisplaySettingsChanged(object? sender, EventArgs e) =>
        Dispatcher.BeginInvoke(PositionWindow);

    private void OnSystemParametersChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(SystemParameters.WorkArea))
            Dispatcher.BeginInvoke(PositionWindow);
    }

    // ---------------------------------------------------------------- Animación de estados

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(IslandViewModel.State))
            ShowState(_viewModel.State);
    }

    private void ShowState(IslandState state)
    {
        var previous = _shown;
        _shown = state;

        var duration = ReducedMotion ? TimeSpan.Zero : IslandMotion.DurationFor(previous, state);
        var target = IslandLayout.SizeFor(state);
        var growing = target.Width * target.Height >= Island.ActualWidth * Island.ActualHeight;

        // Al crecer, rebote suave; al contraer, desaceleración sin rebote.
        IEasingFunction easing = growing
            ? new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.25 }
            : new CubicEase { EasingMode = EasingMode.EaseOut };

        // Sin From: cada animación parte del valor visual actual, aunque se interrumpa otra.
        Animate(Island, WidthProperty, target.Width, duration, easing);
        Animate(Island, HeightProperty, target.Height, duration, easing);

        var hidden = state == IslandState.Hidden;
        Island.IsHitTestVisible = !hidden;
        Animate(Island, OpacityProperty, hidden ? 0 : 1, ReducedMotion ? TimeSpan.Zero : IslandMotion.Activity, null);

        if (state is IslandState.Idle or IslandState.Hidden)
            Island.ContextMenu.IsOpen = false;

        SwitchContent(state);
    }

    private void SwitchContent(IslandState state)
    {
        var fadeOut = ReducedMotion ? TimeSpan.Zero : ContentFadeOut;
        var fadeIn = ReducedMotion ? TimeSpan.Zero : ContentFadeIn;

        foreach (var (panelState, panel) in _panels)
        {
            var visible = panelState == state;
            panel.IsHitTestVisible = visible;

            var animation = new DoubleAnimation(visible ? 1 : 0, visible ? fadeIn : fadeOut)
            {
                // El contenido nuevo aparece cuando la silueta ya tiene espacio para él.
                BeginTime = visible ? fadeOut : TimeSpan.Zero,
            };
            panel.BeginAnimation(OpacityProperty, animation);
        }
    }

    private static void Animate(UIElement element, DependencyProperty property, double to, TimeSpan duration, IEasingFunction? easing)
    {
        var animation = new DoubleAnimation(to, duration) { EasingFunction = easing };
        element.BeginAnimation(property, animation, HandoffBehavior.SnapshotAndReplace);
    }

    // ---------------------------------------------------------------- Interacción

    private void Island_MouseLeftButtonUp(object sender, MouseButtonEventArgs e) =>
        _viewModel.ActivateCommand.Execute(null);

    private void Island_MouseEnter(object sender, MouseEventArgs e) => AnimateHover(HoverScale);

    private void Island_MouseLeave(object sender, MouseEventArgs e) => AnimateHover(1);

    private void AnimateHover(double scale)
    {
        var duration = ReducedMotion ? TimeSpan.Zero : IslandMotion.Hover;
        var easing = new CubicEase { EasingMode = EasingMode.EaseOut };
        IslandScale.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(scale, duration) { EasingFunction = easing });
        IslandScale.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(scale, duration) { EasingFunction = easing });
    }

    private const string MediaMenuTag = "media-session";

    private void ContextMenu_Opened(object sender, RoutedEventArgs e)
    {
        _viewModel.RefreshMenuState();
        RebuildMediaMenu((ContextMenu)sender);
    }

    /// <summary>Sesiones multimedia al principio del menú; cambian con cada apertura.</summary>
    private void RebuildMediaMenu(ContextMenu menu)
    {
        foreach (var old in menu.Items.OfType<FrameworkElement>().Where(i => Equals(i.Tag, MediaMenuTag)).ToList())
            menu.Items.Remove(old);

        var entries = _viewModel.MediaMenuEntries();
        if (entries.Count == 0)
            return;
        var index = 0;
        foreach (var entry in entries)
        {
            var item = new MenuItem { Header = entry.Header, IsChecked = entry.IsChecked, Tag = MediaMenuTag };
            item.Click += (_, _) => _viewModel.ExecuteMediaMenu(entry);
            menu.Items.Insert(index++, item);
        }
        menu.Items.Insert(index, new Separator { Tag = MediaMenuTag });
    }

    private void Settings_Click(object sender, RoutedEventArgs e) => ((App)System.Windows.Application.Current).OpenSettings();

    private void Exit_Click(object sender, RoutedEventArgs e) => Close();
}
