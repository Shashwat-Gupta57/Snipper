using System.Net.Http;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Snipper.Core;
using Forms = System.Windows.Forms;

namespace Snipper.App;

public partial class App : Application
{
    readonly List<OverlayWindow> overlays = [];
    Forms.NotifyIcon tray = null!;
    HotkeyListener listener = null!;
    EventWaitHandle openSignal = null!;
    Hotkey? hotkey;
    SetupWindow? setup;
    SettingsWindow? settings;
    PillWindow? pill;
    Update? update;
    Forms.ToolStripMenuItem? updateItem;
    Action? balloonClick;
    bool priority, opening, exiting, updating;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        if (e.Args is [Updater.InstallArgument, var target, var process])
        {
            Updater.Install(target, int.Parse(process));
            Shutdown();
            return;
        }
        openSignal = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\Snipper.Open", out bool first);
        if (!first)
        {
            // Already running: ask that copy to open, and let it come to the front.
            AllowSetForegroundWindow(-1);
            openSignal.Set();
            Shutdown();
            return;
        }
        DispatcherUnhandledException += (_, x) =>
        {
            x.Handled = true;
            CloseOverlays(); // they are topmost and would hide the message
            MessageBox.Show(x.Exception.Message, "Snipper", MessageBoxButton.OK, MessageBoxImage.Error);
        };
        ThreadPool.RegisterWaitForSingleObject(openSignal, (_, _) => Dispatcher.BeginInvoke(Open), null, -1, false);
        listener = new HotkeyListener(OnHotkey);

        var menu = new Forms.ContextMenuStrip();
        menu.Items.Add("New capture", null, (_, _) => Open());
        menu.Items.Add("Settings", null, (_, _) => OpenSettings());
        menu.Items.Add("Exit", null, (_, _) => Quit());
        tray = new Forms.NotifyIcon
        {
            Icon = System.Drawing.Icon.ExtractAssociatedIcon(Environment.ProcessPath!),
            Text = "Snipper", ContextMenuStrip = menu, Visible = true,
        };
        tray.BalloonTipClicked += (_, _) => balloonClick?.Invoke();
        tray.MouseClick += (_, x) => { if (x.Button == Forms.MouseButtons.Left) Open(); };

        Autostart.Refresh();
        CleanCopies();
        (hotkey, priority) = Hotkey.Load();
        try { Shortcuts.AddToStartMenu(firstStart: hotkey is null); }
        catch (Exception x) when (x is COMException or IOException or UnauthorizedAccessException)
        {
            Notify("Snipper", $"Couldn't add Snipper to the Start menu: {x.Message}");
        }
        // Also asks again when another app has taken the saved shortcut since.
        if (hotkey is null || !listener.Register(hotkey, priority)) OpenSetup();
        else if (e.Args.Contains(Updater.UpdatedArgument)) Notify("Snipper is up to date", $"You now have version {Updater.Current}.");
        else if (!e.Args.Contains(Autostart.Argument)) Open();

