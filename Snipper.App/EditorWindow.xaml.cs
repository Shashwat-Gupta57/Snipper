using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using Snipper.Core;

namespace Snipper.App;

enum Tool { Crop, Pen, Highlighter, Arrow, Box, Text, Blur }

/// <summary>Draws what it is told to.</summary>
public sealed class Sheet : FrameworkElement
{
    public Action<DrawingContext>? Draw;
    protected override void OnRender(DrawingContext dc) => Draw?.Invoke(dc);
}

/// <summary>The result bar grown into a viewer or an editor for its screenshot. The viewer can turn into the editor.</summary>
public partial class EditorWindow : Window
{
    static readonly (string Name, Color Color)[] Palette =
    [
        ("Red", Color.FromRgb(0xFF, 0x3B, 0x30)), ("Yellow", Color.FromRgb(0xFF, 0xCC, 0x00)), ("Green", Color.FromRgb(0x34, 0xC7, 0x59)),
        ("Blue", Color.FromRgb(0x0A, 0x84, 0xFF)), ("White", Colors.White), ("Black", Colors.Black),
    ];
    static readonly (string Name, int Size)[] Widths = [("Thin", 3), ("Medium", 5), ("Thick", 9)];
    const int SmallestCrop = 5;

    [Flags] enum Edges { None = 0, Left = 1, Top = 2, Right = 4, Bottom = 8, All = 15 }

    readonly DesktopItem monitor;
    readonly Picture picture;
    readonly Size from, small;
    readonly string? path;
    readonly bool full; // it began as the viewer, which takes the whole screen
    bool editing;
    double zoom = 1;
    Point pan;
    Point? panStart; // minus the mouse
    readonly List<Point> points = [];
    Tool tool = Tool.Pen;
    Color colour = Palette[0].Color;
    int size = Widths[1].Size;
    Rect crop, cropStart; // not applied yet
    Edges edges;
    TextBox? text;
    bool dragging, discard, leaving;

    /// <summary>Keeps the edited picture. Throws when it can't, and the editor stays open.</summary>
    public Action<BitmapSource>? Save;
    /// <summary>After saving, once the editor is out of sight.</summary>
    public event Action? Finished;

    /// <param name="from">Size of the island it grows from.</param>
    /// <param name="small">Size it closes to.</param>
    /// <param name="edit">False only shows the picture, until Edit is chosen.</param>
    public EditorWindow(DesktopItem monitor, BitmapSource image, Size from, Size small, bool edit, string? path)
    {
        (this.monitor, this.from, this.small, this.path, full) = (monitor, from, small, path, !edit);
        picture = new Picture(image);
        InitializeComponent();
        Bar.Attach(Bar);
        (Bar.Width, Bar.Height) = (from.Width, from.Height);
        // Scaled once, well, to the size it has on screen. Scaling it on every step of a movement takes 40 ms.
        Base.Draw = dc => dc.DrawImage(picture.Render(Math.Min(1, Dpi / Zoom)), Whole);
        Live.Draw = DrawLive;
        picture.Changed += Refresh;

        foreach (var (name, c) in Palette)
            Choice(Colours, name, new Ellipse { Width = 18, Height = 18, Fill = new SolidColorBrush(c), Stroke = (Brush)FindResource("Muted"), StrokeThickness = 1 }, c == colour, () => colour = c);
        foreach (var (name, s) in Widths)
            Choice(Sizes, name, new Ellipse { Width = s + 3, Height = s + 3, Fill = (Brush)FindResource("Text") }, s == size, () => size = s);
        foreach (var b in Tools.Children.OfType<RadioButton>())
        {
            b.IsChecked = (string)b.Tag == tool.ToString();
            b.Checked += (_, _) => Choose(Enum.Parse<Tool>((string)b.Tag));
        }

        OpenButton.Visibility = FolderButton.Visibility = path is null ? Visibility.Collapsed : Visibility.Visible;
        Show(edit);

        ClickedAway.Watch(this, () => { if (!editing) Leave(); }); // edits stay until they are saved or discarded
        SourceInitialized += (_, _) =>
        {
            // Like the bar it grows from, it stays in front and out of captures.
            SetWindowDisplayAffinity(new WindowInteropHelper(this).Handle, 0x11 /* WDA_EXCLUDEFROMCAPTURE */);
            Place();
        };
        DpiChanged += (_, _) => Dispatcher.BeginInvoke(Place);
        SizeChanged += (_, _) => Fit();
        ContentRendered += (_, _) =>
            Motion.Unfold(Bar, from, View, new[] { Tools, Colours, Sizes }.SelectMany(p => p.Children.OfType<FrameworkElement>()), Heading);
        View.SizeChanged += (_, _) =>
        {
            Base.InvalidateVisual();
            Live.InvalidateVisual();
            ShowInfo();
        };
        Stage.MouseLeftButtonDown += (_, e) =>
        {
            if (!editing) return; // the frame moves the picture instead
            Stage.CaptureMouse();
            Begin(e.GetPosition(Stage));
            e.Handled = true;
        };
        Stage.MouseMove += (_, e) => Drag(e.GetPosition(Stage));
        Stage.MouseLeftButtonUp += (_, _) => { End(); Stage.ReleaseMouseCapture(); };
        Frame.MouseWheel += (_, e) => Magnified(e.GetPosition(Frame), Math.Pow(1.25, e.Delta / 120.0));
        Frame.MouseLeftButtonDown += OnFrameDown;
        Frame.MouseMove += (_, e) => { if (panStart is { } s) MoveTo(s + (Vector)e.GetPosition(Frame), follow: false); };
        Frame.MouseLeftButtonUp += (_, _) => Frame.ReleaseMouseCapture();
        Frame.LostMouseCapture += (_, _) => panStart = null;
        Stage.LostMouseCapture += (_, _) => Abandon(); // e.g. Alt+Tab mid-drag
        KeyDown += OnKey;
        Closing += (_, e) => { if (!leaving) { e.Cancel = true; Cancel(); } };
    }

