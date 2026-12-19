using System.Globalization;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Snipper.Core;

namespace Snipper.App;

/// <summary>The result bar grown into an editor for its recording: shorten it, cut parts out, change its speed, take the sound away.</summary>
public partial class VideoWindow : Window
{
    const double FilmHeight = 52, Grip = 12;
    const int Pictures = 16, Peaks = 2000;
    static readonly double[] Rates = [0.5, 1, 1.5, 2, 4];

    readonly DesktopItem monitor;
    readonly Size small;
    readonly string path;
    readonly CancellationTokenSource closing = new();
    double aspect = 16 / 9.0;
    VideoFile? video;
    Cuts? cuts;
    VideoPlayer? player;
    WriteableBitmap? screen;
    IReadOnlyList<BitmapSource> film = [];
    float[] peaks = [];
    CancellationTokenSource? exporting;
    double at;      // seconds of the original
    Part? trimming; // the part whose end is being dragged
    Part trimmed;   // and what it will be
    bool trimStart, scrubbing, playing, discard, leaving, showing;
    int drawn;      // 1 while a new picture waits to be shown

    /// <summary>Writes the result. Throws when it can't, and the editor stays open.</summary>
    internal Func<VideoFile, Cuts, Action<double>, CancellationToken, Task>? Export;
    /// <summary>After exporting, once the editor is out of sight. With the picture that was showing.</summary>
    public event Action<BitmapSource?>? Finished;

    /// <param name="first">Shown until the video is open.</param>
    /// <param name="from">Size of the island it grows from.</param>
    /// <param name="small">Size it closes to.</param>
    public VideoWindow(DesktopItem monitor, string path, BitmapSource? first, Size from, Size small)
    {
        (this.monitor, this.path, this.small) = (monitor, path, small);
        InitializeComponent();
        Bar.Attach(Bar);
        (Bar.Width, Bar.Height) = (from.Width, from.Height);
        Film.Draw = DrawFilm;
        Marks.Draw = DrawMarks;
        foreach (double r in Rates)
        {
            var button = new RadioButton { Content = $"{r.ToString(CultureInfo.CurrentCulture)}×", Tag = r, GroupName = "Speed", IsChecked = r == 1, Style = (Style)FindResource("Segment") };
            AutomationProperties.SetName(button, $"Speed {button.Content}");
            button.Checked += (_, _) => { if (!showing) cuts?.SetSpeed(r); };
            SpeedChoices.Children.Add(button);
        }
        Editing.IsEnabled = Timeline.IsEnabled = ExportButton.IsEnabled = UndoButton.IsEnabled = RedoButton.IsEnabled = false;
        if (first is not null) (Screen.Source, aspect) = (first, (double)first.PixelWidth / first.PixelHeight);

        SourceInitialized += (_, _) =>
        {
            // Like the bar it grows from, it stays in front and out of captures.
            SetWindowDisplayAffinity(new WindowInteropHelper(this).Handle, 0x11 /* WDA_EXCLUDEFROMCAPTURE */);
            Place();
        };
        DpiChanged += (_, _) => Dispatcher.BeginInvoke(Place);
        SizeChanged += (_, _) => Fit();
        ContentRendered += async (_, _) =>
        {
            Motion.Unfold(Bar, from, View, Editing.Children.OfType<FrameworkElement>(), Heading);
            await Open();
        };
        View.MouseLeftButtonDown += (_, _) => Toggle();
        Timeline.MouseLeftButtonDown += OnGrab;
        Timeline.MouseMove += OnDrag;
        Timeline.MouseLeftButtonUp += (_, _) => Timeline.ReleaseMouseCapture();
        Timeline.LostMouseCapture += (_, _) => LetGo();
        Timeline.SizeChanged += (_, _) => { Film.InvalidateVisual(); Update(); };
        PreviewKeyDown += OnKey;
        Closing += (_, e) => { if (!leaving) { e.Cancel = true; Cancel(); } };
        Closed += (_, _) =>
        {
            CompositionTarget.Rendering -= Tick;
            closing.Cancel();
            exporting?.Cancel();
            player?.Dispose();
        };
    }

    double Dpi => VisualTreeHelper.GetDpi(this).DpiScaleX;

    void Place()
    {
        var b = Desktop.WorkArea(monitor);
        SetWindowPos(new WindowInteropHelper(this).Handle, 0, b.X, b.Y, b.Width, b.Height, 0x0004 /* keep order */);
    }