        Updater.CleanUp();
        var daily = new DispatcherTimer { Interval = TimeSpan.FromHours(12) };
        daily.Tick += (_, _) => _ = CheckForUpdate(notify: true);
        daily.Start();
        _ = CheckForUpdate(notify: true);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        tray?.Dispose(); // otherwise the icon lingers until hovered
        listener?.Dispose();
        base.OnExit(e);
    }

    void OnHotkey()
    {
        if (pill is { IsRecording: true }) pill.Stop();
        else Open();
    }

    public async void Open()
    {
        if (setup is not null) { setup.Activate(); return; }
        // Overlays also exist, hidden, for the whole of a recording.
        if (opening || overlays.Count > 0) return;
        opening = true;
        try { await ShowOverlay(); }
        catch { CloseOverlays(); throw; }
        finally { opening = false; }
    }

    async Task ShowOverlay()
    {
        // Freeze every screen before anything of ours appears on it.
        var windows = Desktop.Windows();
        var cursor = Desktop.CursorPosition();
        foreach (var monitor in Desktop.Monitors())
        {
            var frozen = await Screenshot.CaptureAsync(CaptureTarget.Screen(monitor.Handle), Settings.Current.ScreenshotPointer);
            var overlay = new OverlayWindow(monitor, frozen, windows, monitor.Contains(cursor.X, cursor.Y));
            overlay.Cancelled += CloseOverlays;
            overlay.SettingsRequested += () => OpenSettings(reopen: true);
            overlay.Selected += OnSelected;
            overlays.Add(overlay);
        }
        foreach (var o in overlays) o.Show();
        overlays.First(o => o.HasToolbar).Activate();
        pill?.Close(); // the previous result, if it is still up
        pill = null;
    }

    /// <param name="reopen">Opened from the capture screen, so go back to it afterwards.</param>
    void OpenSettings(bool reopen = false)
    {
        if (settings is null)
        {
            settings = new SettingsWindow();
            settings.ShowShortcut(hotkey);
            settings.ChangeShortcut += OpenSetup;
            settings.UpdateClicked += () => _ = update is null ? CheckForUpdate(notify: false) : InstallUpdate();
            settings.QuitClicked += Quit;
            settings.ShowUpdate(update, null);
            settings.Closed += (_, _) =>
            {
                settings = null;
                if (reopen && !exiting) Open();
            };
        }
        // Hidden first and closed last, see OnSelected. During a recording the overlays belong to it.
        if (reopen) foreach (var o in overlays) o.Hide();
        settings.Show();
        settings.Activate();
        if (reopen) CloseOverlays();
    }

    void OpenSetup()
    {
        if (setup is not null) { setup.Activate(); return; }
        listener.Unregister(); // so the current shortcut can be pressed in the window
        setup = new SetupWindow(hotkey, listener);
        setup.Closed += (_, _) =>
        {
            var done = setup;
            setup = null;
            if (done.Saved is not null)
            {
                (hotkey, priority) = (done.Saved, done.SavedPriority);
                hotkey.Save(priority);
                settings?.ShowShortcut(hotkey);
                Notify("Snipper is ready", $"Press {done.SavedName} to capture. Snipper stays in the notification area.");
            }
            else if (hotkey is null) Shutdown(); // first start, nothing chosen: ask again next time
            else if (!listener.Register(hotkey, priority))
                Notify("Snipper", $"{hotkey} is unavailable. Open Snipper from the notification area.");
        };
        setup.Show();
        setup.Activate();
    }

    void Notify(string title, string text, Action? click = null)
    {
        balloonClick = click;
        tray.ShowBalloonTip(5000, title, text, Forms.ToolTipIcon.None);
    }

    /// <param name="notify">Found in the background, so tell the user; otherwise the settings window shows the answer.</param>
    async Task CheckForUpdate(bool notify)
    {
        if (updating) return;
        settings?.ShowUpdate(update, "Checking…");
        try
        {
            var found = await Updater.CheckAsync();
            bool isNew = found is not null && found.Version != update?.Version;
            update = found;
            settings?.ShowUpdate(update, update is null ? "This is the newest version." : null);
            if (!isNew) return;
            if (updateItem is null)
            {
                updateItem = new Forms.ToolStripMenuItem("", null, (_, _) => _ = InstallUpdate());
                tray.ContextMenuStrip!.Items.Insert(0, updateItem);
            }
            updateItem.Text = $"Update to {update!.Version}";
            if (notify) Notify($"Snipper {update.Version} is available", "Click here to update now.", () => _ = InstallUpdate());
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or System.Text.Json.JsonException or KeyNotFoundException or InvalidOperationException)
        {
            settings?.ShowUpdate(update, "Couldn't check for updates. Are you online?");
        }
    }

    async Task InstallUpdate()
    {
        if (update is null || updating) return;
        if (pill is { IsRecording: true })
        {
            settings?.ShowUpdate(update, "Finish the recording first.");
            if (settings is null) Notify("Snipper", "Finish the recording, then update.");
            return;
        }
        updating = true;
        try
        {
            if (settings is null) Notify("Snipper", $"Downloading version {update.Version}. Snipper will restart.");
            var percent = new Progress<int>(p => { if (updating) settings?.ShowUpdate(update, $"Downloading {p}%", busy: true); });
            var downloaded = await Updater.DownloadAsync(update, percent);
            // A recording may have started meanwhile.
            while (pill is { IsRecording: true }) await Task.Delay(500);
            Updater.Start(downloaded);
            exiting = true;
            Shutdown();
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or IOException or UnauthorizedAccessException
            or InvalidDataException or System.ComponentModel.Win32Exception)
        {
            updating = false;
            settings?.ShowUpdate(update, $"Update failed: {e.Message}");
            if (settings is null) Notify("Snipper update failed", e.Message);
        }
    }

    void Quit()
    {
        exiting = true;
        // A recording is finished and saved first.
        if (pill is { IsRecording: true }) pill.Stop();
        else Shutdown();
    }

    void CloseOverlays()
    {
        foreach (var o in overlays.ToList()) o.Close();
        overlays.Clear();
    }

    async void OnSelected(Selection s)
    {
        // Closing our last visible window makes WPF rebuild its graphics device, a 1.3 s freeze. Close once the pill is up.
        foreach (var o in overlays) o.Hide();
        pill = new PillWindow(s.Monitor);
        if (Options.Video) await Record(s, pill);
        else await Snap(s, pill);
        CloseOverlays();
        if (exiting) Shutdown();
    }

    [DllImport("user32")] static extern bool AllowSetForegroundWindow(int processId);

    static async Task Snap(Selection s, PillWindow pill)
    {
        try
        {
            BitmapSource image = s switch
            {
                { Window: { } w } => await Screenshot.CaptureAsync(CaptureTarget.Window(w), Settings.Current.ScreenshotPointer),
                { Area: { } a } => new CroppedBitmap(s.Frozen, a),
                _ => s.Frozen,
            };
            var after = Settings.Current.AfterScreenshot;
            bool copied = after != After.Save && TryCopy(() => Clipboard.SetImage(new FormatConvertedBitmap(image, PixelFormats.Bgr32, null, 0)));
            string? path = null;
            if (after != After.Copy || !copied)
            {
                path = NewFile(Settings.Current.ScreenshotFolder, "Snip", "png");
                Screenshot.SavePng(image, path);
            }
            pill.ShowDone(Describe("Screenshot", after, copied), path);
        }
        catch (Exception e) { pill.ShowDone($"Screenshot failed: {e.Message}", null); }
    }

    static async Task Record(Selection s, PillWindow pill)
    {
        try
        {
            var o = Settings.Current;
            var target = s.Window is { } w ? CaptureTarget.Window(w) : CaptureTarget.Area(s.Monitor.Handle, s.Area);
            var duration = Options.Seconds > 0 ? TimeSpan.FromSeconds(Options.Seconds) : (TimeSpan?)null;
            var path = NewFile(o.AfterVideo == After.Copy ? CopiesFolder : o.VideoFolder, "Recording", "mp4");
            using var stop = new CancellationTokenSource();
            pill.ShowRecording(duration, stop);
            var result = await Recorder.RecordAsync(target, path, duration, new(o.Fps, o.Codec, o.Quality, o.Sound, o.VideoPointer), stop.Token,
                () => pill.Dispatcher.BeginInvoke(pill.StartClock));
            bool copied = o.AfterVideo != After.Save && TryCopy(() => Clipboard.SetFileDropList([path]));
            if (o.AfterVideo == After.Copy && !copied)
            {
                // Copies are deleted after a day, so a video that reached nobody's clipboard goes where it is kept.
                var kept = NewFile(o.VideoFolder, "Recording", "mp4");
                File.Move(path, kept);
                path = kept;
            }
            pill.ShowDone(Describe("Recording", o.AfterVideo, copied)
                + (result.Dropped > 0 ? $" ({result.Dropped} frames dropped)" : "")
                + (result.SoundProblem is { } p ? $", without sound: {p}" : ""), path);
        }
        catch (Exception e) { pill.ShowDone($"Recording failed: {e.Message}", null); }
    }

    static string Describe(string what, After after, bool copied) => (after, copied) switch
    {
        (After.Save, _) => $"{what} saved",
        (After.Copy, true) => $"{what} copied",
        (_, true) => $"{what} copied and saved",
        _ => $"{what} saved (clipboard was busy)",
    };

    static bool TryCopy(Action copy)
    {
        try { copy(); return true; }
        catch (ExternalException) { return false; }
    }

    /// <summary>A video on the clipboard is a file, so even "copy only" needs one to paste from.</summary>
    static string CopiesFolder => Path.Combine(Path.GetTempPath(), "Snipper");

    static void CleanCopies()
    {
        try
        {
            foreach (var f in new DirectoryInfo(CopiesFolder).EnumerateFiles("Recording *.mp4"))
                if (f.LastWriteTime < DateTime.Now.AddDays(-1)) f.Delete();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { } // none yet, or still in use
    }

    static string NewFile(string folder, string name, string extension)
    {
        Directory.CreateDirectory(folder);
        return Path.Combine(folder, $"{name} {DateTime.Now:yyyy-MM-dd HHmmss-fff}.{extension}");
    }
}
public enum Shape { Area, Window, Screen }

/// <summary>Toolbar choices, shared by the overlays on every monitor and remembered until the app exits.</summary>
static class Options
{
    public static bool Video;
    public static Shape Shape;
    /// <summary>0 records until stopped.</summary>
    public static int Seconds;
}

/// <summary>Neither Area nor Window set means the whole monitor. Area is in pixels relative to the monitor.</summary>
public sealed record Selection(DesktopItem Monitor, BitmapSource Frozen, Int32Rect? Area, nint? Window);