    static void Choice(Panel panel, string name, UIElement content, bool chosen, Action choose)
    {
        var button = new RadioButton { Content = content, GroupName = panel.Name, IsChecked = chosen, MinWidth = 34, Padding = new(6) };
        AutomationProperties.SetName(button, name);
        button.Checked += (_, _) => choose();
        panel.Children.Add(button);
    }

    double Dpi => VisualTreeHelper.GetDpi(this).DpiScaleX;

    void Place()
    {
        var b = Desktop.WorkArea(monitor);
        SetWindowPos(new WindowInteropHelper(this).Handle, 0, b.X, b.Y, b.Width, b.Height, 0x0004 /* keep order */);
    }

    /// <summary>The editor is large enough for the picture at its real size, if the screen is.</summary>
    void Fit()
    {
        const double frame = 2 * Island.Gap + 2;
        Body.Width = Math.Max(0, Math.Min(ActualWidth - frame, full ? ActualWidth : Math.Max(720, picture.Crop.Width / Dpi + 40)));
        Body.Height = Math.Max(0, Math.Min(ActualHeight - frame, full ? ActualHeight : Math.Max(460, picture.Crop.Height / Dpi + 140)));
        Refresh();
    }

    void Show(bool edit)
    {
        editing = edit;
        Editing.Visibility = UndoButton.Visibility = RedoButton.Visibility = DoneButton.Visibility = edit ? Visibility.Visible : Visibility.Collapsed;
        Actions.Visibility = edit ? Visibility.Collapsed : Visibility.Visible;
        Stage.Cursor = edit ? Cursors.Cross : Cursors.Arrow;
        AskToDiscard(false);
        ShowInfo();
    }

    void ShowInfo() =>
        Info.Text = editing ? "" : $"{picture.Crop.Width} × {picture.Crop.Height}   {Math.Round(100 * Dpi / Zoom)}%";

    /// <param name="at">Stays where it is, in the frame.</param>
    internal void Magnified(Point at, double factor)
    {
        double to = Math.Clamp(zoom * factor, 1, 16);
        var moved = at + (pan - at) * (to / zoom);
        zoom = to;
        Motion.Follow(Magnify, ScaleTransform.ScaleXProperty, zoom);
        Motion.Follow(Magnify, ScaleTransform.ScaleYProperty, zoom);
        MoveTo(moved, follow: true);
        Base.InvalidateVisual();
        Live.InvalidateVisual();
        ShowInfo();
    }

