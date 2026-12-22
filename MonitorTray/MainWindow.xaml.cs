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

    public void RefreshIfVisible()
    {
        if (AppWindow.IsVisible && !_busy)
            Refresh();
    }

    public async Task ToggleMonitorAsync(int index)
    {
        if (_busy) return;
        var monitors = DisplayManager.GetMonitors();
        if (MonitorHotkeys.Toggle(monitors.Select(m => m.IsActive).ToList(), index) is not { } enable)
            return;
        var monitor = monitors[index];
        await RunAsync(() => DisplayManager.SetMonitorEnabled(monitor, enable));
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
        Refresh();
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

    private void Refresh()
    {
        _refreshing = true;
        try
        {
            var monitors = DisplayManager.GetMonitors();
            var activeCount = monitors.Count(m => m.IsActive);

            MonitorList.Children.Clear();
            for (var i = 0; i < monitors.Count; i++)
                MonitorList.Children.Add(BuildMonitorRow(monitors[i], i, canDisable: !(monitors[i].IsActive && activeCount <= 1)));

            var topology = DisplayManager.GetTopology();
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

    private UIElement BuildMonitorRow(MonitorInfo monitor, int index, bool canDisable)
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
            await RunAsync(() => DisplayManager.SetMonitorEnabled(monitor, enable));
        };

        var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        text.Children.Add(new TextBlock { Text = monitor.Name, TextTrimming = TextTrimming.CharacterEllipsis });
        text.Children.Add(new TextBlock
        {
            Text = monitor.Detail,
            Style = (Style)Application.Current.Resources["CaptionTextBlockStyle"],
            Foreground = (Brush)Application.Current.Resources["TextFillColorSecondaryBrush"],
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

        var row = new Border
        {
            Child = grid,
            CornerRadius = new CornerRadius(6),
            Background = (Brush)Application.Current.Resources["CardBackgroundFillColorDefaultBrush"],
            BorderBrush = (Brush)Application.Current.Resources["CardStrokeColorDefaultBrush"],
            BorderThickness = new Thickness(1),
        };
        if (index < MonitorHotkeys.Count)
        {
            ToolTipService.SetToolTip(row, $"Toggle with {MonitorHotkeys.Label(index)}");
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetHelpText(toggle, $"Shortcut: {MonitorHotkeys.Label(index)}");
        }
        return row;
    }

    private async void OnTopologyClick(object sender, RoutedEventArgs e)
    {
        if (_busy || sender is not Button { Tag: string tag }) return;
        var topology = Enum.Parse<DisplayTopology>(tag);
        await RunAsync(() => DisplayManager.SetTopology(topology));
    }

    private async Task RunAsync(Func<bool> action)
    {
        var wasVisible = AppWindow.IsVisible;
        _busy = true;
        Root.Opacity = 0.5;
        Root.IsHitTestVisible = false;
        try
        {
            if (!await Task.Run(action))
                App.Log("Display change was rejected by Windows");
            await Task.Delay(500); // let the display stack settle before re-querying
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
        if (!wasVisible && !AppWindow.IsVisible) return; // a hotkey changed things while the flyout stayed closed
        Refresh();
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
