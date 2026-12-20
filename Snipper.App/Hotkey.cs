using System.Runtime.InteropServices;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Threading;

namespace Snipper.App;

/// <summary>A key combination, written the same way on screen and in the settings file, e.g. "Alt+Shift+S".</summary>
public sealed record Hotkey(ModifierKeys Modifiers, Key Key)
{
    static readonly ModifierKeys[] Order = [ModifierKeys.Windows, ModifierKeys.Control, ModifierKeys.Alt, ModifierKeys.Shift];
    static readonly string File = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Snipper", "shortcut.txt");

    /// <summary>Anything else, like a bare letter, would stop that key from typing in every app.</summary>
    public bool IsValid => Key is >= Key.F1 and <= Key.F24
        || (Key != Key.None && (Modifiers & ~ModifierKeys.Shift) != 0);

    public override string ToString() =>
        string.Concat(Order.Where(m => Modifiers.HasFlag(m)).Select(m => (m == ModifierKeys.Control ? "Ctrl" : m == ModifierKeys.Windows ? "Win" : m.ToString()) + "+")) + Key;

    public static Hotkey? Parse(string text)
    {
        var parts = text.Trim().Split('+');
        var modifiers = ModifierKeys.None;
        foreach (var part in parts[..^1])
        {
            var m = part switch { "Ctrl" => ModifierKeys.Control, "Win" => ModifierKeys.Windows, "Alt" => ModifierKeys.Alt, "Shift" => ModifierKeys.Shift, _ => ModifierKeys.None };
            if (m == ModifierKeys.None) return null;
            modifiers |= m;
        }
        return Enum.TryParse<Key>(parts[^1], out var key) && Enum.IsDefined(key) && new Hotkey(modifiers, key) is { IsValid: true } h ? h : null;
    }

    /// <summary>Hotkey is null on first start, or when the file can't be understood.</summary>
    public static (Hotkey? Hotkey, bool Priority) Load()
    {
        if (!System.IO.File.Exists(File)) return (null, false);
        var lines = System.IO.File.ReadAllLines(File);
        return (lines.Length > 0 ? Parse(lines[0]) : null, lines.Contains("priority"));
    }

    public void Save(bool priority)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(File)!);
        System.IO.File.WriteAllLines(File, priority ? [ToString(), "priority"] : [ToString()]);
    }
}

/// <summary>Holds the one system-wide shortcut.</summary>
sealed class HotkeyListener(Action pressed) : IDisposable
{
    const int Id = 1, WM_HOTKEY = 0x0312, MOD_NOREPEAT = 0x4000;
    readonly Dispatcher ui = Dispatcher.CurrentDispatcher;
    HwndSource? window;
    KeyHook? hook;

    /// <param name="priority">Take the key even when Windows or another app uses it.</param>
    /// <returns>False when the combination is in use, or Windows refused the hook.</returns>
    public bool Register(Hotkey h, bool priority)
    {
        Unregister();
        if (priority)
        {
            hook = new KeyHook(k =>
            {
                if (k != h) return false;
                ui.BeginInvoke(pressed);
                return true;
            });
            return hook.Installed;
        }
        if (window is null)
        {
            window = new(new HwndSourceParameters("Snipper shortcut") { ParentWindow = -3 /* message-only */ });
            window.AddHook((nint _, int message, nint _, nint _, ref bool handled) =>
            {
                if (message == WM_HOTKEY) { handled = true; pressed(); }
                return 0;
            });
        }
        // ModifierKeys has the same values as the MOD_ flags.
        return RegisterHotKey(window.Handle, Id, (int)h.Modifiers | MOD_NOREPEAT, KeyInterop.VirtualKeyFromKey(h.Key));
    }

    public void Unregister()
    {
        hook?.Dispose();
        hook = null;
        if (window is not null) UnregisterHotKey(window.Handle, Id);
    }

    /// <summary>What already uses the combination, or null. Call while nothing is registered.</summary>
    public string? Conflict(Hotkey h)
    {
        bool free = Register(h, false);
        Unregister();
        return h.ToString() switch
        {
            "Win+Shift+S" => "Windows Snipping Tool",
            "Win+Shift+R" => "Snipping Tool's screen recorder",
            "Win+G" or "Win+Alt+R" or "Win+Alt+G" => "Xbox Game Bar",
            "Ctrl+Shift+Escape" => "Task Manager",
            _ when free => null,
            "F12" => "Windows (reserved for debuggers)",
            _ => Shortcuts.FindByKey(h) ?? (h.Modifiers.HasFlag(ModifierKeys.Windows) ? "Windows" : "another app (Windows doesn't say which)"),
        };
    }

    public void Dispose()
    {
        Unregister();
        window?.Dispose();
    }

    [DllImport("user32")] static extern bool RegisterHotKey(nint hwnd, int id, int modifiers, int key);
    [DllImport("user32")] static extern bool UnregisterHotKey(nint hwnd, int id);
}

/// <summary>Start menu and desktop .lnk files.</summary>
static class Shortcuts
{
    static dynamic Shell() => Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell")!)!;

    public static void Create(Environment.SpecialFolder folder, string target)
    {
        var link = Shell().CreateShortcut(Path.Combine(Environment.GetFolderPath(folder), "Snipper.lnk"));
        link.TargetPath = target;
        link.Description = "Take screenshots and record the screen";
        link.Save();
    }

    /// <summary>A link of the same name that opens something else is left alone.</summary>
    public static void Remove(Environment.SpecialFolder folder, string target)
    {
        var path = Path.Combine(Environment.GetFolderPath(folder), "Snipper.lnk");
        if (File.Exists(path) && string.Equals((string)Shell().CreateShortcut(path).TargetPath, target, StringComparison.OrdinalIgnoreCase)) File.Delete(path);
    }

    /// <summary>Name of a shortcut file that has this key assigned in its properties.</summary>
    public static string? FindByKey(Hotkey h)
    {
        var shell = Shell();
        Environment.SpecialFolder[] folders = [Environment.SpecialFolder.StartMenu, Environment.SpecialFolder.CommonStartMenu,
            Environment.SpecialFolder.DesktopDirectory, Environment.SpecialFolder.CommonDesktopDirectory];
        var options = new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true };
        foreach (var file in folders.SelectMany(f => Directory.EnumerateFiles(Environment.GetFolderPath(f), "*.lnk", options)))
        {
            try
            {
                if (Hotkey.Parse((string)shell.CreateShortcut(file).Hotkey) == h) return $"the shortcut \"{Path.GetFileNameWithoutExtension(file)}\"";
            }
            catch (Exception e) when (e is COMException or IOException or UnauthorizedAccessException) { } // unreadable shortcut
        }
        return null;
    }
}
