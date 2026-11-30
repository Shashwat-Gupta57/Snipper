using System.Runtime.InteropServices;
using System.Windows.Input;
using System.Windows.Threading;

namespace Snipper.App;

/// <summary>
/// Sees key presses before Windows and other apps act on them. Keys are only compared, never stored.
/// Runs on its own thread: if the hook answers slowly, typing lags everywhere and Windows drops the hook.
/// </summary>
sealed class KeyHook : IDisposable
{
    readonly Func<Hotkey, bool> handle;
    readonly HookProc proc; // a field, so the callback isn't garbage collected
    readonly Dispatcher dispatcher;
    int swallowed;

    public bool Installed { get; private set; }

    /// <param name="handle">Called on the hook thread; returns true to keep the press from everyone else.</param>
    public KeyHook(Func<Hotkey, bool> handle)
    {
        this.handle = handle;
        proc = OnKey;
        Dispatcher? d = null;
        using var ready = new ManualResetEventSlim();
        new Thread(() =>
        {
            nint hook = SetWindowsHookExW(13 /* WH_KEYBOARD_LL */, proc, GetModuleHandleW(0), 0);
            Installed = hook != 0;
            d = Dispatcher.CurrentDispatcher;
            ready.Set();
            Dispatcher.Run();
            UnhookWindowsHookEx(hook);
        }) { IsBackground = true, Priority = ThreadPriority.Highest, Name = "Keyboard hook" }.Start();
        ready.Wait();
        dispatcher = d!;
    }

    nint OnKey(int code, nint message, nint data)
    {
        if (code >= 0)
        {
            int vk = Marshal.ReadInt32(data);
            bool down = message is 0x100 or 0x104; // WM_KEYDOWN, WM_SYSKEYDOWN
            if (vk == swallowed)
            {
                if (!down) swallowed = 0;
                return 1; // auto-repeat and release of a press we kept
            }
            if (down && Pressed(vk) is { } hotkey && handle(hotkey))
            {
                swallowed = vk;
                // Windows saw the modifier but not the key; without another key in between, releasing it opens Start or a menu.
                if ((hotkey.Modifiers & (ModifierKeys.Windows | ModifierKeys.Alt)) != 0)
                {
                    keybd_event(0xE8, 0, 0, 0); // unassigned key
                    keybd_event(0xE8, 0, 2, 0);
                }
                return 1;
            }
        }
        return CallNextHookEx(0, code, message, data);
    }

    static Hotkey? Pressed(int vk)
    {
        var key = KeyInterop.KeyFromVirtualKey(vk);
        if (key is Key.None or Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt
            or Key.LeftShift or Key.RightShift or Key.LWin or Key.RWin) return null;
        var m = ModifierKeys.None;
        if (Down(0x11)) m |= ModifierKeys.Control;
        if (Down(0x12)) m |= ModifierKeys.Alt;
        if (Down(0x10)) m |= ModifierKeys.Shift;
        if (Down(0x5B) || Down(0x5C)) m |= ModifierKeys.Windows;
        return new(m, key);
    }

    static bool Down(int vk) => GetAsyncKeyState(vk) < 0;

    public void Dispose() => dispatcher.InvokeShutdown();

    delegate nint HookProc(int code, nint message, nint data);
    [DllImport("user32")] static extern nint SetWindowsHookExW(int id, HookProc proc, nint module, int thread);
    [DllImport("user32")] static extern bool UnhookWindowsHookEx(nint hook);
    [DllImport("user32")] static extern nint CallNextHookEx(nint hook, int code, nint message, nint data);
    [DllImport("user32")] static extern short GetAsyncKeyState(int vk);
    [DllImport("user32")] static extern void keybd_event(byte vk, byte scan, int flags, nint extra);
    [DllImport("kernel32")] static extern nint GetModuleHandleW(nint name);
}
