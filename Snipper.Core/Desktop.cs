using System.Runtime.InteropServices;
using System.Text;
using System.Windows;

namespace Snipper.Core;

/// <summary>A monitor or window with its bounds in physical desktop pixels.</summary>
public sealed record DesktopItem(nint Handle, string Title, Int32Rect Bounds)
{
    public bool Contains(int x, int y) =>
        x >= Bounds.X && y >= Bounds.Y && x < Bounds.X + Bounds.Width && y < Bounds.Y + Bounds.Height;
}

public static class Desktop
{
    public static List<DesktopItem> Monitors()
    {
        var list = new List<DesktopItem>();
        EnumDisplayMonitors(0, 0, (monitor, _, ref r, _) =>
        {
            list.Add(new(monitor, $"Display {list.Count + 1}", r.ToRect()));
            return true;
        }, 0);
        return list;
    }

    /// <summary>The part of a monitor that the taskbar leaves free.</summary>
    public static Int32Rect WorkArea(DesktopItem monitor)
    {
        var info = new MONITORINFO { Size = Marshal.SizeOf<MONITORINFO>() };
        return GetMonitorInfoW(monitor.Handle, ref info) ? info.Work.ToRect() : monitor.Bounds;
    }

    /// <summary>Windows a user would recognise as open, topmost first.</summary>
    public static List<DesktopItem> Windows()
    {
        var list = new List<DesktopItem>();
        EnumWindows((hwnd, _) =>
        {
            if (!IsWindowVisible(hwnd) || IsIconic(hwnd)) return true;
            if ((GetWindowLongW(hwnd, GWL_EXSTYLE) & (WS_EX_TOOLWINDOW | WS_EX_TRANSPARENT)) != 0) return true;
            if (DwmGetWindowAttribute(hwnd, DWMWA_CLOAKED, out int cloaked, 4) == 0 && cloaked != 0) return true;
            GetWindowThreadProcessId(hwnd, out int pid);
            if (pid == Environment.ProcessId) return true;
            var title = new StringBuilder(256);
            GetWindowTextW(hwnd, title, title.Capacity);
            if (title.Length == 0 || ClassName(hwnd) is "Progman" or "WorkerW") return true;
            // Not GetWindowRect: that includes the invisible resize borders.
            if (DwmGetWindowAttribute(hwnd, DWMWA_EXTENDED_FRAME_BOUNDS, out RECT r, 16) != 0) return true;
            var bounds = r.ToRect();
            if (!bounds.IsEmpty) list.Add(new(hwnd, title.ToString(), bounds));
            return true;
        }, 0);
        return list;
    }

    public static (int X, int Y) CursorPosition()
    {
        GetCursorPos(out var p);
        return (p.X, p.Y);
    }

    static string ClassName(nint hwnd)
    {
        var s = new StringBuilder(64);
        GetClassNameW(hwnd, s, s.Capacity);
        return s.ToString();
    }

    const int GWL_EXSTYLE = -20, WS_EX_TRANSPARENT = 0x20, WS_EX_TOOLWINDOW = 0x80;
    const int DWMWA_EXTENDED_FRAME_BOUNDS = 9, DWMWA_CLOAKED = 14;

    [StructLayout(LayoutKind.Sequential)]
    struct RECT
    {
        public int Left, Top, Right, Bottom;
        public readonly Int32Rect ToRect() => new(Left, Top, Math.Max(0, Right - Left), Math.Max(0, Bottom - Top));
    }

    [StructLayout(LayoutKind.Sequential)]
    struct POINT { public int X, Y; }

    [StructLayout(LayoutKind.Sequential)]
    struct MONITORINFO { public int Size; public RECT Monitor, Work; public int Flags; }

    delegate bool MonitorProc(nint monitor, nint hdc, ref RECT r, nint data);
    delegate bool WindowProc(nint hwnd, nint data);

    [DllImport("user32")] static extern bool EnumDisplayMonitors(nint hdc, nint clip, MonitorProc proc, nint data);
    [DllImport("user32")] static extern bool GetMonitorInfoW(nint monitor, ref MONITORINFO info);
    [DllImport("user32")] static extern bool EnumWindows(WindowProc proc, nint data);
    [DllImport("user32")] static extern bool IsWindowVisible(nint hwnd);
    [DllImport("user32")] static extern bool IsIconic(nint hwnd);
    [DllImport("user32")] static extern int GetWindowLongW(nint hwnd, int index);
    [DllImport("user32")] static extern int GetWindowThreadProcessId(nint hwnd, out int pid);
    [DllImport("user32", CharSet = CharSet.Unicode)] static extern int GetWindowTextW(nint hwnd, StringBuilder s, int max);
    [DllImport("user32", CharSet = CharSet.Unicode)] static extern int GetClassNameW(nint hwnd, StringBuilder s, int max);
    [DllImport("user32")] static extern bool GetCursorPos(out POINT p);
    [DllImport("dwmapi")] static extern int DwmGetWindowAttribute(nint hwnd, int attr, out int value, int size);
    [DllImport("dwmapi")] static extern int DwmGetWindowAttribute(nint hwnd, int attr, out RECT value, int size);
}
