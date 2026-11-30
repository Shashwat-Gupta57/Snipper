using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using Snipper.Core;

namespace Snipper.App;

/// <summary>Covers one monitor with its frozen picture; the user picks what to capture on it.</summary>
public partial class OverlayWindow : Window
{
    readonly DesktopItem monitor;
    readonly BitmapSource frozen;
    readonly List<DesktopItem> windows;
    (int X, int Y)? dragStart;
    Int32Rect? highlight; // physical desktop pixels
    nint hoverWindow;
    readonly RectangleGeometry screen = new(), hole = new(Rect.Empty);

    public event Action? Cancelled;
    public event Action? SettingsRequested;
    public event Action<Selection>? Selected;
    public bool HasToolbar { get; }

    public OverlayWindow(DesktopItem monitor, BitmapSource frozen, List<DesktopItem> windows, bool hasToolbar)
    {
        (this.monitor, this.frozen, this.windows, HasToolbar) = (monitor, frozen, windows, hasToolbar);
        InitializeComponent();
        Frozen.Source = frozen;
        Dim.Data = new GeometryGroup { FillRule = FillRule.EvenOdd, Children = { screen, hole } };
        Outline.Data = hole;
        Toolbar.Visibility = hasToolbar ? Visibility.Visible : Visibility.Collapsed;

        Arrange();
        (Options.Video ? VideoButton : PhotoButton).IsChecked = true;
        (Options.Shape switch { Shape.Window => WindowButton, Shape.Screen => ScreenButton, _ => AreaButton }).IsChecked = true;
        foreach (var b in Durations.Children.OfType<RadioButton>())
            b.IsChecked = (string)b.Tag == Options.Seconds.ToString();
        // Not Click: screen readers select radio buttons without clicking them.
        Bar.AddHandler(System.Windows.Controls.Primitives.ToggleButton.CheckedEvent, new RoutedEventHandler(OnOption));
        ApplyOptions();

        if (!Options.Video)
        {
            DurationsClip.SetValue(Bar.LengthProperty, 0.0);
            Durations.Visibility = Visibility.Collapsed;
            Durations.Opacity = 0;
        }
        Motion.BeforeDrop(Bar, Hint);
        // Not Loaded: the first frame takes longest, and would swallow the start of the movement.
        ContentRendered += (_, _) =>
        {
            Motion.Drop(Bar, Items.Children.OfType<FrameworkElement>().SelectMany(i => i == DurationsClip ? Durations.Children.OfType<FrameworkElement>() : [i]));
            Motion.Show(this, VisibilityLevelProperty);
            Motion.Fade(Hint, 0, 1, 250);
            var ready = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(600) }; // not while it moves
            ready.Tick += (_, _) =>
            {
                ready.Stop();
                WarmUp();
            };
            ready.Start();
        };

