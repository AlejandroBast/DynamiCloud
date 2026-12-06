using System.ComponentModel;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using DynamiCloud.App.Interop;
using DynamiCloud.App.ViewModels;
using DynamiCloud.Core.Island;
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

    private readonly IslandViewModel _viewModel;
    private readonly Dictionary<IslandState, FrameworkElement> _panels;
    private IslandState _shown = IslandState.Idle;

    public MainWindow(IslandViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        DataContext = viewModel;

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
            PositionAtTopCenter();
            ShowState(viewModel.State);
        };
        SystemEvents.DisplaySettingsChanged += OnDisplaySettingsChanged;
        SystemParameters.StaticPropertyChanged += OnSystemParametersChanged;
        Closed += (_, _) =>
        {
            viewModel.PropertyChanged -= OnViewModelPropertyChanged;
            SystemEvents.DisplaySettingsChanged -= OnDisplaySettingsChanged;
            SystemParameters.StaticPropertyChanged -= OnSystemParametersChanged;
        };
    }

    /// <summary>Movimiento reducido si Windows tiene desactivadas las animaciones.</summary>
    private static bool ReducedMotion => !SystemParameters.ClientAreaAnimation;

    // ---------------------------------------------------------------- Ventana

    /// <summary>Evita que la isla robe el foco y la oculta de Alt+Tab.</summary>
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

    private void OnSystemParametersChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(SystemParameters.WorkArea))
            Dispatcher.BeginInvoke(PositionAtTopCenter);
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

    private void ContextMenu_Opened(object sender, RoutedEventArgs e) => _viewModel.RefreshMenuState();

    private void Exit_Click(object sender, RoutedEventArgs e) => Close();
}