    /// <summary>A modest size: every picture of the video is drawn by the processor.</summary>
    void Fit()
    {
        const double frame = 2 * Island.Gap + 2, others = 52 + 14 + 92 + 58;
        double width = Math.Max(200, Math.Min(ActualWidth - frame - 48, 860)), height = Math.Max(120, Math.Min(ActualHeight - frame - others, 500));
        if (width / height > aspect) width = height * aspect;
        else height = width / aspect;
        (View.Width, View.Height) = (Math.Round(width), Math.Round(height));
        var all = new Rect(0, 0, View.Width, View.Height);
        Corners.Data = new GeometryGroup { Children = { new RectangleGeometry(Rect.Inflate(all, 1, 1)), new RectangleGeometry(all, 10, 10) } };
        Body.Width = Math.Max(0, Math.Min(ActualWidth - frame, Math.Max(760, width + 48)));
        Body.Height = height + others;
    }

    async Task Open()
    {
        try
        {
            video = await VideoFile.OpenAsync(path);
            if (leaving) return;
            aspect = (double)video.Width / video.Height;
            Fit();
            var made = new VideoPlayer(video, Math.Max(2, (int)Math.Round(View.Width * Dpi)), Math.Max(2, (int)Math.Round(View.Height * Dpi)));
            player = made;
            screen = new WriteableBitmap(made.Width, made.Height, 96, 96, PixelFormats.Bgr32, null);
            made.Drawn += () => { if (Interlocked.Exchange(ref drawn, 1) == 0) Dispatcher.BeginInvoke(ShowPicture); };
            made.Failed += m => Dispatcher.BeginInvoke(() => Fail($"Windows can't play this video: {m}"));
            cuts = new Cuts(video.Length, video.Fps);
            cuts.Changed += OnChanged;
            Editing.IsEnabled = Timeline.IsEnabled = true;
            SoundButton.IsEnabled = video.HasSound;
            if (!video.HasSound) AutomationProperties.SetName(SoundButton, "This video has no sound");
            OnChanged();
            Timeline.Focus();

            var sound = video.HasSound ? Task.Run(() => video.Loudness(Peaks, closing.Token)) : Task.FromResult<float[]>([]);
            film = await video.Film(Pictures, (int)(FilmHeight * Dpi));
            Film.InvalidateVisual();
            peaks = await sound;
            Film.InvalidateVisual();
        }
        catch (Exception e)
        {
            // Without film or waveform it can still be edited.
            if (!leaving) Fail(cuts is null ? $"Windows can't open this video: {e.Message}" : $"The timeline is incomplete: {e.Message}");
        }
    }

    void Fail(string text)
    {
        Message.Foreground = (Brush)FindResource("Danger");
        Message.Text = text;
        Message.ToolTip = text; // it may be cut off
    }

    void ShowPicture()
    {
        Volatile.Write(ref drawn, 0);
        if (leaving || player is null || screen is null) return;
        // While playing, nothing that was cut away flashes up before the jump over it.
        if (playing && Next(player.Position) is not null) return;
        player.Use(p => screen.WritePixels(new(0, 0, player.Width, player.Height), p, player.Width * 4, 0));
        if (Screen.Source == screen) return;
        Screen.Source = screen;
        // It has the size it is shown at. Smoothing it would halve the pictures per second.
        RenderOptions.SetBitmapScalingMode(Screen, BitmapScalingMode.NearestNeighbor);
    }

    // ---- What is kept

    void OnChanged()
    {
        showing = true;
        foreach (var b in SpeedChoices.Children.OfType<RadioButton>()) b.IsChecked = (double)b.Tag == cuts!.Speed;
        showing = false;
        (player!.Speed, player.Muted) = (cuts!.Speed, !cuts.Sound);
        (UndoButton.IsEnabled, RedoButton.IsEnabled, ExportButton.IsEnabled) = (cuts.CanUndo, cuts.CanRedo, cuts.Any);
        if (video!.HasSound)
        {
            SoundIcon.Text = cuts.Sound ? "\uE767" : "\uE74F";
            AutomationProperties.SetName(SoundButton, cuts.Sound ? "Remove the sound (M)" : "Bring the sound back (M)");
        }
        else SoundIcon.Text = "\uE74F";
        AskToDiscard(false);
        Message.Foreground = (Brush)FindResource("Muted");
        Message.Text = cuts.Any ? $"New length {Format(cuts.ResultLength)}" : "";
        Message.ToolTip = null;
        Film.InvalidateVisual();
        Update();
    }

    /// <summary>Everything that depends on where it is.</summary>
    void Update()
    {
        if (cuts is null) return;
        ShowTime();
        bool kept = cuts.At(at).Kept;
        RemoveButton.Content = kept ? "Remove" : "Restore";
        AutomationProperties.SetName(RemoveButton, kept ? "Remove this part (Delete)" : "Restore this part (Delete)");
        RemoveButton.IsEnabled = !kept || cuts.Kept.Count > 1;
        Marks.InvalidateVisual();
    }

