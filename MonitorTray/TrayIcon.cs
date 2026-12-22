using System.Runtime.InteropServices;
using static MonitorTray.Native;

namespace MonitorTray;

internal sealed class TrayIcon : IDisposable
{
    private const uint CallbackMessage = WM_USER + 1;
    private const uint MenuExit = 1;
    private const uint MenuStartup = 2;
    private const string ClassName = "MonitorTrayMessageWindow";
    private static readonly Guid MonitorInterface = new("e6f07b5f-ee97-4a90-b076-33f57bf4eaa7");

    private readonly WndProc _wndProc; // keep a reference so the delegate isn't collected
    private readonly uint _taskbarCreated;
    private readonly string _tooltip;
    private readonly IntPtr _hwnd;
    private readonly IntPtr _deviceNotification;
    private IntPtr _icon;
    private readonly MonitorHotkeyAssignments _hotkeys = new();

    public event Action? Clicked;
    public event Action? DisplayChanged;
    public event Action? ExitRequested;
    public event Action? StartupToggleRequested;
    public event Action<MonitorIdentity>? MonitorHotkeyPressed;

    public bool StartupAvailable { get; set; }
    public bool StartupEnabled { get; set; }

    public TrayIcon(string iconPath, string tooltip)
    {
        _tooltip = tooltip;
        _wndProc = HandleMessage;
        _taskbarCreated = RegisterWindowMessage("TaskbarCreated");

        var wc = new WNDCLASSEX
        {
            cbSize = (uint)Marshal.SizeOf<WNDCLASSEX>(),
            lpfnWndProc = _wndProc,
            hInstance = GetModuleHandle(null),
            lpszClassName = ClassName,
        };
        RegisterClassEx(ref wc);
        _hwnd = CreateWindowEx(0, ClassName, ClassName, 0, 0, 0, 0, 0, IntPtr.Zero, IntPtr.Zero, wc.hInstance, IntPtr.Zero);

        var filter = new DEV_BROADCAST_DEVICEINTERFACE
        {
            Size = (uint)Marshal.SizeOf<DEV_BROADCAST_DEVICEINTERFACE>(),
            DeviceType = DBT_DEVTYP_DEVICEINTERFACE,
            ClassGuid = MonitorInterface,
        };
        _deviceNotification = RegisterDeviceNotification(_hwnd, ref filter, 0);

        var size = GetSystemMetrics(49); // SM_CXSMICON
        _icon = LoadImage(IntPtr.Zero, iconPath, 1, size, size, 0x10); // IMAGE_ICON, LR_LOADFROMFILE
        Add();
    }

    private NOTIFYICONDATA CreateData() => new()
    {
        cbSize = (uint)Marshal.SizeOf<NOTIFYICONDATA>(),
        hWnd = _hwnd,
        uID = 1,
        uFlags = NIF_MESSAGE | NIF_ICON | NIF_TIP,
        uCallbackMessage = CallbackMessage,
        hIcon = _icon,
        szTip = _tooltip,
        szInfo = "",
        szInfoTitle = "",
    };

    private void Add()
    {
        var data = CreateData();
        Shell_NotifyIcon(NIM_ADD, ref data);
    }

    public void RegisterMonitorHotkeys(IReadOnlyList<MonitorInfo> monitors)
    {
        _hotkeys.Update(MonitorHotkeys.EligibleMonitors(monitors.Select(m => (m.Identity, m.IsActive)).ToArray()),
            (id, digit) => RegisterHotKey(_hwnd, id, MOD_ALT | MOD_NOREPEAT, (uint)(0x30 + digit)),
            id => UnregisterHotKey(_hwnd, id));
    }

    public int? GetMonitorHotkey(MonitorIdentity monitor) => _hotkeys.ShortcutFor(monitor);

    private IntPtr HandleMessage(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam)
    {
        if (msg == WM_HOTKEY)
        {
            if (_hotkeys.MonitorFor(wParam.ToInt32()) is { } monitor)
                MonitorHotkeyPressed?.Invoke(monitor);
            return IntPtr.Zero;
        }
        if (msg == CallbackMessage)
        {
            switch ((uint)(lParam.ToInt64() & 0xFFFF))
            {
                case WM_LBUTTONUP:
                    Clicked?.Invoke();
                    break;
                case WM_RBUTTONUP:
                    ShowContextMenu();
                    break;
            }
            return IntPtr.Zero;
        }
        if (msg == _taskbarCreated)
        {
            Add(); // Explorer restarted
            return IntPtr.Zero;
        }
        if (msg == WM_DISPLAYCHANGE || (msg == WM_DEVICECHANGE &&
            (wParam.ToInt64() is DBT_DEVICEARRIVAL or DBT_DEVICEREMOVECOMPLETE) && IsMonitorNotification(lParam)))
        {
            DisplayChanged?.Invoke();
            return IntPtr.Zero;
        }
        return DefWindowProc(hWnd, msg, wParam, lParam);
    }

    private static bool IsMonitorNotification(IntPtr data) =>
        data != IntPtr.Zero && Marshal.ReadInt32(data) >= 28 &&
        (uint)Marshal.ReadInt32(data, 4) == DBT_DEVTYP_DEVICEINTERFACE &&
        Marshal.PtrToStructure<Guid>(IntPtr.Add(data, 12)) == MonitorInterface;

    private void ShowContextMenu()
    {
        GetCursorPos(out var pt);
        var menu = CreatePopupMenu();
        const uint MF_CHECKED = 0x8, MF_GRAYED = 0x1, MF_SEPARATOR = 0x800;
        AppendMenu(menu, (StartupEnabled ? MF_CHECKED : 0) | (StartupAvailable ? 0 : MF_GRAYED),
            (UIntPtr)MenuStartup, "Start with Windows");
        AppendMenu(menu, MF_SEPARATOR, UIntPtr.Zero, "");
        AppendMenu(menu, 0, (UIntPtr)MenuExit, "Exit Monitor Tray");
        SetForegroundWindow(_hwnd);
        // TPM_RETURNCMD | TPM_RIGHTBUTTON | TPM_BOTTOMALIGN
        var cmd = TrackPopupMenuEx(menu, 0x0100 | 0x0002 | 0x0020, pt.X, pt.Y, _hwnd, IntPtr.Zero);
        DestroyMenu(menu);
        if (cmd == MenuExit)
            ExitRequested?.Invoke();
        else if (cmd == MenuStartup)
            StartupToggleRequested?.Invoke();
    }

    public void Dispose()
    {
        _hotkeys.Clear(id => UnregisterHotKey(_hwnd, id));
        if (_deviceNotification != IntPtr.Zero)
            UnregisterDeviceNotification(_deviceNotification);
        var data = CreateData();
        Shell_NotifyIcon(NIM_DELETE, ref data);
        if (_icon != IntPtr.Zero) { DestroyIcon(_icon); _icon = IntPtr.Zero; }
        DestroyWindow(_hwnd);
    }
}