        SourceInitialized += (_, _) =>
        {
            var handle = new WindowInteropHelper(this).Handle;
            SetWindowLongW(handle, -20 /* extended style */, GetWindowLongW(handle, -20) | 0x80000 /* layered */);
            SetLevel(0);
            Place();
            if (!hasToolbar) return;
            // Esc works wherever the keyboard is: Windows doesn't always let a window opened by a shortcut have it.
            RegisterHotKey(handle, 1, 0x4000 /* no repeat */, KeyInterop.VirtualKeyFromKey(Key.Escape));
            HwndSource.FromHwnd(handle).AddHook((nint _, int message, nint _, nint _, ref bool handled) =>
            {
                if (message == 0x0312 /* WM_HOTKEY */) Cancelled?.Invoke();
                return 0;
            });
        };
        // While recording it is hidden, not closed, and Esc belongs to others again.
        IsVisibleChanged += (_, _) => { if (!IsVisible) UnregisterHotKey(new WindowInteropHelper(this).Handle, 1); };
        // Landing on a monitor with another scale makes WPF resize the window, so put it back.
        DpiChanged += (_, _) => Dispatcher.BeginInvoke(Place);
        SizeChanged += (_, _) => Draw();
        Bar.MouseLeftButtonDown += (_, e) => e.Handled = true;
        KeyDown += (_, e) => { if (e.Key == Key.Escape) Cancelled?.Invoke(); };
        MouseLeftButtonDown += OnDown;
        MouseMove += (_, e) => Track(e);
        MouseLeave += (_, _) => { if (dragStart is null) { highlight = null; Draw(); } };
        MouseLeftButtonUp += OnUp;
        LostMouseCapture += (_, _) => dragStart = null; // e.g. Alt+Tab mid-drag
    }

    /// <summary>For the chosen edge: which way the toolbar runs, and on which side of it the hint is.</summary>
    void Arrange()
    {
        Bar.Attach(Toolbar);
        Bar.HorizontalAlignment = HorizontalAlignment.Center;
        Bar.VerticalAlignment = VerticalAlignment.Center;
        Toolbar.Orientation = Bar.Vertical ? Orientation.Horizontal : Orientation.Vertical;
        if (Bar.Far)
        {
            Toolbar.Children.Remove(Hint);
            Toolbar.Children.Insert(0, Hint);
        }
        if (!Bar.Vertical) return;

        Bar.Padding = new(6, 8, 6, 8);
        Items.Orientation = Durations.Orientation = Orientation.Vertical;
        Durations.HorizontalAlignment = HorizontalAlignment.Center;
        Durations.VerticalAlignment = VerticalAlignment.Top;
        foreach (var line in Items.Children.OfType<Rectangle>().Concat(Durations.Children.OfType<Rectangle>()))
        {
            (line.Width, line.Height) = (26, 1);
            line.Margin = new(0, 6, 0, 6);
        }
        foreach (var button in Items.Children.OfType<ButtonBase>().Concat(Durations.Children.OfType<ButtonBase>())) button.Margin = new(0, 2, 0, 2);
        // Only icons, or it would be as wide as its longest word. The names are in the tooltips.
        foreach (var button in new[] { AreaButton, WindowButton, ScreenButton })
        {
            var parts = ((StackPanel)button.Content).Children;
            ((FrameworkElement)parts[0]).Margin = new(0);
            parts[1].Visibility = Visibility.Collapsed;
        }
        UntilStopped.Content = new TextBlock { Text = "∞", FontSize = 18, LineHeight = 18, LineStackingStrategy = LineStackingStrategy.BlockLineHeight };
    }

    void Place()    {
        var b = monitor.Bounds;
        SetWindowPos(new WindowInteropHelper(this).Handle, -1, b.X, b.Y, b.Width, b.Height, 0x0010 /* no activate */);
    }

    public static readonly DependencyProperty VisibilityLevelProperty = DependencyProperty.Register("VisibilityLevel", typeof(double), typeof(OverlayWindow),
        new PropertyMetadata(0.0, (d, e) => ((OverlayWindow)d).SetLevel((double)e.NewValue)));

    /// <summary>
    /// How much of the window shows over the desktop it pictures. Left to Windows, dimming costs nothing;
    /// fading the dimming itself redraws the whole screen on every step.
    /// </summary>
    void SetLevel(double level) =>
        SetLayeredWindowAttributes(new WindowInteropHelper(this).Handle, 0, (byte)Math.Round(255 * Math.Clamp(level, 0, 1)), 2 /* alpha */);

    /// <summary>Windows may refuse the keyboard to a window opened by a hooked key. Joining the app in front for a moment settles it.</summary>
    public void TakeKeyboard()
    {
        Activate();
        nint front = GetForegroundWindow();
        if (front == 0 || front == new WindowInteropHelper(this).Handle || IsHungAppWindow(front)) return;
        int other = GetWindowThreadProcessId(front, 0), own = GetCurrentThreadId();
        if (other == own || !AttachThreadInput(own, other, true)) return;
        SetForegroundWindow(new WindowInteropHelper(this).Handle);
        AttachThreadInput(own, other, false);
    }

    void WarmUp()
    {
        if (IsVisible && (Options.Video || Options.Shape == Shape.Window)) Screenshot.WarmUp();
    }

    void OnOption(object sender, RoutedEventArgs e)
    {
        bool wasVideo = Options.Video;
        Options.Video = VideoButton.IsChecked == true;
        if (wasVideo != Options.Video)
        {
            Motion.Follow(Bar); // it may still be opening
            Motion.Reveal(Bar, DurationsClip, Durations, Options.Video, () => Options.Video);
        }
        Options.Shape = WindowButton.IsChecked == true ? Shape.Window : ScreenButton.IsChecked == true ? Shape.Screen : Shape.Area;
        if (Durations.Children.OfType<RadioButton>().FirstOrDefault(b => b.IsChecked == true) is { } chosen)
            Options.Seconds = int.Parse((string)chosen.Tag);
        ApplyOptions();
        WarmUp();
    }

    void ApplyOptions()
    {
        var hint = (Options.Shape, Options.Video) switch
        {
            (Shape.Area, false) => "Drag to select an area",
            (Shape.Area, true) => "Drag to select an area. Recording starts when you let go.",
            (Shape.Window, false) => "Click a window",
            (Shape.Window, true) => "Click a window to start recording it",
            (_, false) => "Click anywhere to capture this screen",
            (_, true) => "Click anywhere to start recording this screen",
        };
        if (hint != Hint.Text)
        {
            Hint.Text = hint;
            Motion.Fade(Hint, 0.2, 1, 250);
        }
        highlight = null;
        Draw();
    }

    /// <summary>Leaves the way it came. The window is closed by the caller.</summary>
    public Task Retract()
    {
        IsHitTestVisible = false;
        highlight = null;
        Draw();
        Motion.Vanish(this, VisibilityLevelProperty);
        return Motion.Retract(Bar);
    }

    void OnSettings(object sender, RoutedEventArgs e) => SettingsRequested?.Invoke();

    void OnCancel(object sender, RoutedEventArgs e) => Cancelled?.Invoke();

    void OnDown(object sender, MouseButtonEventArgs e)
    {
        if (Options.Shape != Shape.Area) return;
        dragStart = Position(e);
        CaptureMouse();
        Track(e);
    }

    void OnUp(object sender, MouseButtonEventArgs e)
    {
        Track(e);
        // Releasing capture raises another MouseMove, which would reset these.
        var (dragged, picked) = (dragStart is not null, highlight);
        dragStart = null;
        ReleaseMouseCapture();
        var b = monitor.Bounds;
        switch (Options.Shape)
        {
            case Shape.Area when dragged && picked is { } h:
                // A stray click is not a selection.
                if (h.Width >= 5 && h.Height >= 5)
                    Selected?.Invoke(new(monitor, frozen, new Int32Rect(h.X - b.X, h.Y - b.Y, h.Width, h.Height), null));
                else { highlight = null; Draw(); }
                break;
            case Shape.Window when picked is not null:
                Selected?.Invoke(new(monitor, frozen, null, hoverWindow));
                break;
            case Shape.Screen when picked is not null:
                Selected?.Invoke(new(monitor, frozen, null, null));
                break;
        }
    }

    void Track(MouseEventArgs e)
    {
        var (x, y) = Position(e);
        highlight = null;
        if (dragStart is { } s)
            highlight = new(Math.Min(s.X, x), Math.Min(s.Y, y), Math.Abs(x - s.X) + 1, Math.Abs(y - s.Y) + 1);
        else if (Bar.IsMouseOver)
            { }
        else if (Options.Shape == Shape.Screen)
            highlight = monitor.Bounds;
        else if (Options.Shape == Shape.Window && windows.FirstOrDefault(w => w.Contains(x, y)) is { } hit)
            (highlight, hoverWindow) = (hit.Bounds, hit.Handle);
        Cursor = Options.Shape == Shape.Area ? Cursors.Cross : Cursors.Hand;
        Draw();
    }

    /// <summary>Where the event happened, in desktop pixels. Asking for the cursor instead can give a stale position.</summary>
    (int X, int Y) Position(MouseEventArgs e)
    {
        var p = PointToScreen(e.GetPosition(this));
        var b = monitor.Bounds;
        return (Math.Clamp((int)Math.Round(p.X), b.X, b.X + b.Width - 1), Math.Clamp((int)Math.Round(p.Y), b.Y, b.Y + b.Height - 1));
    }

    void Draw()
    {
        screen.Rect = new Rect(0, 0, ActualWidth, ActualHeight);
        var area = Rect.Empty;
        if (highlight is { } h)
        {
            double scale = VisualTreeHelper.GetDpi(this).DpiScaleX;
            area = new Rect((h.X - monitor.Bounds.X) / scale, (h.Y - monitor.Bounds.Y) / scale, h.Width / scale, h.Height / scale);
            area.Intersect(screen.Rect);
        }
        if (Options.Shape == Shape.Window) Motion.MoveTo(hole, area);
        else
        {
            // A dragged area follows the mouse exactly.
            hole.BeginAnimation(RectangleGeometry.RectProperty, null);
            hole.Rect = area;
        }
        bool show = !area.IsEmpty;
        SizeTag.Visibility = show && Options.Shape == Shape.Area ? Visibility.Visible : Visibility.Collapsed;
        if (!show) return;        SizeText.Text = $"{highlight!.Value.Width} × {highlight.Value.Height}";
        Canvas.SetLeft(SizeTag, area.X);
        Canvas.SetTop(SizeTag, area.Y > 32 ? area.Y - 30 : area.Y + 6);
    }

    [DllImport("user32")] static extern nint GetForegroundWindow();
    [DllImport("user32")] static extern bool SetForegroundWindow(nint hwnd);
    [DllImport("user32")] static extern bool IsHungAppWindow(nint hwnd);
    [DllImport("user32")] static extern int GetWindowThreadProcessId(nint hwnd, nint process);
    [DllImport("user32")] static extern bool AttachThreadInput(int thread, int to, bool attach);
    [DllImport("kernel32")] static extern int GetCurrentThreadId();
    [DllImport("user32")] static extern bool RegisterHotKey(nint hwnd, int id, int modifiers, int key);
    [DllImport("user32")] static extern bool UnregisterHotKey(nint hwnd, int id);
    [DllImport("user32")] static extern int GetWindowLongW(nint hwnd, int index);
    [DllImport("user32")] static extern int SetWindowLongW(nint hwnd, int index, int value);
    [DllImport("user32")] static extern bool SetLayeredWindowAttributes(nint hwnd, uint key, byte alpha, uint flags);
    [DllImport("user32")] static extern bool SetWindowPos(nint hwnd, nint after, int x, int y, int w, int h, uint flags);
}
