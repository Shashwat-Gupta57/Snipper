using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Threading;
using Snipper.Core;

namespace Snipper.App;

/// <summary>Small bar at the top of the screen: the stop button while recording, the result afterwards.</summary>
public partial class PillWindow : Window
{
    readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromMilliseconds(200) };
    readonly Stopwatch clock = new();
    readonly DesktopItem monitor;
    CancellationTokenSource? stop;
    TimeSpan? duration;
    string? path;

    public bool IsRecording => stop is not null;

    public PillWindow(DesktopItem monitor)
    {
        this.monitor = monitor;
        InitializeComponent();
        SourceInitialized += (_, _) =>
        {
            // Keeps this bar out of recordings and screenshots.
            SetWindowDisplayAffinity(Handle, 0x11 /* WDA_EXCLUDEFROMCAPTURE */);
            Place();
        };
        Motion.BeforeDrop(Island);
        ContentRendered += (_, _) => Motion.Drop(Island, Shown);
        SizeChanged += (_, _) => Place();
        DpiChanged += (_, _) => Dispatcher.BeginInvoke(Place);
        timer.Tick += (_, _) => Tick();
        // Closing mid-recording must not lose the video.
        Closing += (_, e) => { if (stop is not null) { e.Cancel = true; stop.Cancel(); } };
    }

    IEnumerable<FrameworkElement> Shown => (IsRecording ? RecordingPanel : DonePanel).Children.OfType<FrameworkElement>();

    nint Handle => new WindowInteropHelper(this).Handle;

    void Place()
    {
        if (Handle == 0) return;
        GetWindowRect(Handle, out var r);
        var b = monitor.Bounds;
        SetWindowPos(Handle, -1, b.X + (b.Width - (r.Right - r.Left)) / 2, b.Y, 0, 0, 0x0011 /* keep size, no activate */);
    }

    public void ShowRecording(TimeSpan? duration, CancellationTokenSource stop)
    {
        (this.duration, this.stop) = (duration, stop);
        // The encoder takes a moment to start; the clock must not claim that time was recorded.
        Clock.Text = "Starting…";
        Show();
    }

    public void StartClock()
    {
        if (stop is null) return;
        clock.Start();
        timer.Start();
    }

    void Tick()
    {
        var t = clock.Elapsed;
        if (duration is { } d && t > d) t = d;
        Clock.Text = duration is { } total ? $"{Format(t)} / {Format(total)}" : Format(t);
    }

    static string Format(TimeSpan t) => t.TotalHours >= 1 ? t.ToString(@"h\:mm\:ss") : t.ToString(@"m\:ss");

    public void ShowDone(string text, string? path)
    {
        (this.path, stop) = (path, null);
        double width = Island.ActualWidth;
        timer.Stop();
        RecordingPanel.Visibility = Visibility.Collapsed;
        DonePanel.Visibility = Visibility.Visible;
        Message.Text = text;
        OpenButton.Visibility = FolderButton.Visibility = path is null ? Visibility.Collapsed : Visibility.Visible;
        if (!IsVisible) Show();
        else
        {
            // From the recording bar into the result.
            Island.BeginAnimation(WidthProperty, null);
            Island.Width = double.NaN;
            Island.UpdateLayout();
            Motion.Width(Island, width, Island.ActualWidth);
            Motion.Pop(Shown, delay: 60, fromCentre: true);
        }

        // Errors stay until read.
        if (path is null) return;
        var hide = new DispatcherTimer { Interval = TimeSpan.FromSeconds(8) };
        hide.Tick += (_, _) =>
        {
            // Clicking Stop leaves the focus here, so only real keyboard use counts.
            if (Island.IsMouseOver || IsKeyboardFocusWithin && InputManager.Current.MostRecentInputDevice is KeyboardDevice) return;
            hide.Stop();
            Leave();
        };
        Closed += (_, _) => hide.Stop();
        hide.Start();
    }

    bool leaving;

    async void Leave()
    {
        if (leaving) return;
        leaving = true;
        await Motion.Retract(Island);
        Close();
    }

    void OnStop(object sender, RoutedEventArgs e) => Stop();

    public void Stop()
    {
        StopButton.IsEnabled = false;
        stop?.Cancel();
    }

    void OnOpen(object sender, RoutedEventArgs e)
    {
        Process.Start(new ProcessStartInfo(path!) { UseShellExecute = true });
        Leave();
    }

    void OnFolder(object sender, RoutedEventArgs e)
    {
        Process.Start("explorer.exe", $"/select,\"{path}\"");
        Leave();
    }

    void OnNew(object sender, RoutedEventArgs e) => ((App)Application.Current).Open();

    void OnClose(object sender, RoutedEventArgs e) => Leave();

    [StructLayout(LayoutKind.Sequential)]
    struct RECT { public int Left, Top, Right, Bottom; }

    [DllImport("user32")] static extern bool SetWindowDisplayAffinity(nint hwnd, uint affinity);
    [DllImport("user32")] static extern bool GetWindowRect(nint hwnd, out RECT r);
    [DllImport("user32")] static extern bool SetWindowPos(nint hwnd, nint after, int x, int y, int w, int h, uint flags);
}
