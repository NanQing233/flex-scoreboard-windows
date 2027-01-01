using System.Runtime.InteropServices;

namespace FlexScoreboard.Services;

/// <summary>
/// Small native Win32 notification-area icon with a right-click menu (个人主页 / 设置 / 退出).
/// Kept independent of WinForms so the WinUI app keeps its own message loop and types.
/// </summary>
public sealed class TrayIcon : IDisposable
{
    private const int WmApp = 0x8000;
    private const int WmTrayIcon = WmApp + 0x12;
    private const int WmLButtonUp = 0x0202;
    private const int WmRButtonUp = 0x0205;
    private const int WmContextMenu = 0x007B;
    private const int WmCommand = 0x0111;
    private const int WmDestroy = 0x0002;
    private const int WmNull = 0x0000;
    private const int WmTaskbarCreated = 0x0C000 + 0x100;
    private const uint NimAdd = 0;
    private const uint NimModify = 1;
    private const uint NimDelete = 2;
    private const uint NifMessage = 0x1;
    private const uint NifIcon = 0x2;
    private const uint NifTip = 0x4;
    private const uint NotifyIconVersion4 = 4;
    private const uint MfString = 0;
    private const uint MfSeparator = 0x800;
    private const uint TpmRightButton = 0x0002;
    private const uint TpmReturnCmd = 0x0100;
    private const uint TpmNonNotify = 0x0080;
    private const int ImageIcon = 1;
    private const uint LrLoadFromFile = 0x0010;
    private const uint IdHome = 1001;
    private const uint IdSettings = 1002;
    private const uint IdExit = 1003;
    private const uint CallbackMessage = WmApp + 0x22;

    private readonly Action _onHome;
    private readonly Action _onSettings;
    private readonly Action _onExit;

    private IntPtr _hwnd;
    private IntPtr _icon;
    private bool _ownsIcon;
    private bool _added;
    private bool _disposed;
    private WndProcDelegate? _wndProc;
    private uint _taskbarCreatedMessage;

    public TrayIcon(Action onHome, Action onSettings, Action onExit)
    {
        _onHome = onHome;
        _onSettings = onSettings;
        _onExit = onExit;
    }

    public void Show()
    {
        if (_hwnd != IntPtr.Zero || _disposed) return;
        var className = "FlexScoreboardTrayWindow-" + Environment.ProcessId;
        _taskbarCreatedMessage = RegisterWindowMessage("TaskbarCreated");
        _wndProc = WindowProc;
        var hInstance = GetModuleHandle(null);
        var wc = new WNDCLASSEXW
        {
            cbSize = (uint)Marshal.SizeOf<WNDCLASSEXW>(),
            lpfnWndProc = Marshal.GetFunctionPointerForDelegate(_wndProc),
            hInstance = hInstance,
            lpszClassName = className,
        };
        RegisterClassExW(ref wc);
        _hwnd = CreateWindowExW(0, className, "FlexScoreboardTrayWindow", 0, 0, 0, 0, 0,
            IntPtr.Zero, IntPtr.Zero, hInstance, IntPtr.Zero);
        if (_hwnd == IntPtr.Zero) return;
        _icon = LoadIconForTray();
        AddIcon();
    }

    private IntPtr LoadIconForTray()
    {
        var ico = Path.Combine(AppContext.BaseDirectory, "Assets", "AppMark.ico");
        if (File.Exists(ico))
        {
            var cx = GetSystemMetrics(49); // SM_CXSMICON
            var cy = GetSystemMetrics(50); // SM_CYSMICON
            var handle = LoadImageW(IntPtr.Zero, ico, ImageIcon, cx > 0 ? cx : 32, cy > 0 ? cy : 32, LrLoadFromFile);
            if (handle != IntPtr.Zero)
            {
                _ownsIcon = true;
                return handle;
            }
        }

        return LoadIconW(IntPtr.Zero, new IntPtr(32512)); // IDI_APPLICATION
    }

    private void AddIcon()
    {
        if (_hwnd == IntPtr.Zero || _icon == IntPtr.Zero) return;
        var data = CreateNotifyData(NifMessage | NifIcon | NifTip);
        data.uCallbackMessage = CallbackMessage;
        data.hIcon = _icon;
        data.szTip = "Flex 查分板";
        Shell_NotifyIconW(_added ? NimModify : NimAdd, ref data);
        _added = true;
        data.uFlags = 0;
        data.uTimeoutOrVersion = NotifyIconVersion4;
        Shell_NotifyIconW(4, ref data);
    }

    private NOTIFYICONDATAW CreateNotifyData(uint flags) => new()
    {
        cbSize = (uint)Marshal.SizeOf<NOTIFYICONDATAW>(),
        hWnd = _hwnd,
        uID = 1,
        uFlags = flags,
    };

