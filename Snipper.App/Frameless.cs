using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Shell;

namespace Snipper.App;

/// <summary>Takes away Windows' title bar. The top of the window still drags it, and corners and shadow stay.</summary>
static class Frameless
{
    public static void Apply(Window window, params UIElement[] buttonsInTop)
    {
        window.WindowStyle = WindowStyle.None;
        WindowChrome.SetWindowChrome(window, new WindowChrome
        {
            CaptionHeight = 52, ResizeBorderThickness = new(0), CornerRadius = new(0), GlassFrameThickness = new(0, 0, 0, 1), UseAeroCaptionButtons = false,
        });
        foreach (var b in buttonsInTop) WindowChrome.SetIsHitTestVisibleInChrome(b, true);
        window.SourceInitialized += (_, _) =>
        {
            int round = 2; // DWMWCP_ROUND
            DwmSetWindowAttribute(new WindowInteropHelper(window).Handle, 33 /* DWMWA_WINDOW_CORNER_PREFERENCE */, ref round, sizeof(int));
        };
    }

    [DllImport("dwmapi")] static extern int DwmSetWindowAttribute(nint hwnd, int attribute, ref int value, int size);
}
