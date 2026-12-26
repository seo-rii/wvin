using System.ComponentModel;
using System.Runtime.InteropServices;

namespace Wvin.App;

/// <summary>Notification-area icon with its own hidden window. WinUI has no built-in one.</summary>
internal sealed class TrayIcon : IDisposable
{
    private const uint Callback = 0x8001;
    private const int Open = 1, Toggle = 2, Quit = 3, Quick = 4, Login = 5, Display = 6;

    private readonly Action click, open, quick, toggle, startup, exit, display;
    private readonly Func<bool> isEnabled;
    private readonly WindowProcedure procedure; // keeps the native callback alive
    private readonly uint taskbarCreated = RegisterWindowMessageW("TaskbarCreated");
    private readonly nint window, icon;
    private string tip = "wvin";

    public TrayIcon(Action click, Action open, Action quick, Action display, Action toggle, Action startup, Func<bool> isEnabled, Action exit)
    {
        this.click = click;
        this.quick = quick;
        this.display = display;
        this.startup = startup;
        (this.open, this.toggle, this.isEnabled, this.exit) = (open, toggle, isEnabled, exit);
        procedure = OnMessage;
        nint module = GetModuleHandleW(null);
        var type = new WindowClass
        {
            Size = (uint)Marshal.SizeOf<WindowClass>(),
            Procedure = Marshal.GetFunctionPointerForDelegate(procedure),
            Instance = module,
            Name = "wvin-tray"
        };
        RegisterClassExW(type);
        // A hidden top-level window: message-only windows miss the TaskbarCreated broadcast.
        window = CreateWindowExW(0, type.Name, "wvin", 0, 0, 0, 0, 0, 0, 0, module, 0);
        if (window == 0)
            throw new Win32Exception();
        icon = DrawIcon();
        Notify(0);
    }

    public void SetTip(string text)
    {
        tip = text.Length > 127 ? text[..127] : text;
        Notify(1);
    }

    public void Dispose()
    {
        Notify(2);
        DestroyWindow(window);
        DestroyIcon(icon);
    }

    private void Notify(uint action)
    {
        var data = new NotifyData
        {
            Size = (uint)Marshal.SizeOf<NotifyData>(),
            Window = window,
            Id = 1,
            Flags = 7, // message, icon, tip
            Message = Callback,
            Icon = icon,
            Tip = tip,
            Info = "",
            InfoTitle = ""
        };
        Shell_NotifyIconW(action, ref data);
    }

    private nint OnMessage(nint hwnd, uint message, nint w, nint l)
    {
        if (message == Callback && (uint)l == 0x0202) // left click
            click();
        else if (message == Callback && (uint)l == 0x0205) // right click
            ShowMenu();
        else if (message == taskbarCreated)
            Notify(0); // Explorer restarted
        else
            return DefWindowProcW(hwnd, message, w, l);
        return 0;
    }

    private void ShowMenu()
    {
        nint menu = CreatePopupMenu();
        AppendMenuW(menu, 0, Quick, "빠른 설정");
        AppendMenuW(menu, 0, Display, "파형 디스플레이");
        AppendMenuW(menu, 0, Open, "전체 창 열기");
        AppendMenuW(menu, isEnabled() ? 8u : 0u, Toggle, "보정 사용");
        AppendMenuW(menu, Startup.IsEnabled ? 8u : 0u, Login, "로그인할 때 시작");
        AppendMenuW(menu, 0x800, 0, null);
        AppendMenuW(menu, 0, Quit, "종료");
        GetCursorPos(out var at);
        SetForegroundWindow(window); // otherwise the menu does not close on an outside click
        int choice = TrackPopupMenu(menu, 0x0100 | 0x0002, at.X, at.Y, 0, window, 0);
        DestroyMenu(menu);
        (choice switch { Quick => quick, Display => display, Open => open, Toggle => toggle, Login => startup, Quit => exit, _ => null })?.Invoke();
    }

    // Three rounded bars, drawn at run time so no image asset is needed.
    private static nint DrawIcon()
    {
        const int size = 32;
        var pixels = new byte[size * size * 4];
        var mask = new byte[size * size / 8];
        Array.Fill(mask, (byte)0xFF); // Keep the background transparent on non-alpha render paths too.
        foreach (var (left, top, bottom) in new[] { (4, 13, 25), (13, 5, 27), (22, 10, 21) })
            for (int y = top; y <= bottom; y++)
                for (int x = left; x < left + 6; x++)
                {
                    bool corner = (y == top || y == bottom) && (x == left || x == left + 5);
                    if (corner)
                        continue;
                    int at = (y * size + x) * 4;
                    mask[(y * size + x) / 8] &= (byte)~(0x80 >> (x % 8));
                    (pixels[at], pixels[at + 1], pixels[at + 2], pixels[at + 3]) = (0x9A, 0xB4, 0x2F, 0xFF); // BGRA teal
                }
        return CreateIcon(GetModuleHandleW(null), size, size, 1, 32, mask, pixels);
    }

    private delegate nint WindowProcedure(nint hwnd, uint message, nint w, nint l);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct WindowClass
    {
        public uint Size, Style;
        public nint Procedure;
        public int ClassExtra, WindowExtra;
        public nint Instance, Icon, Cursor, Background;
        public string? Menu;
        public string Name;
        public nint SmallIcon;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct NotifyData
    {
        public uint Size;
        public nint Window;
        public uint Id, Flags, Message;
        public nint Icon;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Tip;
        public uint State, StateMask;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] public string Info;
        public uint Version;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)] public string InfoTitle;
        public uint InfoFlags;
        public Guid Item;
        public nint BalloonIcon;
    }

    private struct Point { public int X, Y; }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] private static extern bool Shell_NotifyIconW(uint action, ref NotifyData data);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] private static extern nint GetModuleHandleW(string? name);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern uint RegisterWindowMessageW(string name);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern ushort RegisterClassExW(in WindowClass type);
    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern nint CreateWindowExW(uint extended, string type, string title, uint style, int x, int y, int width,
        int height, nint parent, nint menu, nint instance, nint parameter);
    [DllImport("user32.dll")] private static extern nint DefWindowProcW(nint hwnd, uint message, nint w, nint l);
    [DllImport("user32.dll")] private static extern bool DestroyWindow(nint hwnd);
    [DllImport("user32.dll")] private static extern nint CreateIcon(nint instance, int width, int height, byte planes, byte bits, byte[] and, byte[] xor);
    [DllImport("user32.dll")] private static extern bool DestroyIcon(nint icon);
    [DllImport("user32.dll")] private static extern nint CreatePopupMenu();
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern bool AppendMenuW(nint menu, uint flags, nint id, string? text);
    [DllImport("user32.dll")] private static extern bool DestroyMenu(nint menu);
    [DllImport("user32.dll")] private static extern int TrackPopupMenu(nint menu, uint flags, int x, int y, int reserved, nint hwnd, nint rectangle);
    [DllImport("user32.dll")] private static extern bool GetCursorPos(out Point point);
    [DllImport("user32.dll")] private static extern bool SetForegroundWindow(nint hwnd);
}