    /// <summary>The magnified picture never leaves the frame.</summary>
    void MoveTo(Point to, bool follow)
    {
        pan = new(Math.Clamp(to.X, Frame.ActualWidth * (1 - zoom), 0), Math.Clamp(to.Y, Frame.ActualHeight * (1 - zoom), 0));
        foreach (var (property, value) in new[] { (TranslateTransform.XProperty, pan.X), (TranslateTransform.YProperty, pan.Y) })
        {
            if (follow) Motion.Follow(Pan, property, value);
            else
            {
                Pan.BeginAnimation(property, null);
                Pan.SetValue(property, value);
            }
        }
    }

    void OnFrameDown(object sender, MouseButtonEventArgs e)
    {
        if (editing) return;
        if (e.ClickCount == 2)
        {
            // Between the whole picture and its real pixels, or twice its size when it is shown real already.
            double real = Zoom / Dpi;
            Magnified(e.GetPosition(Frame), zoom > 1 ? 0 : real > 1.01 ? real : 2);
            return;
        }
        panStart = pan - (Vector)e.GetPosition(Frame);
        Frame.CaptureMouse();
    }

    /// <summary>Shows the picture as it is now.</summary>
    void Refresh()
    {
        (Stage.Width, Stage.Height) = (picture.Crop.Width, picture.Crop.Height);
        (View.MaxWidth, View.MaxHeight) = (picture.Crop.Width / Dpi, picture.Crop.Height / Dpi);
        (UndoButton.IsEnabled, RedoButton.IsEnabled) = (picture.CanUndo, picture.CanRedo);
        AskToDiscard(false);
        Message.Text = "";
        Base.InvalidateVisual();
        ResetCrop();
    }

    internal void Choose(Tool next)
    {
        Settle();
        tool = next;
        Looks.Visibility = tool is Tool.Crop or Tool.Blur ? Visibility.Hidden : Visibility.Visible;
        ApplyButton.Visibility = tool == Tool.Crop ? Visibility.Visible : Visibility.Hidden;
        Stage.Cursor = tool == Tool.Text ? Cursors.IBeam : Cursors.Cross;
        Live.InvalidateVisual();
    }

    /// <summary>Applies what is still open: text being typed, and a chosen crop.</summary>
    void Settle()
    {
        CommitText();
        if (CropChosen) picture.CropTo(ToPicture(crop));
    }

    Rect Whole => new(0, 0, picture.Crop.Width, picture.Crop.Height);
    bool CropChosen => tool == Tool.Crop && crop != Whole;
    /// <summary>Picture pixels per unit on screen.</summary>
    double Zoom => View.ActualWidth > 0 ? picture.Crop.Width / View.ActualWidth / zoom : 1;
    double LineWidth => size * Dpi;

    void ResetCrop()
    {
        crop = Whole;
        Live.InvalidateVisual();
    }

    /// <summary>From the shown part to the whole picture, in whole pixels and never outside the shown part.</summary>
    Int32Rect ToPicture(Rect r)
    {
        r.Intersect(Whole);
        if (r.IsEmpty) return Int32Rect.Empty;
        int x = (int)Math.Round(r.X), y = (int)Math.Round(r.Y);
        return new(picture.Crop.X + x, picture.Crop.Y + y, (int)Math.Round(r.Right) - x, (int)Math.Round(r.Bottom) - y);
    }

    internal void Begin(Point p)
    {
        if (text is not null) { CommitText(); return; } // the click only ends the typing
        if (tool == Tool.Text) { StartText(p); return; }
        dragging = true;
        points.Clear();
        points.Add(p);
        if (tool == Tool.Crop) Grab(p);
        Live.InvalidateVisual();
    }

    internal void Drag(Point p)
    {
        if (!dragging) return;
        if (tool is not (Tool.Pen or Tool.Highlighter) && points.Count > 1) points[1] = p;
        else if ((p - points[^1]).Length >= 1.5) points.Add(p);
        if (tool == Tool.Crop) MoveCrop(p - points[0]);
        Live.InvalidateVisual();
    }