    void ShowTime()
    {
        HeadAt.X = X(at);
        Clock.Text = $"{Format(at)} / {Format(cuts!.Length)}";
        SplitButton.IsEnabled = cuts.CanSplit(at);
    }

    static string Format(double seconds) => TimeSpan.FromSeconds(seconds).ToString(seconds >= 3600 ? @"h\:mm\:ss\.f" : @"m\:ss\.f");

    internal void GoTo(double t)
    {
        at = cuts!.Snap(Math.Clamp(t, 0, cuts.Length));
        // At the very end there is no picture.
        player!.Seek(Math.Min(at, cuts.Length - 1 / video!.Fps));
        Update();
    }

    // ---- Playing

    internal void Toggle()
    {
        if (cuts is null || exporting is not null) return;
        if (playing) { Stop(); return; }
        // From the start again once it has reached the end.
        double start = at >= cuts.Kept[^1].End - 1 / video!.Fps ? cuts.Kept[0].Start : Next(at) ?? at;
        if (start != at) GoTo(start);
        playing = true;
        View.RenderTransform = Transform.Identity; // opening leaves it a trace larger, so that every picture would be scaled
        PlayIcon.Text = "\uE769";
        AutomationProperties.SetName(PlayButton, "Pause (Space)");
        player!.Play();
        CompositionTarget.Rendering += Tick;
    }

    void Stop()
    {
        if (!playing) return;
        playing = false;
        CompositionTarget.Rendering -= Tick;
        player!.Pause();
        at = cuts!.Snap(at);
        PlayIcon.Text = "\uE768";
        AutomationProperties.SetName(PlayButton, "Play (Space)");
        Update();
    }

    /// <summary>Where to go on from a time that was cut away. Null when it is kept, or nothing follows.</summary>
    double? Next(double t) => cuts!.Kept.Any(p => t >= p.Start && t < p.End) ? null : cuts.Kept.Where(p => p.Start > t).Select(p => (double?)p.Start).FirstOrDefault();

    void Tick(object? sender, EventArgs e)
    {
        double now = player!.Position, end = cuts!.Kept[^1].End;
        // The player may stop a little before the end.
        if (now >= end - 0.5 / video!.Fps || player.Ended)
        {
            at = end;
            Stop();
            return;
        }
        if (Next(now) is { } next) player.Seek(now = next);
        if (now == at) return;
        bool other = cuts.At(now) != cuts.At(at);
        at = now;
        if (other) Update();
        else ShowTime();
    }

    // ---- The timeline

    double X(double t) => t / cuts!.Length * Timeline.ActualWidth;
    double Time(double x) => x / Math.Max(1, Timeline.ActualWidth) * cuts!.Length;

    /// <summary>The end of the chosen part that can be held here: true is its start.</summary>
    bool? EndAt(double x)
    {
        var (part, kept) = cuts!.At(at);
        double start = Math.Abs(x - X(part.Start)), end = Math.Abs(x - X(part.End));
        return !kept || Math.Min(start, end) > Grip ? null : start < end;
    }

    void OnGrab(object sender, MouseButtonEventArgs e)
    {
        if (cuts is null) return;
        Timeline.Focus();
        Timeline.CaptureMouse();
        Grab(e.GetPosition(Timeline).X);
    }

    void OnDrag(object sender, MouseEventArgs e)
    {
        if (cuts is null) return;
        double x = e.GetPosition(Timeline).X;
        Drag(x);
        if (trimming is null && !scrubbing) Timeline.Cursor = EndAt(x) is null ? Cursors.Arrow : Cursors.SizeWE;
    }

    internal void Grab(double x)
    {
        Stop();
        if (EndAt(x) is { } start)
        {
            trimStart = start;
            trimming = trimmed = cuts!.At(at).Part;
            return;
        }
        scrubbing = true;
        GoTo(Time(x));
    }

    internal void Drag(double x)
    {
        if (scrubbing) GoTo(Time(x));
        if (trimming is not { } part) return;
        at = cuts!.Limit(part, trimStart, cuts.Snap(Time(x)));
        trimmed = trimStart ? part with { Start = at } : part with { End = at };
        player!.Seek(trimStart ? at : Math.Max(part.Start, at - 1 / video!.Fps)); // the last picture that stays
        ShowTime();
        Marks.InvalidateVisual();
    }

    internal void LetGo()
    {
        scrubbing = false;
        if (trimming is not { } part) return;
        trimming = null;
        cuts!.Replace(part, trimmed);
        Update();
    }

