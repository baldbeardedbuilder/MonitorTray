using System.Runtime.InteropServices;
using static MonitorTray.Native;

namespace MonitorTray;

internal sealed class TrayIcon : IDisposable
{
    private const uint CallbackMessage = WM_USER + 1;
    private const uint MenuExit = 1;
    private const uint MenuStartup = 2;
    private const string ClassName = "MonitorTrayMessageWindow";

    private readonly WndProc _wndProc; // keep a reference so the delegate isn't collected
    private readonly uint _taskbarCreated;
    private readonly string _tooltip;
    private readonly IntPtr _hwnd;
    private IntPtr _icon;

    public event Action? Clicked;
    public event Action? DisplayChanged;
    public event Action? ExitRequested;
    public event Action? StartupToggleRequested;
    public event Action<int>? MonitorHotkeyPressed;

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

        var size = GetSystemMetrics(49); // SM_CXSMICON
        _icon = LoadImage(IntPtr.Zero, iconPath, 1, size, size, 0x10); // IMAGE_ICON, LR_LOADFROMFILE
        Add();

        for (var i = 0; i < MonitorHotkeys.Count; i++)
            if (!RegisterHotKey(_hwnd, i + 1, MonitorHotkeys.Modifiers, MonitorHotkeys.VirtualKey(i)))
                App.Log($"Could not register {MonitorHotkeys.Label(i)}; another app may already be using it");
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

    private IntPtr HandleMessage(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam)
    {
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
        if (msg == WM_HOTKEY)
        {
            var index = (int)wParam.ToInt64() - 1;
            if (index >= 0 && index < MonitorHotkeys.Count)
                MonitorHotkeyPressed?.Invoke(index);
            return IntPtr.Zero;
        }
        if (msg == WM_DISPLAYCHANGE)
        {
            DisplayChanged?.Invoke();
            return IntPtr.Zero;
        }
        return DefWindowProc(hWnd, msg, wParam, lParam);
    }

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
        for (var i = 0; i < MonitorHotkeys.Count; i++)
            UnregisterHotKey(_hwnd, i + 1);
        var data = CreateData();
        Shell_NotifyIcon(NIM_DELETE, ref data);
        if (_icon != IntPtr.Zero) { DestroyIcon(_icon); _icon = IntPtr.Zero; }
        DestroyWindow(_hwnd);
    }
}
