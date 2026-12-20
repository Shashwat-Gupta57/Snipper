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
    EventWaitHandle openSignal = null!, quitSignal = null!;
    Hotkey? hotkey;
    SetupWindow? setup;
    SettingsWindow? settings;
    PillWindow? pill;
    Update? update;
    Forms.ToolStripMenuItem? updateItem;
    Action? balloonClick;
    DispatcherTimer? rest;
    string? updateStatus; // of what is going on, for settings opened meanwhile
    bool priority, opening, exiting, updating, installDeclined, dismissing;
    const string OpenEvent = @"Local\Snipper.Open", QuitEvent = @"Local\Snipper.Quit";

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        if (e.Args is [Updater.InstallArgument, var target, var process])
        {
            Updater.Install(target, int.Parse(process));
            Shutdown();
            return;
        }
        if (e.Args.Contains(QuietInstaller.Argument))
        {
            Shutdown(QuietInstaller.Run(e.Args));
            return;
        }
        int after = Array.IndexOf(e.Args, Installer.AfterArgument);
        if (after >= 0 && after + 1 < e.Args.Length) Updater.WaitForExit(int.Parse(e.Args[after + 1]));
        var installed = Installer.NeedsInstall ? Installer.InstalledVersion : null;
        if (installed >= Updater.Current)
        {
            // A downloaded exe opened again: the installed one does the work.
            AllowSetForegroundWindow(-1);
            Installer.StartInstalled(e.Args.Contains(Autostart.Argument) ? [Autostart.Argument] : []); // autostart may still point here
            Shutdown();
            return;
        }

        // Drawn by the processor: a graphics driver costs over 100 MB, and the island is small. Capturing still uses the GPU.
        RenderOptions.ProcessRenderMode = System.Windows.Interop.RenderMode.SoftwareOnly;
        Motion.AnimateButtons();
        openSignal = new EventWaitHandle(false, EventResetMode.AutoReset, OpenEvent, out bool first);
        if (!first && Installer.NeedsInstall)
        {
            // An older copy is running and is about to be replaced.
            openSignal.Dispose();
            if (!CloseRunning())
            {
                MessageBox.Show("Snipper is already running. Quit it from its icon in the notification area, then open this again.",
                    "Snipper", MessageBoxButton.OK, MessageBoxImage.Information);
                Shutdown();
                return;
            }
            openSignal = new EventWaitHandle(false, EventResetMode.AutoReset, OpenEvent, out first);
        }
        if (!first)
        {
            // Already running: ask that copy to open, and let it come to the front.
            AllowSetForegroundWindow(-1);
            openSignal.Set();
            Shutdown();
            return;
        }
        // Alt+Tab and the like leave the capture screen, rather than leaving it on top without the keyboard.
        Deactivated += (_, _) => Dispatcher.BeginInvoke(() =>
        {
            if (overlays.Any(o => o.IsVisible) && !overlays.Any(o => o.IsActive)) Dismiss();
        });
        // Windows slows down programs without a visible window, so a shortcut pressed after a pause was answered late.
        var throttling = new Throttling(1, 0x1 | 0x4 /* execution speed, timer resolution */, 0 /* none of them */);
        SetProcessInformation(GetCurrentProcess(), 4 /* ProcessPowerThrottling */, ref throttling, Marshal.SizeOf<Throttling>());
        DispatcherUnhandledException += (_, x) =>
        {
            x.Handled = true;
            CloseOverlays(); // they are topmost and would hide the message
            MessageBox.Show(x.Exception.Message, "Snipper", MessageBoxButton.OK, MessageBoxImage.Error);
        };
        ThreadPool.RegisterWaitForSingleObject(openSignal, (_, _) => Dispatcher.BeginInvoke(Open), null, -1, false);
        quitSignal = new EventWaitHandle(false, EventResetMode.AutoReset, QuitEvent);
        ThreadPool.RegisterWaitForSingleObject(quitSignal, (_, _) => Dispatcher.BeginInvoke(Quit), null, -1, false);
        if (installed is not null)
        {
            // This is a newer download. Settings and links stay as they are.
            if (TryInstall(firstTime: false, desktop: false, autostart: null)) return;
        }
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
        if (Installer.IsInstalledCopy)
        {
            try { Installer.Register(); }
            catch (Exception x) when (x is IOException or UnauthorizedAccessException)
            {
                Notify("Snipper", $"Couldn't update the uninstaller: {x.Message}");
            }
        }
        // Installed by another program's setup and never used: nothing asks for a shortcut until it is opened.
        bool waits = hotkey is null && e.Args.Contains(Autostart.Argument);
        // Also asks again when another app has taken the saved shortcut since.
        if (waits) { }
        else if (Installer.NeedsInstall || hotkey is null || !listener.Register(hotkey, priority)) OpenSetup();
        else if (e.Args.Contains(Installer.InstalledArgument))
            Notify("Snipper is installed", $"Press {hotkey} to capture. Snipper stays in the notification area.");
        else if (e.Args.Contains(Updater.UpdatedArgument)) Notify("Snipper is up to date", $"You now have version {Updater.Current}.");
        else if (!e.Args.Contains(Autostart.Argument)) Open();

        // Loads and compiles what the first opening needs.
        _ = Dispatcher.BeginInvoke(() => new OverlayWindow(Desktop.Monitors()[0], new WriteableBitmap(1, 1, 96, 96, PixelFormats.Bgr32, null), [], true).Close(), DispatcherPriority.ApplicationIdle);
        Updater.CleanUp();
        var daily = new DispatcherTimer { Interval = TimeSpan.FromHours(12) };
        daily.Tick += (_, _) => _ = CheckForUpdate(notify: true);
        daily.Start();
        _ = CheckForUpdate(notify: true);
    }

    record struct Throttling(uint Version, uint Control, uint State);

    [DllImport("kernel32")] static extern nint GetCurrentProcess();
    [DllImport("kernel32")] static extern bool SetProcessInformation(nint process, int kind, ref Throttling value, int size);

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

    public void Open()
    {
        if (hotkey is null) { OpenSetup(); return; } // none chosen yet
        if (!Settings.Current.KeepMode && !opening && overlays.Count == 0) Options.Video = false;
        OpenAsLeft();
    }

    /// <summary>Screenshot or video as it was, also when coming back from the settings.</summary>
    async void OpenAsLeft()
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
            var frozen = Settings.Current.ScreenshotPointer
                ? await Screenshot.CaptureAsync(CaptureTarget.Screen(monitor.Handle), pointer: true)
                : await Task.Run(() => Screenshot.Freeze(monitor));
            var overlay = new OverlayWindow(monitor, frozen, windows, monitor.Contains(cursor.X, cursor.Y));
            overlay.Cancelled += Dismiss;
            overlay.SettingsRequested += () => OpenSettings(reopen: true);
            overlay.Selected += OnSelected;
            overlays.Add(overlay);
        }
        foreach (var o in overlays) o.Show();
        overlays.First(o => o.HasToolbar).TakeKeyboard();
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
            settings.ShowUpdate(update, updateStatus, updateStatus is not null);
            settings.Closed += (_, _) =>
            {
                bool clickedAway = settings.ClickedAway;
                settings = null;
                if (reopen && !exiting && !clickedAway) OpenAsLeft();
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
        setup = new SetupWindow(hotkey, priority, listener, Installer.NeedsInstall && !installDeclined);
        setup.Closed += (_, _) =>
        {
            var done = setup;
            setup = null;
            if (done.Saved is not null)
            {
                (hotkey, priority) = (done.Saved, done.SavedPriority);
                hotkey.Save(priority);
                if (Installer.NeedsInstall && !installDeclined && TryInstall(firstTime: true, done.WantsDesktop, done.WantsAutostart)) return;
                settings?.ShowShortcut(hotkey);
                Notify("Snipper is ready", $"Press {done.SavedName} to capture. Snipper stays in the notification area.");
            }
            else if (hotkey is null) { Shutdown(); return; } // first start, nothing chosen: ask again next time
            else if (!listener.Register(hotkey, priority))
                Notify("Snipper", $"{hotkey} is unavailable. Open Snipper from the notification area.");
            installDeclined = true; // until the next start
        };
        setup.Show();
        setup.Activate();
    }

    /// <summary>Installs and hands over to the installed copy. On failure Snipper keeps running from where it is.</summary>
    bool TryInstall(bool firstTime, bool desktop, bool? autostart)
    {
        try
        {
            Installer.Install(firstTime, desktop, autostart);
            Installer.StartInstalled(Installer.InstalledArgument);
            exiting = true;
            Shutdown();
            return true;
        }
        catch (Exception x) when (x is IOException or UnauthorizedAccessException or COMException or System.ComponentModel.Win32Exception)
        {
            MessageBox.Show($"Snipper could not be installed: {x.Message}\n\nIt will run from where it is for now.", "Snipper", MessageBoxButton.OK, MessageBoxImage.Error);
            return false;
        }
    }

    internal static bool IsRunning
    {
        get
        {
            if (!EventWaitHandle.TryOpenExisting(OpenEvent, out var open)) return false;
            open.Dispose();
            return true;
        }
    }

    internal static IDisposable HoldOpenSignal() => new EventWaitHandle(false, EventResetMode.AutoReset, OpenEvent);

    /// <summary>Asks the running copy to quit, saving any recording. Versions before 1.3 can't be asked.</summary>
    internal static bool CloseRunning()
    {
        for (int i = 0; i < 120; i++)
        {
            if (!EventWaitHandle.TryOpenExisting(OpenEvent, out var open)) return true;
            open.Dispose();
            if (EventWaitHandle.TryOpenExisting(QuitEvent, out var quit))
                using (quit) quit.Set();
            else if (i > 6) return false;
            Thread.Sleep(500);
        }
        return false;
    }

    void Notify(string title, string text, Action? click = null)
    {
        balloonClick = click;
        tray.ShowBalloonTip(5000, title, text, Forms.ToolTipIcon.None);
    }

    void ShowUpdate(string? status, bool busy = false)
    {
        updateStatus = busy ? status : null;
        settings?.ShowUpdate(update, status, busy);
    }

    /// <param name="notify">Found in the background, so tell the user; otherwise the settings window shows the answer.</param>
    async Task CheckForUpdate(bool notify)
    {
        if (updating) return;
        ShowUpdate("Checking…", busy: true);
        try
        {
            var found = await Updater.CheckAsync();
            if (updating) return; // begun meanwhile
            bool isNew = found is not null && found.Version != update?.Version;
            update = found;
            ShowUpdate(update is null ? "This is the newest version." : null);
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
            ShowUpdate("Couldn't check for updates. Are you online?");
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
        ShowUpdate("Connecting…", busy: true); // the download can take seconds to begin
        try
        {
            if (settings is null) Notify("Snipper", $"Downloading version {update.Version}. Snipper will restart.");
            var percent = new Progress<int>(p => { if (updating) ShowUpdate(p < 100 ? $"Downloading {p}%" : "Checking the download…", busy: true); });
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
            ShowUpdate($"Update failed: {e.Message}");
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

    async void Dismiss()
    {
        if (dismissing) return;
        dismissing = true;
        await Task.WhenAll(overlays.Select(o => o.Retract()));
        dismissing = false;
        CloseOverlays();
    }

    void CloseOverlays()
    {
        foreach (var o in overlays.ToList()) o.Close();
        overlays.Clear();
        Rest();
    }

    async void OnSelected(Selection s)
    {
        // Closing our last visible window makes WPF rebuild its graphics device, a 1.3 s freeze. Close once the pill is up.
        foreach (var o in overlays) o.Hide();
        pill = NewPill(s.Monitor);
        if (Options.Video) await Record(s, pill);
        else await Snap(s, pill);
        CloseOverlays();
        if (exiting) Shutdown();
    }

    PillWindow NewPill(DesktopItem monitor)
    {
        var made = new PillWindow(monitor);
        made.PictureClicked += (from, edit) => { if (from.IsVideo) OpenVideo(from); else OpenPicture(from, edit); };
        made.Closed += (_, _) =>
        {
            if (pill == made) pill = null; // it holds the picture
            Rest();
        };
        return made;
    }

    /// <summary>Gives back the memory of pictures, a while after the last use.</summary>
    void Rest()
    {
        rest ??= new DispatcherTimer(TimeSpan.FromSeconds(30), DispatcherPriority.ApplicationIdle, (_, _) =>
        {
            rest!.Stop();
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();
        }, Dispatcher);
        rest.Stop();
        rest.Start();
    }

    void OpenPicture(PillWindow from, bool edit)
    {
        var image = from.Image!;
        var editor = new EditorWindow(from.Monitor, image, from.IslandSize, from.SmallSize, edit, from.FilePath);
        (string Text, string? Path, BitmapSource Image) result = ("", null, image);
        editor.Save = edited =>
        {
            var (text, path) = Deliver(edited);
            result = (text, path, edited);
        };
        editor.ContentRendered += (_, _) => from.Close();
        editor.Finished += () => ShowResult(from.Monitor, result.Text, result.Path, result.Image, video: false);
        editor.Closed += (_, _) => Rest();
        editor.Show();
        editor.Activate();
    }

    void OpenVideo(PillWindow from)
    {
        var editor = new VideoWindow(from.Monitor, from.FilePath!, from.Image, from.IslandSize, from.SmallSize);
        (string Text, string? Path) result = ("", null);
        editor.Export = async (video, cuts, progress, stop) =>
        {
            var o = Settings.Current;
            // Among the copies until it is complete: what stays there when Snipper is closed meanwhile is deleted later.
            var unfinished = NewFile(CopiesFolder, "Recording", "mp4");
            var (kept, speed, sound) = (cuts.Kept, cuts.Speed, cuts.Sound);
            await Task.Run(() => video.ExportAsync(unfinished, kept, speed, sound, new(Codec: o.Codec, Quality: o.Quality), progress, stop));
            result = await DeliverVideo(unfinished, "Video");
        };
        editor.ContentRendered += (_, _) => from.Close();
        editor.Finished += picture => ShowResult(from.Monitor, result.Text, result.Path, picture, video: true);
        editor.Closed += (_, _) => Rest();
        editor.Show();
        editor.Activate();
    }

    void ShowResult(DesktopItem monitor, string text, string? path, BitmapSource? picture, bool video)
    {
        // The bar of a recording stays.
        if (pill is { IsRecording: true })
        {
            Notify("Snipper", text);
            return;
        }
        pill?.Close();
        pill = NewPill(monitor);
        pill.ShowDone(text, path, picture, video);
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
            var (text, path) = Deliver(image);
            pill.ShowDone(text, path, image);
        }
        catch (Exception e) { pill.ShowDone($"Screenshot failed: {e.Message}", null); }
    }

    /// <summary>Copies and saves a screenshot, as chosen in the settings.</summary>
    static (string Text, string? Path) Deliver(BitmapSource image)
    {
        var after = Settings.Current.AfterScreenshot;
        bool copied = after != After.Save && Copy(image);
        string? path = null;
        if (after != After.Copy || !copied)
        {
            path = NewFile(Settings.Current.ScreenshotFolder, "Snip", "png");
            Screenshot.SavePng(image, path);
        }
        return (Describe("Screenshot", after, copied), path);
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
            var options = new RecordingOptions(o.Fps, o.Codec, o.Quality, o.Sound, o.VideoPointer);
            // Off this thread: preparing the recorder would hold up the island's movement.
            var result = await Task.Run(() => Recorder.RecordAsync(target, path, duration, options, stop.Token,
                () => pill.Dispatcher.BeginInvoke(pill.StartClock)));
            (var text, path) = await DeliverVideo(path, "Recording");
            pill.ShowDone(text
                + (result.Dropped > 0 ? $" ({result.Dropped} frames dropped)" : "")
                + (result.SoundProblem is { } p ? $", without sound: {p}" : ""), path, result.Last, video: true);
        }
        catch (Exception e) { pill.ShowDone($"Recording failed: {e.Message}", null); }
    }

    /// <summary>Copies a finished video and moves it to where it is kept, as chosen in the settings.</summary>
    static async Task<(string Text, string Path)> DeliverVideo(string path, string what)
    {
        var (after, folder) = (Settings.Current.AfterVideo, Settings.Current.VideoFolder);
        async Task Keep()
        {
            if (Path.GetDirectoryName(path) != CopiesFolder) return; // it was recorded there
            var (from, to) = (path, NewFile(folder, "Recording", "mp4"));
            await Task.Run(() => File.Move(from, to)); // takes a while to another drive
            path = to;
        }
        if (after != After.Copy) await Keep();
        bool copied = after != After.Save && TryCopy(() => Clipboard.SetFileDropList([path]));
        // Copies are deleted after a day, so a video that reached nobody's clipboard is kept.
        if (after == After.Copy && !copied) await Keep();
        return (Describe(what, after, copied), path);
    }

    static string Describe(string what, After after, bool copied) => (after, copied) switch
    {
        (After.Save, _) => $"{what} saved",
        (After.Copy, true) => $"{what} copied",
        (_, true) => $"{what} copied and saved",
        _ => $"{what} saved (clipboard was busy)",
    };

    public static bool Copy(BitmapSource image) => TryCopy(() => Clipboard.SetImage(new FormatConvertedBitmap(image, PixelFormats.Bgr32, null, 0)));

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