    void DrawFilm(DrawingContext dc)
    {
        double width = Timeline.ActualWidth, height = Timeline.ActualHeight;
        if (width <= 0) return;
        dc.PushClip(new RectangleGeometry(new(0, 0, width, height), 8, 8));
        dc.DrawRectangle((Brush)FindResource("Card"), null, new(0, 0, width, height));
        if (film.Count > 0)
        {
            // As many as fit in their own shape, so that none is squeezed.
            double wide = FilmHeight * film[0].PixelWidth / film[0].PixelHeight;
            for (double x = 0; x < width; x += wide)
                dc.DrawImage(film[Math.Min(film.Count - 1, (int)((x + wide / 2) / width * film.Count))], new(x, 0, wide, FilmHeight));
        }
        if (peaks.Length > 0)
        {
            double middle = (FilmHeight + height) / 2, most = (height - FilmHeight) / 2 - 3;
            var wave = new StreamGeometry();
            using (var g = wave.Open())
                for (double x = 1.5; x < width; x += 3)
                {
                    int first = Math.Min(peaks.Length - 1, (int)(x / width * peaks.Length)), last = Math.Clamp((int)((x + 3) / width * peaks.Length), first + 1, peaks.Length);
                    double h = Math.Max(0.75, Math.Sqrt(peaks[first..last].Max()) * most); // the root, so that quiet sounds are seen too
                    g.BeginFigure(new(x, middle - h), false, false);
                    g.LineTo(new(x, middle + h), true, false);
                }
            dc.DrawGeometry(null, new Pen((Brush)FindResource(cuts is { Sound: false } ? "Line" : "Accent"), 2), wave);
        }
        dc.Pop();
    }

    void DrawMarks(DrawingContext dc)
    {
        if (cuts is null) return;
        double width = Timeline.ActualWidth, height = Timeline.ActualHeight, end = 0;
        var dim = new SolidColorBrush(Color.FromArgb(0xC8, 0x0B, 0x0B, 0x0C));
        dc.PushClip(new RectangleGeometry(new(0, 0, width, height), 8, 8));
        foreach (var p in cuts.Kept.Select(p => p == trimming ? trimmed : p).Append(new(cuts.Length, cuts.Length)))
        {
            if (p.Start > end) dc.DrawRectangle(dim, null, new(X(end), 0, X(p.Start) - X(end), height));
            else if (end > 0 && end < cuts.Length) dc.DrawRectangle(Brushes.Black, null, new(X(end) - 1.5, 0, 3, height)); // split here
            end = p.End;
        }
        dc.Pop();

        var (part, kept) = trimming is null ? cuts.At(at) : (trimmed, true);
        var area = new Rect(X(part.Start), 0, Math.Max(2, X(part.End) - X(part.Start)), height);
        if (!kept)
        {
            dc.DrawRoundedRectangle(null, new Pen((Brush)FindResource("Muted"), 1.5) { DashStyle = DashStyles.Dash }, area, 8, 8);
            return;
        }
        var accent = (Brush)FindResource("Accent");
        dc.DrawRoundedRectangle(null, new Pen(accent, 2.5), area, 8, 8);
        // What to hold.
        double wideness = Math.Min(10, area.Width / 2);
        foreach (double x in new[] { area.Left, area.Right - wideness })
        {
            dc.DrawRoundedRectangle(accent, null, new(x, 0, wideness, height), 5, 5);
            dc.DrawRectangle(Brushes.Black, null, new(x + wideness / 2 - 1, height / 2 - 9, 2, 18));
        }
    }

    // ---- Commands

    void OnKey(object sender, KeyEventArgs e)
    {
        bool control = Keyboard.Modifiers.HasFlag(ModifierKeys.Control), shift = Keyboard.Modifiers.HasFlag(ModifierKeys.Shift);
        if (e.Key == Key.Escape)
        {
            if (trimming is not null)
            {
                trimming = null;
                Update();
            }
            else Cancel();
            e.Handled = true;
            return;
        }
        if (cuts is null || exporting is not null || trimming is not null) return;
        // Buttons are pressed with the space bar, and the speed is chosen with the arrow keys.
        bool free = Keyboard.FocusedElement is not ButtonBase;
        double step = shift ? 1 : 1 / video!.Fps;
        switch (e.Key)
        {
            case Key.Space when free: Toggle(); break;
            case Key.Left when free: Stop(); GoTo(at - step); break;
            case Key.Right when free: Stop(); GoTo(at + step); break;
            case Key.Home: Stop(); GoTo(0); break;
            case Key.End: Stop(); GoTo(cuts.Length); break;
            case Key.S when control: Finish(); break;
            case Key.S: Split(); break;
            case Key.Delete or Key.Back: Remove(); break;
            case Key.M: Mute(); break;
            case Key.Z when control && shift: Redo(); break;
            case Key.Z when control: Undo(); break;
            case Key.Y when control: Redo(); break;
            default: return;
        }
        e.Handled = true;
    }

