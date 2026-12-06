using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using DynamiCloud.App.Interop;
using DynamiCloud.Core.Island;
using Microsoft.Win32;

namespace DynamiCloud.App;

/// <summary>
/// Ventana flotante de la isla (prototipo visual v0.0.1).
/// Traduce los cambios de <see cref="IslandStateMachine"/> en animaciones de tamaño,
/// radio y opacidad del contenido. La lógica de estados vive en Core.
/// </summary>
public partial class MainWindow : Window
{
    private static readonly TimeSpan ContentFadeOut = TimeSpan.FromMilliseconds(110);
    private static readonly TimeSpan ContentFadeIn = TimeSpan.FromMilliseconds(200);
    private const double HoverScale = 1.04;

    private readonly IslandStateMachine _state = new();
    private readonly DispatcherTimer _transientTimer = new();
    private readonly DispatcherTimer _hiddenDemoTimer = new() { Interval = TimeSpan.FromSeconds(3) };
    private readonly Dictionary<IslandState, FrameworkElement> _panels;
    private IslandState _baseBeforeHide = IslandState.Idle;

    public MainWindow()
    {
        InitializeComponent();

        _panels = new()
        {
            [IslandState.Active] = ActivePanel,
            [IslandState.Expanded] = ExpandedPanel,
            [IslandState.Temporary] = TemporaryPanel,
            [IslandState.Split] = SplitPanel,
            [IslandState.Alert] = AlertPanel,
        };

        _state.StateChanged += OnStateChanged;

        _transientTimer.Tick += (_, _) =>
        {
            _transientTimer.Stop();
            _state.DismissTransient();
        };

        _hiddenDemoTimer.Tick += (_, _) =>
        {
            _hiddenDemoTimer.Stop();
            _state.SetBase(_baseBeforeHide);
        };

        SourceInitialized += (_, _) => ApplyNoActivateStyle();
        Loaded += (_, _) => PositionAtTopCenter();
        SystemEvents.DisplaySettingsChanged += OnDisplaySettingsChanged;
        SystemParameters.StaticPropertyChanged += OnSystemParametersChanged;
        Closed += (_, _) =>
        {
            SystemEvents.DisplaySettingsChanged -= OnDisplaySettingsChanged;
            SystemParameters.StaticPropertyChanged -= OnSystemParametersChanged;
        };
    }

    /// <summary>Movimiento reducido si Windows tiene desactivadas las animaciones.</summary>
    private static bool ReducedMotion => !SystemParameters.ClientAreaAnimation;

    // ---------------------------------------------------------------- Ventana

    /// <summary>
    /// Evita que la isla robe el foco al mostrarse o al recibir clics y la oculta de Alt+Tab.
    /// </summary>
    private void ApplyNoActivateStyle()
    {
        var hwnd = new WindowInteropHelper(this).Handle;
        var exStyle = NativeMethods.GetWindowLongPtr(hwnd, NativeMethods.GWL_EXSTYLE);
        NativeMethods.SetWindowLongPtr(hwnd, NativeMethods.GWL_EXSTYLE,
            exStyle | NativeMethods.WS_EX_NOACTIVATE | NativeMethods.WS_EX_TOOLWINDOW);
    }

    /// <summary>Ancla la ventana arriba al centro del área de trabajo del monitor principal.</summary>
    private void PositionAtTopCenter()
    {
        var area = SystemParameters.WorkArea;
        Left = area.Left + (area.Width - Width) / 2;
        Top = area.Top;
    }

    private void OnDisplaySettingsChanged(object? sender, EventArgs e) =>
        Dispatcher.BeginInvoke(PositionAtTopCenter);

    private void OnSystemParametersChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(SystemParameters.WorkArea))
            Dispatcher.BeginInvoke(PositionAtTopCenter);
    }

    // ---------------------------------------------------------------- Estados

    private void OnStateChanged(object? sender, IslandStateChangedEventArgs e)
    {
        var duration = ReducedMotion ? TimeSpan.Zero : IslandMotion.DurationFor(e.Previous, e.Current);
        var target = IslandLayout.SizeFor(e.Current);
        var growing = target.Width * target.Height >= Island.ActualWidth * Island.ActualHeight;

        // Al crecer, rebote suave; al contraer, desaceleración sin rebote.
        IEasingFunction easing = growing
            ? new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.25 }
            : new CubicEase { EasingMode = EasingMode.EaseOut };

        // Sin From: cada animación parte del valor visual actual, aunque se interrumpa otra.
        Animate(Island, WidthProperty, target.Width, duration, easing);
        Animate(Island, HeightProperty, target.Height, duration, easing);

        var hidden = e.Current == IslandState.Hidden;
        Island.IsHitTestVisible = !hidden;
        Animate(Island, OpacityProperty, hidden ? 0 : 1, ReducedMotion ? TimeSpan.Zero : IslandMotion.Activity, null);

        SwitchContent(e.Current);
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

    private void ShowTransient(IslandState state)
    {
        if (!_state.ShowTransient(state))
            return;
        _transientTimer.Stop();
        _transientTimer.Interval = IslandMotion.DisplayTimeFor(state);
        _transientTimer.Start();
    }

    // ---------------------------------------------------------------- Interacción

    private void Island_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        // Un clic sobre un evento transitorio lo descarta; en otro caso expande o contrae.
        if (_state.Transient is not null)
        {
            _transientTimer.Stop();
            _state.DismissTransient();
            return;
        }
        _state.ToggleExpanded();
    }

    private void Island_MouseEnter(object sender, MouseEventArgs e) => AnimateHover(HoverScale);

    private void Island_MouseLeave(object sender, MouseEventArgs e) => AnimateHover(1);

    private void AnimateHover(double scale)
    {
        var duration = ReducedMotion ? TimeSpan.Zero : IslandMotion.Hover;
        var easing = new CubicEase { EasingMode = EasingMode.EaseOut };
        IslandScale.BeginAnimation(System.Windows.Media.ScaleTransform.ScaleXProperty, new DoubleAnimation(scale, duration) { EasingFunction = easing });
        IslandScale.BeginAnimation(System.Windows.Media.ScaleTransform.ScaleYProperty, new DoubleAnimation(scale, duration) { EasingFunction = easing });
    }

    private void DemoState_Click(object sender, RoutedEventArgs e)
    {
        switch ((sender as MenuItem)?.Tag as string)
        {
            case "Idle":
                _state.Collapse();
                _state.SetBase(IslandState.Idle);
                break;
            case "Active":
                _state.Collapse();
                _state.SetBase(IslandState.Active);
                break;
            case "Split":
                _state.Collapse();
                _state.SetBase(IslandState.Split);
                break;
            case "Toggle":
                _state.ToggleExpanded();
                break;
            case "Temporary":
                ShowTransient(IslandState.Temporary);
                break;
            case "Alert":
                ShowTransient(IslandState.Alert);
                break;
            case "Hidden":
                if (_state.Base != IslandState.Hidden)
                    _baseBeforeHide = _state.Base;
                _state.SetBase(IslandState.Hidden);
                _hiddenDemoTimer.Stop();
                _hiddenDemoTimer.Start();
                break;
        }
    }

    private void Exit_Click(object sender, RoutedEventArgs e) => Close();
}
