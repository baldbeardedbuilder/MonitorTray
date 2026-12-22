using Windows.ApplicationModel;
using Windows.ApplicationModel.Activation;
using Windows.Foundation;
using Windows.Foundation.Collections;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Data;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Navigation;
using Microsoft.UI.Xaml.Shapes;

// To learn more about WinUI, the WinUI project structure,
// and more about our project templates, see: http://aka.ms/winui-project-info.

namespace MonitorTray;

/// <summary>
/// Provides application-specific behavior to supplement the default Application class.
/// </summary>
public partial class App : Application
{
    private MainWindow? _window;
    private TrayIcon? _tray;
    private DisplaySnapshot? _snapshot;
    private int _refreshVersion;
    private bool _refreshRunning;
    private bool _exiting;
    internal static DisplayOperations DisplayOperations { get; } = new();
    
    /// <summary>
    /// Initializes the singleton application object.  This is the first line of authored code
    /// executed, and as such is the logical equivalent of main() or WinMain().
    /// </summary>
    public App()
    {
        InitializeComponent();
        UnhandledException += (_, e) => Log($"UnhandledException: {e.Exception}");
    }

    public static void Log(string message) =>
        File.AppendAllText(System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "MonitorTray.log"),
            $"{DateTime.Now:HH:mm:ss.fff} {message}\n");

    /// <summary>
    /// Invoked when the application is launched.
    /// </summary>
    /// <param name="args">Details about the launch request and process.</param>
    protected override void OnLaunched(Microsoft.UI.Xaml.LaunchActivatedEventArgs args)
    {
        var window = new MainWindow();
        _window = window;

        _tray = new TrayIcon(System.IO.Path.Combine(AppContext.BaseDirectory, "Assets", "AppIcon.ico"), "Monitor Tray");
        _tray.Clicked += () => window.ToggleFlyout();
        _tray.DisplayChanged += RequestDisplayRefresh;
        _tray.MonitorHotkeyPressed += monitor => _ = ToggleMonitorAsync(monitor);
        _tray.ExitRequested += () =>
        {
            _exiting = true;
            _tray.Dispose();
            Exit();
        };
        _tray.StartupToggleRequested += () => _ = ToggleStartupAsync();
        RequestDisplayRefresh();
        _ = RefreshStartupStateAsync();
    }

    internal DisplaySnapshot? Snapshot => _snapshot;

    internal void RequestDisplayRefresh()
    {
        _refreshVersion++;
        if (!_refreshRunning)
            _ = RefreshDisplaysAsync();
    }

    private async Task RefreshDisplaysAsync()
    {
        _refreshRunning = true;
        try
        {
            while (!_exiting)
            {
                var version = _refreshVersion;
                await Task.Delay(100);
                if (version != _refreshVersion) continue;

                DisplaySnapshot? snapshot;
                try
                {
                    snapshot = await Task.Run(DisplayManager.GetSnapshot);
                }
                catch (Exception ex)
                {
                    Log($"Display enumeration failed: {ex}");
                    snapshot = null;
                }
                if (_exiting) return;
                if (version != _refreshVersion) continue;
                if (snapshot is null)
                {
                    await Task.Delay(1000);
                    continue;
                }

                _snapshot = snapshot;
                _tray?.RegisterMonitorHotkeys(snapshot.Monitors);
                _window?.RefreshIfVisible(snapshot);
                return;
            }
        }
        finally
        {
            _refreshRunning = false;
        }
    }

    internal int? GetMonitorHotkey(MonitorIdentity monitor) => _tray?.GetMonitorHotkey(monitor);

    internal static bool SetMonitorEnabled(MonitorIdentity identity, bool? enabled, bool allowTopologyFallback = true)
    {
        var snapshot = DisplayManager.GetSnapshot();
        if (snapshot is null) return false;
        var monitor = snapshot.Monitors.FirstOrDefault(m => m.Identity == identity);
        return monitor is null || (enabled is { } value && monitor.IsActive == value) ||
            DisplayManager.SetMonitorEnabled(monitor, enabled ?? !monitor.IsActive, allowTopologyFallback);
    }

    private async Task ToggleMonitorAsync(MonitorIdentity monitor)
    {
        try
        {
            if (!await DisplayOperations.RunAsync(() => SetMonitorEnabled(monitor, null, allowTopologyFallback: false)))
                Log("Display change was rejected by Windows");
        }
        catch (Exception ex)
        {
            Log($"Display change failed: {ex}");
        }
        RequestDisplayRefresh();
    }

    private const string StartupTaskId = "MonitorTrayStartup";

    private async Task RefreshStartupStateAsync()
    {
        try
        {
            var task = await StartupTask.GetAsync(StartupTaskId);
            _tray!.StartupAvailable = task.State is not (StartupTaskState.DisabledByPolicy or StartupTaskState.EnabledByPolicy);
            _tray.StartupEnabled = task.State is StartupTaskState.Enabled or StartupTaskState.EnabledByPolicy;
        }
        catch (Exception)
        {
            // No package identity (e.g. running unpackaged): startup registration isn't available.
            _tray!.StartupAvailable = false;
        }
    }

    private async Task ToggleStartupAsync()
    {
        try
        {
            var task = await StartupTask.GetAsync(StartupTaskId);
            if (task.State == StartupTaskState.Enabled)
                task.Disable();
            else if (await task.RequestEnableAsync() == StartupTaskState.DisabledByUser)
                await Windows.System.Launcher.LaunchUriAsync(new Uri("ms-settings:startupapps")); // user must re-allow it there
        }
        catch (Exception ex)
        {
            Log($"Could not change startup setting: {ex.Message}");
        }
        await RefreshStartupStateAsync();
    }
}
