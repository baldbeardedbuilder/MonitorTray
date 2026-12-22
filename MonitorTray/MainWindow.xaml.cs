using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using WinRT.Interop;

namespace MonitorTray;

/// <summary>The tray flyout: lists monitors and display modes.</summary>
public sealed partial class MainWindow : Window
{
    private readonly IntPtr _hwnd;
    private bool _refreshing;
    private bool _busy;
    private long _lastHiddenTick;
    private Native.POINT _anchor;

    public MainWindow()
    {
        InitializeComponent();
        _hwnd = WindowNative.GetWindowHandle(this);

        var presenter = OverlappedPresenter.Create();
        presenter.SetBorderAndTitleBar(true, false);
        presenter.IsResizable = false;
        presenter.IsMaximizable = false;
        presenter.IsMinimizable = false;
        presenter.IsAlwaysOnTop = true;
        AppWindow.SetPresenter(presenter);
        AppWindow.IsShownInSwitchers = false;
        AppWindow.Hide();

        Activated += (_, e) =>
        {
            // Display changes briefly steal focus; stay open until the change finishes.
            if (e.WindowActivationState == WindowActivationState.Deactivated && !_busy)
                HideFlyout();
        };
    }

    public void ToggleFlyout()
    {
        if (AppWindow.IsVisible)
        {
            HideFlyout();
            return;
        }
        // Clicking the tray icon deactivates (hides) us first; don't immediately reopen.
        if (Environment.TickCount64 - _lastHiddenTick < 300)
            return;
        ShowFlyout();
    }

    internal void RefreshIfVisible(DisplaySnapshot snapshot)
    {
        if (AppWindow.IsVisible && !_busy)
        {
            Refresh(snapshot);
            PositionNearTray();
        }
    }

    private void HideFlyout()
    {
        if (!AppWindow.IsVisible) return;
        AppWindow.Hide();
        _lastHiddenTick = Environment.TickCount64;
    }

    private void ShowFlyout()
    {
        Native.GetCursorPos(out _anchor); // the tray icon click
        var app = (App)Application.Current;
        if (app.Snapshot is { } snapshot)
            Refresh(snapshot);
        app.RequestDisplayRefresh();
        PositionNearTray();
        AppWindow.Show();
        Activate();
        Native.SetForegroundWindow(_hwnd);
    }

    private void PositionNearTray()
    {
        Root.Measure(new Windows.Foundation.Size(360, double.PositiveInfinity));
        var scale = Native.GetDpiForWindow(_hwnd) / 96.0;
        var width = (int)Math.Ceiling(360 * scale);
        var height = (int)Math.Ceiling(Root.DesiredSize.Height * scale);

        AppWindow.ResizeClient(new Windows.Graphics.SizeInt32(width, height));
        var outer = AppWindow.Size;

        var cursor = _anchor;
        var area = DisplayArea.GetFromPoint(new Windows.Graphics.PointInt32(cursor.X, cursor.Y), DisplayAreaFallback.Nearest);
        var work = area.WorkArea;
        var margin = (int)(12 * scale);

        var (x, y) = FlyoutPlacement.Compute(cursor.X, cursor.Y, outer.Width, outer.Height,
            work.X, work.Y, work.Width, work.Height, margin);

        AppWindow.Move(new Windows.Graphics.PointInt32(x, y));
    }

    private void Refresh(DisplaySnapshot snapshot)
    {
        _refreshing = true;
        try
        {
            var monitors = snapshot.Monitors;
            var activeCount = monitors.Count(m => m.IsActive);

            MonitorList.Children.Clear();
            for (var index = 0; index < monitors.Count; index++)
            {
                var m = monitors[index];
                MonitorList.Children.Add(BuildMonitorRow(m, canDisable: !(m.IsActive && activeCount <= 1),
                    hotkey: ((App)Application.Current).GetMonitorHotkey(m.Identity)));
            }

            var topology = snapshot.Topology;
            Mark(PcOnlyButton, topology == DisplayTopology.PcScreenOnly);
            Mark(DuplicateButton, topology == DisplayTopology.Duplicate);
            Mark(ExtendButton, topology == DisplayTopology.Extend);
            Mark(SecondOnlyButton, topology == DisplayTopology.SecondScreenOnly);
        }
        finally
        {
            _refreshing = false;
        }
    }