    internal void End()
    {
        if (!dragging) return;
        dragging = false;
        if (tool == Tool.Crop)
        {
            if (crop.Width < SmallestCrop || crop.Height < SmallestCrop) ResetCrop(); // a stray click
        }
        else if (tool == Tool.Blur)
        {
            var area = points.Count > 1 ? ToPicture(new(points[0], points[1])) : Int32Rect.Empty;
            if (area.Width > 0 && area.Height > 0) picture.Blur(area);
        }
        else if (Mark() is { } mark)
            picture.Add(new DrawingGroup { Children = { mark }, Transform = new TranslateTransform(picture.Crop.X, picture.Crop.Y) });
        points.Clear();
        Live.InvalidateVisual();
    }

    void Abandon()
    {
        if (!dragging) return;
        dragging = false;
        points.Clear();
        ResetCrop();
    }

    /// <summary>What is being drawn, or null when it is nothing yet.</summary>
    Drawing? Mark()
    {
        var brush = new SolidColorBrush(tool == Tool.Highlighter ? Color.FromArgb(0x66, colour.R, colour.G, colour.B) : colour);
        var pen = new Pen(brush, LineWidth * (tool == Tool.Highlighter ? 4 : 1)) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round };
        if (tool is Tool.Pen or Tool.Highlighter) return new GeometryDrawing(null, pen, Stroke());
        if (points.Count < 2 || (points[1] - points[0]).Length < 3) return null; // a stray click
        if (tool == Tool.Box) return new GeometryDrawing(null, pen, new RectangleGeometry(new(points[0], points[1])));