    private IntPtr WindowProc(IntPtr hwnd, uint msg, IntPtr wParam, IntPtr lParam)
    {
        if (_taskbarCreatedMessage != 0 && msg == _taskbarCreatedMessage)
        {
            _added = false;
            AddIcon();
            return IntPtr.Zero;
        }

        if (msg == CallbackMessage)
        {
            var code = (int)lParam.ToInt64() & 0xFFFF;
            if (code is WmLButtonUp)
            {
                _onHome();
                return IntPtr.Zero;
            }

            if (code is WmRButtonUp or WmContextMenu)
            {
                ShowContextMenu();
                return IntPtr.Zero;
            }
        }

        if (msg == WmDestroy)
        {
            return IntPtr.Zero;
        }

        return DefWindowProcW(hwnd, msg, wParam, lParam);
    }

    private void ShowContextMenu()
    {
        var menu = CreatePopupMenu();
        if (menu == IntPtr.Zero) return;
        try
        {
            AppendMenuW(menu, MfString, IdHome, "个人主页");
            AppendMenuW(menu, MfString, IdSettings, "设置");
            AppendMenuW(menu, MfSeparator, 0, null);
            AppendMenuW(menu, MfString, IdExit, "退出");
            GetCursorPos(out var pt);
            SetForegroundWindow(_hwnd);
            var command = TrackPopupMenuEx(menu, TpmReturnCmd | TpmRightButton | TpmNonNotify, pt.X, pt.Y, _hwnd, IntPtr.Zero);
            PostMessageW(_hwnd, WmNull, IntPtr.Zero, IntPtr.Zero);
            switch (command)
            {
                case IdHome:
                    _onHome();
                    break;
                case IdSettings:
                    _onSettings();
                    break;
                case IdExit:
                    _onExit();
                    break;
            }
        }
        finally
        {
            DestroyMenu(menu);
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        if (_added && _hwnd != IntPtr.Zero)
        {
            var data = CreateNotifyData(0);
            Shell_NotifyIconW(NimDelete, ref data);
            _added = false;
        }

        if (_hwnd != IntPtr.Zero)
        {
            DestroyWindow(_hwnd);
            _hwnd = IntPtr.Zero;
        }

        if (_ownsIcon && _icon != IntPtr.Zero)
        {
            DestroyIcon(_icon);
        }

        _icon = IntPtr.Zero;
        _wndProc = null;
    }

    private delegate IntPtr WndProcDelegate(IntPtr hwnd, uint msg, IntPtr wParam, IntPtr lParam);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct NOTIFYICONDATAW
    {
        public uint cbSize;
        public IntPtr hWnd;
        public uint uID;
        public uint uFlags;
        public uint uCallbackMessage;
        public IntPtr hIcon;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string szTip;
        public uint dwState;
        public uint dwStateMask;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)]
        public string szInfo;
        public uint uTimeoutOrVersion;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)]
        public string szInfoTitle;
        public uint dwInfoFlags;
        public Guid guidItem;
        public IntPtr hBalloonIcon;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct WNDCLASSEXW
    {
        public uint cbSize;
        public uint style;
        public IntPtr lpfnWndProc;
        public int cbClsExtra;
        public int cbWndExtra;
        public IntPtr hInstance;
        public IntPtr hIcon;
        public IntPtr hCursor;
        public IntPtr hbrBackground;
        public string? lpszMenuName;
        public string lpszClassName;
        public IntPtr hIconSm;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT
    {
        public int X;
        public int Y;
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern ushort RegisterClassExW(ref WNDCLASSEXW lpwcx);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr CreateWindowExW(int exStyle, string className, string windowName, uint style,
        int x, int y, int width, int height, IntPtr parent, IntPtr menu, IntPtr instance, IntPtr param);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr DefWindowProcW(IntPtr hwnd, uint msg, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern bool DestroyWindow(IntPtr hwnd);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern uint RegisterWindowMessage(string message);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr GetModuleHandle(string? moduleName);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr LoadImageW(IntPtr instance, string name, int type, int cx, int cy, uint flags);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr LoadIconW(IntPtr instance, IntPtr name);

    [DllImport("user32.dll")]
    private static extern bool DestroyIcon(IntPtr icon);

    [DllImport("user32.dll")]
    private static extern int GetSystemMetrics(int index);

    [DllImport("shell32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool Shell_NotifyIconW(uint message, ref NOTIFYICONDATAW data);

    [DllImport("user32.dll")]
    private static extern IntPtr CreatePopupMenu();

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern bool AppendMenuW(IntPtr menu, uint flags, nuint id, string? text);

    [DllImport("user32.dll")]
    private static extern bool DestroyMenu(IntPtr menu);

    [DllImport("user32.dll")]
    private static extern bool GetCursorPos(out POINT point);

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr hwnd);

    [DllImport("user32.dll")]
    private static extern uint TrackPopupMenuEx(IntPtr menu, uint flags, int x, int y, IntPtr hwnd, IntPtr rect);

    [DllImport("user32.dll")]
    private static extern bool PostMessageW(IntPtr hwnd, uint msg, IntPtr wParam, IntPtr lParam);
}