    private static void Mark(Button button, bool current) =>
        button.Style = current ? (Style)Application.Current.Resources["AccentButtonStyle"] : null;

    private UIElement BuildMonitorRow(MonitorInfo monitor, bool canDisable, int? hotkey)
    {
        var toggle = new ToggleSwitch
        {
            IsOn = monitor.IsActive,
            IsEnabled = canDisable,
            OnContent = null,
            OffContent = null,
            MinWidth = 0,
            UseSystemFocusVisuals = false,
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Center,
        };

        // The switch control is wider than its visible 40x20 pill, so draw the focus ring ourselves, sized to the pill.
        var ring = new Border
        {
            Width = 46,
            Height = 26,
            Margin = new Thickness(-3, 0, 0, 0),
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Center,
            CornerRadius = new CornerRadius(13),
            BorderThickness = new Thickness(2),
            BorderBrush = (Brush)Application.Current.Resources["TextFillColorPrimaryBrush"],
            IsHitTestVisible = false,
            Visibility = Visibility.Collapsed,
        };
        toggle.GotFocus += (_, _) =>
            ring.Visibility = toggle.FocusState is FocusState.Keyboard or FocusState.Programmatic
                ? Visibility.Visible : Visibility.Collapsed;
        toggle.LostFocus += (_, _) => ring.Visibility = Visibility.Collapsed;

        var toggleHost = new Grid { VerticalAlignment = VerticalAlignment.Center };
        toggleHost.Children.Add(toggle);
        toggleHost.Children.Add(ring);
        toggle.Toggled += async (_, _) =>
        {
            if (_refreshing || _busy) return;
            var enable = toggle.IsOn;
            await RunAsync(() => App.SetMonitorEnabled(monitor.Identity, enable));
        };

        var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        text.Children.Add(new TextBlock { Text = monitor.Name, TextTrimming = TextTrimming.CharacterEllipsis });
        text.Children.Add(new TextBlock
        {
            Text = hotkey is { } key
                ? $"{monitor.Detail} · Alt+{key}"
                : monitor.Detail,
            Style = (Style)Application.Current.Resources["CaptionTextBlockStyle"],
            Foreground = (Brush)Application.Current.Resources["TextFillColorSecondaryBrush"],
            TextWrapping = TextWrapping.Wrap,
        });

        var icon = new FontIcon
        {
            Glyph = monitor.IsInternal ? "\uE7F8" : "\uE7F4", // laptop / desktop
            FontSize = 20,
            Margin = new Thickness(0, 0, 12, 0),
        };

        var grid = new Grid { Padding = new Thickness(12, 8, 8, 8) };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Grid.SetColumn(text, 1);
        Grid.SetColumn(toggleHost, 2);
        grid.Children.Add(icon);
        grid.Children.Add(text);
        grid.Children.Add(toggleHost);

        return new Border
        {
            Child = grid,
            CornerRadius = new CornerRadius(6),
            Background = (Brush)Application.Current.Resources["CardBackgroundFillColorDefaultBrush"],
            BorderBrush = (Brush)Application.Current.Resources["CardStrokeColorDefaultBrush"],
            BorderThickness = new Thickness(1),
        };
    }

    private async void OnTopologyClick(object sender, RoutedEventArgs e)
    {
        if (_busy || sender is not Button { Tag: string tag }) return;
        var topology = Enum.Parse<DisplayTopology>(tag);
        await RunAsync(() => DisplayManager.SetTopology(topology));
    }

    private async Task RunAsync(Func<bool> action)
    {
        _busy = true;
        Root.Opacity = 0.5;
        Root.IsHitTestVisible = false;
        try
        {
            if (!await App.DisplayOperations.RunAsync(action))
                App.Log("Display change was rejected by Windows");
        }
        catch (Exception ex)
        {
            App.Log($"Display change failed: {ex}");
        }
        finally
        {
            _busy = false;
            Root.Opacity = 1;
            Root.IsHitTestVisible = true;
        }
        ((App)Application.Current).RequestDisplayRefresh();
        PositionNearTray();
        AppWindow.Show();
        Activate();
        Native.SetForegroundWindow(_hwnd);
    }

    private async void OnOpenSettings(object sender, RoutedEventArgs e)
    {
        HideFlyout();
        await Windows.System.Launcher.LaunchUriAsync(new Uri("ms-settings:display"));
    }
}