    internal void Split()
    {
        Stop();
        cuts!.Split(at);
    }

    internal void Remove()
    {
        Stop();
        var (part, kept) = cuts!.At(at);
        if (kept) cuts.Remove(part);
        else cuts.Restore(part);
    }

    void Mute()
    {
        if (video!.HasSound) cuts!.SetSound(!cuts.Sound);
    }

    void Undo()
    {
        Stop();
        cuts!.Undo();
    }

    void Redo()
    {
        Stop();
        cuts!.Redo();
    }

    internal async void Finish()
    {
        if (leaving || exporting is not null || cuts is not { Any: true }) return;
        Stop();
        AskToDiscard(false);
        using var stop = exporting = new CancellationTokenSource();
        ShowExporting(true);
        try
        {
            int shown = 0;
            await Export!(video!, cuts, p =>
            {
                int now = (int)(p * 100);
                if (Interlocked.Exchange(ref shown, now) != now) Dispatcher.BeginInvoke(() => ShowProgress(now));
            }, stop.Token);
            exporting = null;
            var picture = screen!.Clone();
            picture.Freeze();
            Leave(() => Finished?.Invoke(picture));
            return;
        }
        catch (OperationCanceledException) { }
        catch (Exception e) { Fail($"Couldn't export: {e.Message}"); }
        exporting = null;
        if (!leaving) ShowExporting(false);
    }

    void ShowExporting(bool on)
    {
        Done.BeginAnimation(WidthProperty, null);
        Done.Width = 0;
        Percent.Text = "Exporting…";
        (Exporting.Visibility, Editing.Visibility) = on ? (Visibility.Visible, Visibility.Collapsed) : (Visibility.Collapsed, Visibility.Visible);
        CancelButton.IsEnabled = Timeline.IsEnabled = !on;
        ExportButton.IsEnabled = !on && cuts!.Any;
        UndoButton.IsEnabled = !on && cuts!.CanUndo;
        RedoButton.IsEnabled = !on && cuts!.CanRedo;
        if (!on) Motion.Pop(Editing.Children.OfType<FrameworkElement>(), fromCentre: true);
        Keyboard.Focus(on ? StopButton : Timeline);
    }

    void ShowProgress(int percent)
    {
        if (exporting is null) return;
        Percent.Text = $"Exporting {percent}%";
        Motion.Slide(Done, WidthProperty, Track.ActualWidth * percent / 100, animate: false);
    }

    void AskToDiscard(bool ask)
    {
        discard = ask;
        CancelButton.Content = ask ? "Discard edits" : "Cancel";
        CancelButton.Style = (Style)FindResource(ask ? "Destructive" : "Plain");
        AutomationProperties.SetName(CancelButton, (string)CancelButton.Content);
    }

    /// <summary>With edits, it has to be asked for twice. While exporting, only that is stopped.</summary>
    void Cancel()
    {
        if (exporting is not null) exporting.Cancel();
        else if (!discard && cuts is { CanUndo: true }) AskToDiscard(true);
        else Leave();
    }

    async void Leave(Action? then = null)
    {
        if (leaving) return;
        Stop();
        leaving = true;
        IsHitTestVisible = false;
        await Motion.Fold(Bar, small);
        await Motion.Retract(Bar);
        Hide();
        then?.Invoke();
        Close();
    }

    void OnPlay(object sender, RoutedEventArgs e) => Toggle();
    void OnSplit(object sender, RoutedEventArgs e) => Split();
    void OnRemove(object sender, RoutedEventArgs e) => Remove();
    void OnSound(object sender, RoutedEventArgs e) => Mute();
    void OnUndo(object sender, RoutedEventArgs e) => Undo();
    void OnRedo(object sender, RoutedEventArgs e) => Redo();
    void OnExport(object sender, RoutedEventArgs e) => Finish();
    void OnStop(object sender, RoutedEventArgs e) => exporting?.Cancel();
    void OnCancel(object sender, RoutedEventArgs e) => Cancel();

    [DllImport("user32")] static extern bool SetWindowDisplayAffinity(nint hwnd, uint affinity);
    [DllImport("user32")] static extern bool SetWindowPos(nint hwnd, nint after, int x, int y, int w, int h, uint flags);
}
