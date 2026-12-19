using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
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
    BitmapSource? image; // the screenshot, or the last picture of the recording
    bool video;

    Size small; // before it was enlarged
    bool large;

    /// <summary>Edit, or only look. The bar stays up for <see cref="EditorWindow"/> to grow from; whoever opens that closes it.</summary>
    public event Action<PillWindow, bool>? PictureClicked;
    public DesktopItem Monitor => monitor;
    public BitmapSource? Image => image;
    public bool IsVideo => video;
    public string? FilePath => path;
    public Size IslandSize => new(Bar.ActualWidth, Bar.ActualHeight);
    public Size SmallSize => large ? small : IslandSize;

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
        Bar.Attach(Bar);
        Arrange(Bar.Vertical);
        Bar.MouseLeftButtonDown += (_, e) => { if (PreviewButton.Visibility == Visibility.Visible || large) OnResize(this, e); };
        ClickedAway.Watch(this, () => { if (large) Leave(); });
        Motion.BeforeDrop(Bar);
        ContentRendered += (_, _) => Motion.Drop(Bar, Shown, calm: !IsRecording);
        SizeChanged += (_, _) => Place();
        DpiChanged += (_, _) => Dispatcher.BeginInvoke(Place);
        timer.Tick += (_, _) => Tick();
        // Closing mid-recording must not lose the video.
        Closing += (_, e) => { if (stop is not null) { e.Cancel = true; stop.Cancel(); } };
    }

    IEnumerable<FrameworkElement> Shown => (IsRecording ? RecordingPanel : DonePanel).Children.OfType<FrameworkElement>();

    nint Handle => new WindowInteropHelper(this).Handle;

    void Arrange(bool vertical)
    {
        Thickness gap = vertical ? new(0, 0, 0, 8) : new(0, 0, 10, 0);
        Bar.Padding = vertical ? new(10, 16, 10, 10) : new(18, 6, 8, 6);
        RecordingPanel.Orientation = DonePanel.Orientation = vertical ? Orientation.Vertical : Orientation.Horizontal;
        Dot.Margin = Clock.Margin = Message.Margin = PreviewButton.Margin = gap;
        Clock.MinWidth = vertical ? 0 : 84;
        Clock.TextAlignment = Message.TextAlignment = vertical ? TextAlignment.Center : TextAlignment.Left;
        Message.MaxWidth = vertical ? 96 : 420;
        foreach (var child in RecordingPanel.Children.OfType<FrameworkElement>().Concat(DonePanel.Children.OfType<FrameworkElement>()))
            child.HorizontalAlignment = vertical ? HorizontalAlignment.Center : HorizontalAlignment.Stretch;
    }

    /// <summary>Against its edge of the work area, so that it doesn't cover the taskbar.</summary>
    void Place()
    {
        if (Handle == 0) return;
        GetWindowRect(Handle, out var r);
        var b = Desktop.WorkArea(monitor);
        int w = r.Right - r.Left, h = r.Bottom - r.Top;
        int x = Bar.Edge switch { Edge.Left => b.X, Edge.Right => b.X + b.Width - w, _ => b.X + (b.Width - w) / 2 };
        int y = Bar.Edge switch { Edge.Top => b.Y, Edge.Bottom => b.Y + b.Height - h, _ => b.Y + (b.Height - h) / 2 };
        SetWindowPos(Handle, -1, x, y, 0, 0, 0x0011 /* keep size, no activate */);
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
        Clock.Text = duration is { } total ? $"{Format(t)}{(Bar.Vertical ? "\n" : " ")}/ {Format(total)}" : Format(t);
    }

    static string Format(TimeSpan t) => t.TotalHours >= 1 ? t.ToString(@"h\:mm\:ss") : t.ToString(@"m\:ss");

    /// <param name="picture">What was captured, for the preview.</param>
    /// <param name="video">It is a recording, not a screenshot.</param>
    public void ShowDone(string text, string? path, BitmapSource? picture = null, bool video = false)
    {
        (this.path, image, this.video, stop) = (path, picture, video, null);
        var size = new Size(Bar.ActualWidth, Bar.ActualHeight);
        timer.Stop();
        RecordingPanel.Visibility = Visibility.Collapsed;
        DonePanel.Visibility = Visibility.Visible;
        Message.Text = text;
        OpenButton.Visibility = FolderButton.Visibility = path is null ? Visibility.Collapsed : Visibility.Visible;
        if (picture is not null) ShowPreview(picture);
        EditButton.Visibility = image is null && !video ? Visibility.Collapsed : Visibility.Visible;
        if (video) AutomationProperties.SetName(EditButton, "Edit video");
        if (!IsVisible) Show();
        else
        {
            // From the recording bar into the result.
            Motion.Morph(Bar, size, calm: true);
            Motion.Pop(Shown, delay: 120, fromCentre: true, calm: true);
        }

        // Errors stay until read.
        if (path is null && image is null) return;
        var hide = new DispatcherTimer { Interval = TimeSpan.FromSeconds(8) };
        hide.Tick += (_, _) =>
        {
            // Clicking Stop leaves the focus here, so only real keyboard use counts.
            if (Bar.IsMouseOver || large || IsKeyboardFocusWithin && InputManager.Current.MostRecentInputDevice is KeyboardDevice) return;
            hide.Stop();
            Leave();
        };
        Closed += (_, _) => hide.Stop();
        hide.Start();
    }

    void ShowPreview(BitmapSource picture)
    {
        Preview.Width = Math.Clamp(Preview.Height * picture.PixelWidth / picture.PixelHeight, 16, 64);
        // Scaled once, or every step of the movement would scale the whole picture.
        double dpi = VisualTreeHelper.GetDpi(this).DpiScaleX;
        double scale = Math.Min(1, Math.Max(Preview.Width * dpi / picture.PixelWidth, Preview.Height * dpi / picture.PixelHeight));
        Preview.Background = new ImageBrush(Picture.Shrink(picture, scale)) { Stretch = Stretch.UniformToFill };
        PreviewButton.Visibility = Visibility.Visible;

        // The longer side is 400.
        double fit = 400.0 / Math.Max(picture.PixelWidth, picture.PixelHeight);
        (Large.Width, Large.Height) = (Math.Max(1, picture.PixelWidth * fit), Math.Max(1, picture.PixelHeight * fit));
        Large.Background = new ImageBrush(Picture.Shrink(picture, fit * dpi));
    }

    /// <summary>Between the small bar and the one with the large picture.</summary>
    void OnResize(object sender, RoutedEventArgs e)
    {
        if (leaving) return;
        var size = IslandSize;
        if (!large) small = size;
        large = !large;
        LargeButton.Visibility = large ? Visibility.Visible : Visibility.Collapsed;
        PreviewButton.Visibility = large ? Visibility.Collapsed : Visibility.Visible;
        InspectButton.Visibility = large && !video ? Visibility.Visible : Visibility.Collapsed;
        Arrange(Bar.Vertical && !large);
        Motion.Morph(Bar, size, calm: true);
        if (large) Motion.OpenPicture(LargeButton, 60);
        Motion.Pop(DonePanel.Children.OfType<FrameworkElement>(), delay: 60, fromCentre: true);
    }

    bool leaving;

    async void Leave()
    {
        if (leaving) return;
        leaving = true;
        if (large) await Motion.Fold(Bar, small);
        await Motion.Retract(Bar);
        Close();
    }

    void OnStop(object sender, RoutedEventArgs e) => Stop();

    public void Stop()
    {
        StopButton.IsEnabled = false;
        stop?.Cancel();
    }

    void OnEdit(object sender, RoutedEventArgs e) => OpenPicture(edit: true);

    void OnInspect(object sender, RoutedEventArgs e) => OpenPicture(edit: false);

    void OpenPicture(bool edit)
    {
        if (leaving) return;
        leaving = true;
        PictureClicked?.Invoke(this, edit);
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
