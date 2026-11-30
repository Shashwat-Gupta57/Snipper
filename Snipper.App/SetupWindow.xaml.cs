using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Input;

namespace Snipper.App;

/// <summary>Asks for the shortcut: when installing, from settings, or when the saved one is taken.</summary>
public partial class SetupWindow : Window
{
    static readonly Hotkey F6 = new(ModifierKeys.None, Key.F6);
    static readonly Hotkey AltShiftS = new(ModifierKeys.Alt | ModifierKeys.Shift, Key.S);
    readonly HotkeyListener listener;
    readonly KeyHook hook;
    Hotkey? chosen; // null until the key has been pressed
    string? conflict;
    volatile bool waitingForKey;

    /// <summary>Set once the user has saved a shortcut that is now registered.</summary>
    public Hotkey? Saved { get; private set; }
    public bool SavedPriority { get; private set; }
    /// <summary>The key to press, which a laptop may turn into a different shortcut.</summary>
    public string SavedName { get; private set; } = "";

    public bool WantsDesktop => Desktop.IsChecked == true;
    public bool WantsAutostart => StartWithWindows.IsChecked == true;

    internal SetupWindow(Hotkey? current, bool priority, HotkeyListener listener, bool install)
    {
        this.listener = listener;
        InitializeComponent();
        Frameless.Apply(this);
        Motion.Appear(this);
        Choices.AddHandler(ToggleButton.CheckedEvent, new RoutedEventHandler((_, _) => OnChoice()));
        (current is null || current == F6 ? F6Choice : current == AltShiftS ? AltShiftSChoice : CustomChoice).IsChecked = true;
        if (current is not null)
        {
            Choose(current);
            Priority.IsChecked = priority;
        }
        if (install)
        {
            Title = "Install Snipper";
            Heading.Text = "Install Snipper";
            InstallText.Text = $"Installs for you only, in {Installer.Folder}. You can remove it in Windows Settings at any time. First, choose the shortcut that opens it.";
            InstallText.Visibility = StartWithWindows.Visibility = Desktop.Visibility = Visibility.Visible;
            SaveButton.Content = "Install";
            System.Windows.Automation.AutomationProperties.SetName(SaveButton, "Install");
        }        // A hook, because key events never reach us for keys that Windows or another app has taken.
        hook = new KeyHook(OnKey);
        Activated += (_, _) => UpdateWaiting();
        Deactivated += async (_, _) => { UpdateWaiting(); await CheckStolenKey(); };
        Closed += (_, _) => hook.Dispose();
    }

    void UpdateWaiting() => waitingForKey = IsActive && AltShiftSChoice.IsChecked != true;

    void OnChoice()
    {
        UpdateWaiting();
        if (AltShiftSChoice.IsChecked == true) { Choose(AltShiftS); return; }
        chosen = null;
        Priority.Visibility = Visibility.Collapsed;
        Status.Text = F6Choice.IsChecked == true
            ? "Press F6 once now. Some laptops turn it into another shortcut, so Snipper checks what it does here."
            : "Press the keys you want.";
    }

    /// <summary>Runs on the hook thread.</summary>
    bool OnKey(Hotkey pressed)
    {
        // Keyboard navigation keeps working.
        if (!waitingForKey || pressed.Key is Key.Tab or Key.Return or Key.Space or Key.Escape or Key.Left or Key.Right or Key.Up or Key.Down
            || pressed is { Modifiers: ModifierKeys.Alt, Key: Key.F4 }) return false;
        Dispatcher.BeginInvoke(() =>
        {
            if (!waitingForKey) return;
            if (pressed.IsValid) Choose(pressed);
            else Status.Text = "Add Ctrl, Alt or Win, or use a function key. Otherwise that key would stop typing everywhere.";
        });
        return true;
    }

    void Choose(Hotkey pressed)
    {
        chosen = pressed;
        conflict = listener.Conflict(pressed);
        bool remapped = F6Choice.IsChecked == true && pressed != F6;
        Status.Text = (remapped ? $"On this computer, F6 sends {pressed}" : pressed.ToString())
            + (conflict is null ? (remapped ? ", which is free." : " is free.") : $"{(remapped ? ", which" : "")} is used by {conflict}.");
        Priority.Visibility = conflict is null ? Visibility.Collapsed : Visibility.Visible;
        Priority.IsChecked = false;
        PriorityText.Text = $"Give Snipper priority: {pressed} opens Snipper instead of {conflict}"
            + (remapped ? ". This covers F6 and pressing those keys yourself." : ".");
    }

    /// <summary>Some laptops start Snipping Tool from their own software, with no key press that anyone could take over.</summary>
    async Task CheckStolenKey()
    {
        if (F6Choice.IsChecked != true || chosen is not null) return;
        await Task.Delay(300);
        GetWindowThreadProcessId(GetForegroundWindow(), out int pid);
        string name;
        try { using var p = Process.GetProcessById(pid); name = p.ProcessName; }
        catch (ArgumentException) { return; } // already gone
        if (name is "SnippingTool" or "ScreenClippingHost")
            Status.Text = "F6 opened Snipping Tool without sending a key, so Snipper can't take it over. Try Fn+F6, or choose another shortcut.";
    }

    void OnSave(object sender, RoutedEventArgs e)
    {
        if (chosen is null) { Status.Text = F6Choice.IsChecked == true ? "Press F6 once first, so Snipper can check it." : "Press the keys you want first."; return; }
        bool priority = conflict is not null;
        if (priority && Priority.IsChecked != true) { Status.Text = $"{chosen} is used by {conflict}. Give Snipper priority below, or choose another shortcut."; return; }
        if (!listener.Register(chosen, priority)) { Choose(chosen); return; } // taken in the meantime
        (Saved, SavedPriority, SavedName) = (chosen, priority, F6Choice.IsChecked == true ? "F6" : chosen.ToString());
        Close();
    }

    void OnCancel(object sender, RoutedEventArgs e) => Close();

    [DllImport("user32")] static extern nint GetForegroundWindow();
    [DllImport("user32")] static extern int GetWindowThreadProcessId(nint hwnd, out int pid);
}