        var along = points[1] - points[0];
        double head = Math.Min(along.Length, pen.Thickness * 4.5);
        along.Normalize();
        var across = new Vector(-along.Y, along.X) * head * 0.6;
        var back = points[1] - along * head;
        var arrow = new StreamGeometry();
        using (var g = arrow.Open())
        {
            g.BeginFigure(points[0], false, false);
            g.LineTo(points[1], true, true);
            g.BeginFigure(back + across, false, false);
            g.PolyLineTo([points[1], back - across], true, true);
        }
        return new GeometryDrawing(null, pen, arrow);
    }

    /// <summary>A smooth line through the points. A single one is a dot.</summary>
    StreamGeometry Stroke()
    {
        var line = new StreamGeometry();
        using var g = line.Open();
        g.BeginFigure(points[0], false, false);
        for (int i = 1; i < points.Count - 1; i++)
            g.QuadraticBezierTo(points[i], points[i] + (points[i + 1] - points[i]) / 2, true, true);
        // A line of no length is not drawn, not even its ends.
        g.LineTo(points.Count > 1 ? points[^1] : points[0] + new Vector(0.01, 0), true, true);
        return line;
    }

    void DrawLive(DrawingContext dc)
    {
        if (tool == Tool.Crop) DrawCrop(dc);
        else if (!dragging) return;
        else if (tool != Tool.Blur) dc.DrawDrawing(Mark() ?? new DrawingGroup());
        else if (points.Count > 1)
            dc.DrawRectangle(new SolidColorBrush(Color.FromArgb(0x90, 0x80, 0x80, 0x80)), new Pen(Brushes.White, 1.5 * Zoom), new(points[0], points[1]));
    }

    void DrawCrop(DrawingContext dc)
    {
        var accent = (Brush)FindResource("Accent"); // white would not show on a white page
        dc.DrawGeometry(new SolidColorBrush(Color.FromArgb(0x90, 0, 0, 0)), null,
            new CombinedGeometry(GeometryCombineMode.Exclude, new RectangleGeometry(Whole), new RectangleGeometry(crop)));
        dc.DrawRectangle(null, new Pen(accent, 1.5 * Zoom), crop);
        // What to hold: the corners and the middle of each side.
        double w = Math.Min(4 * Zoom, Math.Min(crop.Width, crop.Height)), length = Math.Min(22 * Zoom, Math.Min(crop.Width, crop.Height) / 3);
        foreach (var at in new[] { 0, 0.5, 1 })
        {
            double x = crop.Left + (crop.Width - length) * at, y = crop.Top + (crop.Height - length) * at;
            dc.DrawRectangle(accent, null, new(x, crop.Top, length, w));
            dc.DrawRectangle(accent, null, new(x, crop.Bottom - w, length, w));
            dc.DrawRectangle(accent, null, new(crop.Left, y, w, length));
            dc.DrawRectangle(accent, null, new(crop.Right - w, y, w, length));
        }
    }

    /// <summary>Near an edge or corner moves that, inside moves the frame, anywhere else starts a new one.</summary>
    void Grab(Point p)
    {
        double reach = 14 * Zoom;
        var around = crop;
        around.Inflate(reach, reach);
        edges = Edges.None;
        if (around.Contains(p))
        {
            if (Math.Abs(p.X - crop.Left) < reach) edges |= Edges.Left;
            else if (Math.Abs(p.X - crop.Right) < reach) edges |= Edges.Right;
            if (Math.Abs(p.Y - crop.Top) < reach) edges |= Edges.Top;
            else if (Math.Abs(p.Y - crop.Bottom) < reach) edges |= Edges.Bottom;
        }
        cropStart = crop;
        if (edges != Edges.None) return;
        if (crop != Whole && crop.Contains(p)) edges = Edges.All;
        else (edges, cropStart) = (Edges.Right | Edges.Bottom, new(p, p));
    }

    void MoveCrop(Vector by)
    {
        if (edges == Edges.All)
        {
            by.X = Math.Clamp(by.X, -cropStart.Left, Whole.Width - cropStart.Right);
            by.Y = Math.Clamp(by.Y, -cropStart.Top, Whole.Height - cropStart.Bottom);
        }
        double X(double x, Edges edge) => Math.Round(Math.Clamp(edges.HasFlag(edge) ? x + by.X : x, 0, Whole.Width));
        double Y(double y, Edges edge) => Math.Round(Math.Clamp(edges.HasFlag(edge) ? y + by.Y : y, 0, Whole.Height));
        crop = new(new Point(X(cropStart.Left, Edges.Left), Y(cropStart.Top, Edges.Top)), new Point(X(cropStart.Right, Edges.Right), Y(cropStart.Bottom, Edges.Bottom)));
    }

    void StartText(Point p)
    {
        double height = LineWidth * 6;
        var brush = new SolidColorBrush(colour);
        var at = new Point(p.X, p.Y - height * 0.65);
        text = new TextBox
        {
            FontFamily = new("Segoe UI Variable Display, Segoe UI"), FontSize = height, FontWeight = FontWeights.SemiBold, Foreground = brush, CaretBrush = brush,
            Background = Brushes.Transparent, BorderThickness = new(0), Padding = new(0), MinWidth = height, Tag = at,
        };
        AutomationProperties.SetName(text, "Text to add");
        Canvas.SetLeft(text, at.X - 2); // a text box indents its text by 2
        Canvas.SetTop(text, at.Y);
        text.LostKeyboardFocus += (_, _) => CommitText();
        TextLayer.Children.Add(text);
        // Once the click is over, or it would take the focus back.
        Dispatcher.BeginInvoke(() => text?.Focus(), DispatcherPriority.Input);
    }

    /// <param name="keep">False throws the text away.</param>
    void CommitText(bool keep = true)
    {
        if (text is not { } box) return;
        text = null; // removing it takes the focus, which comes back here
        TextLayer.Children.Remove(box);
        if (!keep || box.Text.Trim() == "") return;
        var at = (Point)box.Tag;
        var letters = new FormattedText(box.Text, System.Globalization.CultureInfo.CurrentUICulture, FlowDirection.LeftToRight,
            new Typeface(box.FontFamily, box.FontStyle, box.FontWeight, box.FontStretch), box.FontSize, box.Foreground, 1);
        var mark = new DrawingGroup();
        using (var dc = mark.Open()) dc.DrawText(letters, new(at.X + picture.Crop.X, at.Y + picture.Crop.Y));
        picture.Add(mark);
    }

    void OnKey(object sender, KeyEventArgs e)
    {
        bool control = Keyboard.Modifiers.HasFlag(ModifierKeys.Control), shift = Keyboard.Modifiers.HasFlag(ModifierKeys.Shift);
        switch (e.Key)
        {
            case Key.Escape when text is not null: CommitText(keep: false); break;
            case Key.Escape when dragging: Abandon(); break;
            case Key.Escape when CropChosen: ResetCrop(); break;
            case Key.Escape: Cancel(); break;
            case Key.Add or Key.OemPlus when text is null: Magnified(new(Frame.ActualWidth / 2, Frame.ActualHeight / 2), 1.25); break;
            case Key.Subtract or Key.OemMinus when text is null: Magnified(new(Frame.ActualWidth / 2, Frame.ActualHeight / 2), 0.8); break;
            case Key.D0 or Key.NumPad0 when text is null: Magnified(new(), 0); break;
            case Key.C when control && text is null: Copy(); break;
            case Key.Enter when text is not null: CommitText(); break;
            case Key.Enter when tool == Tool.Crop: Settle(); break;
            case Key.S when control && editing: Finish(); break;
            // While typing, these belong to the text.
            case Key.Z when control && shift && text is null: Redo(); break;
            case Key.Z when control && text is null: Undo(); break;
            case Key.Y when control && text is null: Redo(); break;
            default: return;
        }
        e.Handled = true;
    }

    void Undo()
    {
        if (dragging) return;
        if (CropChosen) ResetCrop();
        else picture.Undo();
    }

    void Redo()
    {
        if (!dragging) picture.Redo();
    }

    void AskToDiscard(bool ask)
    {
        discard = ask;
        CancelButton.Content = ask ? "Discard edits" : editing ? "Cancel" : "Close";
        CancelButton.Style = (Style)FindResource(ask ? "Destructive" : "Plain");
        AutomationProperties.SetName(CancelButton, (string)CancelButton.Content);
    }

    /// <summary>With edits, it has to be asked for twice.</summary>
    void Cancel()
    {
        if (!discard && (picture.CanUndo || CropChosen || text is { Text: not "" })) AskToDiscard(true);
        else Leave();
    }

    internal void Finish()
    {
        if (leaving) return;
        if (dragging) End();
        Settle();
        try { Save?.Invoke(picture.Render()); }
        catch (Exception e)
        {
            Message.Foreground = (Brush)FindResource("Danger");
            Message.Text = $"Couldn't save: {e.Message}";
            return;
        }
        Leave(Finished);
    }

    async void Leave(Action? then = null)
    {
        if (leaving) return;
        leaving = true;
        IsHitTestVisible = false;
        await Motion.Fold(Bar, small);
        await Motion.Retract(Bar);
        Hide();
        then?.Invoke();
        Close();
    }

    void OnUndo(object sender, RoutedEventArgs e) => Undo();

    void OnRedo(object sender, RoutedEventArgs e) => Redo();

    void OnApply(object sender, RoutedEventArgs e) => Settle();

    void OnCancel(object sender, RoutedEventArgs e) => Cancel();

    void OnEdit(object sender, RoutedEventArgs e)
    {
        Show(edit: true);
        Motion.Pop(new[] { Tools, Colours, Sizes }.SelectMany(p => p.Children.OfType<FrameworkElement>()), fromCentre: true);
        Keyboard.Focus(this); // the clicked button is gone
    }

    void OnCopy(object sender, RoutedEventArgs e) => Copy();

    void Copy()
    {
        bool copied = App.Copy(picture.Render());
        Message.Foreground = (Brush)FindResource(copied ? "Text" : "Danger");
        Message.Text = copied ? "Copied" : "The clipboard is busy. Try again.";
    }

    void OnOpen(object sender, RoutedEventArgs e)
    {
        if (Start(new(path!) { UseShellExecute = true })) Leave();
    }

    void OnFolder(object sender, RoutedEventArgs e)
    {
        if (Start(new("explorer.exe", $"/select,\"{path}\""))) Leave();
    }

    bool Start(ProcessStartInfo what)
    {
        try
        {
            Process.Start(what);
            return true;
        }
        catch (System.ComponentModel.Win32Exception e) // the file was moved, or nothing opens it
        {
            Message.Foreground = (Brush)FindResource("Danger");
            Message.Text = e.Message;
            return false;
        }
    }

    void OnDone(object sender, RoutedEventArgs e) => Finish();

    [DllImport("user32")] static extern bool SetWindowDisplayAffinity(nint hwnd, uint affinity);
    [DllImport("user32")] static extern bool SetWindowPos(nint hwnd, nint after, int x, int y, int w, int h, uint flags);
}
