using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace Snipper.App;

/// <summary>
/// A damped spring described the way Apple does: how long it seems to take, and how much it bounces.
/// 0 is smooth, 0.3 clearly bouncy; more feels exaggerated in an interface.
/// </summary>
sealed class SpringEase : EasingFunctionBase
{
    readonly double seconds, bounce;

    public SpringEase(double seconds, double bounce)
    {
        (this.seconds, this.bounce) = (seconds, bounce);
        EasingMode = EasingMode.EaseIn; // the curve as it is, not mirrored
        Freeze();
    }

    /// <summary>The tail is longer than the time it seems to take.</summary>
    public TimeSpan Length => TimeSpan.FromSeconds(seconds * 1.6);

    protected override double EaseInCore(double progress)
    {
        double t = progress * Length.TotalSeconds, omega = 2 * Math.PI / seconds, zeta = 1 - bounce;
        if (zeta >= 1) return 1 - Math.Exp(-omega * t) * (1 + omega * t);
        double damped = omega * Math.Sqrt(1 - zeta * zeta);
        return 1 - Math.Exp(-zeta * omega * t) * (Math.Cos(damped * t) + zeta * omega / damped * Math.Sin(damped * t));
    }

    protected override Freezable CreateInstanceCore() => new SpringEase(seconds, bounce);
}

/// <summary>
/// The movement of the island at the edge of the screen. Nothing waits for it: controls work from the first frame.
/// With Windows' animation effects turned off, everything is simply there.
/// </summary>
static class Motion
{
    const double CapsuleLength = 110, SmallScale = 0.6;
    static readonly SpringEase Open = new(0.42, 0.28), Glide = new(0.36, 0.14), Shut = new(0.26, 0), Bounce = new(0.32, 0.34);
    // For results, which nobody is waiting to click.
    static readonly SpringEase CalmOpen = new(0.72, 0.2), CalmGlide = new(0.6, 0.12), CalmBounce = new(0.55, 0.24);
    static readonly IEasingFunction Smooth = Frozen(new QuinticEase { EasingMode = EasingMode.EaseOut });
    static readonly IEasingFunction Leave = Frozen(new CubicEase { EasingMode = EasingMode.EaseIn });

    static bool Off => !SystemParameters.ClientAreaAnimation;

    static IEasingFunction Frozen(EasingFunctionBase ease) { ease.Freeze(); return ease; }

    static DoubleAnimation To(double? from, double to, int ms, IEasingFunction ease, int delay = 0) =>
        new() { From = from, To = to, Duration = TimeSpan.FromMilliseconds(ms), EasingFunction = ease, BeginTime = TimeSpan.FromMilliseconds(delay) };

    static DoubleAnimation To(double? from, double to, SpringEase spring, int delay = 0) =>
        To(from, to, (int)spring.Length.TotalMilliseconds, spring, delay);

    /// <summary>Puts the island out of sight beyond its edge, until <see cref="Drop"/>.</summary>
    public static void BeforeDrop(Island island, params UIElement[] faded)
    {
        if (Off) return;
        foreach (var e in faded) e.Opacity = 0;
        Place(island);
        island.Opacity = 0;
        island.Child.Opacity = 0;
    }

    /// <summary>Comes in over its edge as a small capsule, opens to its full length, and its items pop in.</summary>
    public static void Drop(Island island, IEnumerable<FrameworkElement> items, bool calm = false)
    {
        if (Off) return;
        var (scale, move) = Place(island);
        island.Opacity = 1;
        var spring = calm ? CalmOpen : Open;
        move.BeginAnimation(MoveProperty(island), To(Outside(island), 0, spring));
        Scale(scale, SmallScale, 1, spring);
        Resize(island, island.LengthProperty, CapsuleLength, island.ActualLength, spring, delay: calm ? 180 : 60);
        island.Child.Opacity = 1;
        Pop(items, delay: calm ? 300 : 100, fromCentre: true, calm);
    }

    /// <summary>
    /// The way it came: the items shrink away, the island closes to a capsule and slips over its edge.
    /// Takes a fixed time, so a window closing meanwhile can't leave the caller waiting.
    /// </summary>
    public static async Task Retract(Island island)
    {
        if (Off) return;
        var (scale, move) = Place(island);
        if (island.Child is FrameworkElement content)
        {
            content.BeginAnimation(UIElement.OpacityProperty, To(null, 0, 110, Smooth));
            Scale(ScaleOf(content), null, 0.85, 140, Smooth);
        }
        island.BeginAnimation(island.LengthProperty, To(island.ActualLength, Math.Min(CapsuleLength, island.ActualLength), Shut));
        Scale(scale, null, SmallScale, 230, Leave, 90);
        move.BeginAnimation(MoveProperty(island), To(null, Outside(island), 230, Leave, 90));
        await Task.Delay(330);
    }

    static DependencyProperty MoveProperty(Island island) => island.Vertical ? TranslateTransform.XProperty : TranslateTransform.YProperty;

    /// <summary>Just out of sight at its small size, so that it comes into view at once.</summary>
    static double Outside(Island island) => (island.Far ? 1 : -1) * (island.ActualThickness * SmallScale + Island.Gap + 2);

    static (ScaleTransform Scale, TranslateTransform Move) Place(Island island)
    {
        if (island.RenderTransform is TransformGroup { IsFrozen: false } g) return ((ScaleTransform)g.Children[0], (TranslateTransform)g.Children[1]);
        var (scale, move) = (new ScaleTransform(), new TranslateTransform());
        // It shrinks towards its edge.
        double edge = island.Far ? 1 : 0;
        island.RenderTransformOrigin = island.Vertical ? new(edge, 0.5) : new(0.5, edge);
        island.RenderTransform = new TransformGroup { Children = { scale, move } };
        return (scale, move);
    }
    static ScaleTransform ScaleOf(FrameworkElement element)
    {
        if (element.RenderTransform is ScaleTransform { IsFrozen: false } existing) return existing;
        var scale = new ScaleTransform();
        element.RenderTransformOrigin = new(0.5, 0.5);
        element.RenderTransform = scale;
        return scale;
    }

    static void Scale(ScaleTransform scale, double? from, double to, SpringEase spring, int delay = 0) =>
        Scale(scale, from, to, (int)spring.Length.TotalMilliseconds, spring, delay);

    static void Scale(ScaleTransform scale, double? from, double to, int ms, IEasingFunction ease, int delay = 0)
    {
        var animation = To(from, to, ms, ease, delay);
        scale.BeginAnimation(ScaleTransform.ScaleXProperty, animation);
        scale.BeginAnimation(ScaleTransform.ScaleYProperty, animation);
    }

    /// <summary>Items spring up one shortly after the other, in the direction the space for them opens.</summary>
    public static void Pop(IEnumerable<FrameworkElement> items, int delay = 0, bool fromCentre = false, bool calm = false)
    {
        if (Off) return;
        var visible = items.Where(i => i.Visibility == Visibility.Visible).ToList();
        for (int i = 0; i < visible.Count; i++)
        {
            var item = visible[i];
            int wait = delay + (int)((calm ? 40 : 18) * (fromCentre ? 1.4 * Math.Abs(i - (visible.Count - 1) / 2.0) : i));
            var scale = ScaleOf(item);
            scale.BeginAnimation(ScaleTransform.ScaleXProperty, null);
            scale.BeginAnimation(ScaleTransform.ScaleYProperty, null);
            scale.ScaleX = scale.ScaleY = 1;
            Scale(scale, 0.3, 1, calm ? CalmBounce : Bounce, wait);
            item.Opacity = 0; // until its turn
            var appear = To(0, 1, calm ? 240 : 110, Smooth, wait);
            appear.Completed += (_, _) =>
            {
                // Back to normal, or a disabled button could not look disabled.
                item.BeginAnimation(UIElement.OpacityProperty, null);
                item.ClearValue(UIElement.OpacityProperty);
            };
            item.BeginAnimation(UIElement.OpacityProperty, appear);
        }
    }

    /// <summary>Buttons give way when pressed, and a newly chosen one pops.</summary>
    public static void AnimateButtons()
    {
        static void Button(object sender, double? from, double to)
        {
            // Check boxes, switches and segmented choices have their own animations.
            if (!Off && sender is ButtonBase { IsLoaded: true } b and not CheckBox && (b.Parent as FrameworkElement)?.Parent is not Segmented) Scale(ScaleOf(b), from, to, Bounce);
        }
        EventManager.RegisterClassHandler(typeof(ButtonBase), UIElement.PreviewMouseLeftButtonDownEvent, new MouseButtonEventHandler((s, _) => Button(s, null, 0.92)));
        EventManager.RegisterClassHandler(typeof(ButtonBase), UIElement.PreviewMouseLeftButtonUpEvent, new MouseButtonEventHandler((s, _) => Button(s, null, 1)));
        EventManager.RegisterClassHandler(typeof(ButtonBase), UIElement.MouseLeaveEvent, new MouseEventHandler((s, _) => Button(s, null, 1)));
        EventManager.RegisterClassHandler(typeof(ToggleButton), ToggleButton.CheckedEvent, new RoutedEventHandler((s, _) => Button(s, 0.86, 1)));
    }

    /// <summary>Lets the island take the size of its content, from whatever it was doing.</summary>
    public static void Follow(Island island)
    {
        foreach (var size in new[] { FrameworkElement.WidthProperty, FrameworkElement.HeightProperty })
        {
            island.BeginAnimation(size, null);
            island.ClearValue(size);
        }
    }

    /// <summary>Glides from an earlier size to that of its content.</summary>
    public static void Morph(Island island, Size from, bool calm = false)
    {
        Follow(island);
        island.UpdateLayout();
        var to = new Size(island.ActualWidth, island.ActualHeight);
        if (Math.Abs(to.Width - from.Width) > 1) Resize(island, FrameworkElement.WidthProperty, from.Width, to.Width, calm ? CalmGlide : Glide, 0);
        if (Math.Abs(to.Height - from.Height) > 1) Resize(island, FrameworkElement.HeightProperty, from.Height, to.Height, calm ? CalmGlide : Glide, 0);
    }

    /// <summary>The island grows from an earlier size; then the picture in it opens and its tools pop in.</summary>
    public static void Unfold(Island island, Size from, FrameworkElement picture, IEnumerable<FrameworkElement> tools, FrameworkElement bar)
    {
        Morph(island, from);
        island.Child.Opacity = 1;
        if (Off) return;
        Pop(tools, delay: 140, fromCentre: true);
        bar.Opacity = 0; // until its turn
        bar.BeginAnimation(UIElement.OpacityProperty, To(0, 1, 180, Smooth, 120));
        OpenPicture(picture, 170);
    }

    public static void OpenPicture(FrameworkElement picture, int delay)
    {
        if (Off) return;
        picture.BeginAnimation(UIElement.OpacityProperty, null);
        picture.Opacity = 0; // until its turn
        picture.BeginAnimation(UIElement.OpacityProperty, To(0, 1, 180, Smooth, delay));
        var scale = ScaleOf(picture);
        scale.ScaleX = scale.ScaleY = 0.86;
        Scale(scale, 0.86, 1, Glide, delay);
    }

    /// <summary>From wherever it is.</summary>
    public static void Follow(Animatable target, DependencyProperty property, double to)
    {
        if (!Off) target.BeginAnimation(property, To(null, to, 180, Smooth));
        else target.SetValue(property, to);
    }

    /// <summary>Back to a smaller size, with nothing in it.</summary>
    public static async Task Fold(Island island, Size to)
    {
        if (Off) return;
        island.Child.BeginAnimation(UIElement.OpacityProperty, To(null, 0, 90, Smooth));
        await Task.Delay(90);
        island.Child.Visibility = Visibility.Hidden;
        island.BeginAnimation(FrameworkElement.WidthProperty, To(island.ActualWidth, to.Width, Shut));
        island.BeginAnimation(FrameworkElement.HeightProperty, To(island.ActualHeight, to.Height, Shut));
        await Task.Delay(220);
    }

    static void Resize(FrameworkElement element, DependencyProperty size, double from, double to, SpringEase spring, int delay)
    {
        if (Off) return;
        element.SetValue(size, from); // holds through the delay
        var animation = To(from, to, spring, delay);
        animation.FillBehavior = FillBehavior.Stop;
        animation.Completed += (_, _) => element.ClearValue(size);
        element.BeginAnimation(size, animation);
    }

    /// <summary>Opens or closes a part of the island, from wherever it is now.</summary>
    public static void Reveal(Island island, FrameworkElement clip, Panel content, bool show, Func<bool> stillWanted)
    {
        double from = island.Vertical ? clip.ActualHeight : clip.ActualWidth;
        if (show) content.Visibility = Visibility.Visible;
        content.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        double to = !show ? 0 : island.Vertical ? content.DesiredSize.Height : content.DesiredSize.Width;
        clip.SetValue(island.LengthProperty, to);
        if (Off)
        {
            content.Opacity = 1;
            if (!show) content.Visibility = Visibility.Collapsed;
            return;
        }
        // No bounce when closing: it would pass through a negative size.
        var length = To(from, to, show ? Glide : Shut);
        length.Completed += (_, _) => { if (!show && !stillWanted()) content.Visibility = Visibility.Collapsed; };
        clip.BeginAnimation(island.LengthProperty, length);
        content.BeginAnimation(UIElement.OpacityProperty, To(null, show ? 1 : 0, show ? 60 : 120, Smooth));
        if (show) Pop(content.Children.OfType<FrameworkElement>(), delay: 40);
    }
    /// <summary>Moves a highlight from one window to the next.</summary>
    public static void MoveTo(RectangleGeometry highlight, Rect to)
    {
        if (Off || highlight.Rect.IsEmpty || to.IsEmpty)
        {
            highlight.BeginAnimation(RectangleGeometry.RectProperty, null);
            highlight.Rect = to;
            return;
        }
        if ((Rect)highlight.GetAnimationBaseValue(RectangleGeometry.RectProperty) == to) return; // already on its way
        var from = highlight.Rect;
        highlight.Rect = to;
        highlight.BeginAnimation(RectangleGeometry.RectProperty, new RectAnimation(from, to, TimeSpan.FromMilliseconds(170)) { EasingFunction = Smooth });
    }

    public static void Slide(UIElement element, DependencyProperty property, double to, bool animate)
    {
        element.BeginAnimation(property, animate && !Off ? To((double)element.GetValue(property), to, Glide) : null);
        element.SetValue(property, to);
    }

    public static void Fade(UIElement element, double from, double to, int ms = 180)
    {
        if (Off) element.Opacity = to;
        else element.BeginAnimation(UIElement.OpacityProperty, To(from, to, ms, Smooth));
    }

    public static void Show(UIElement element, DependencyProperty level)
    {
        element.SetValue(level, 1.0);
        if (!Off) element.BeginAnimation(level, To(0, 1, 160, Smooth));
    }

    /// <summary>Late, so that the island is seen leaving.</summary>
    public static void Vanish(UIElement element, DependencyProperty level)
    {
        if (!Off) element.BeginAnimation(level, To(1, 0, 320, Leave));
    }

    public static void Spin(RotateTransform wheel, bool on)
    {
        if (!on) wheel.BeginAnimation(RotateTransform.AngleProperty, null);
        else if (!Off && !wheel.HasAnimatedProperties)
            wheel.BeginAnimation(RotateTransform.AngleProperty, new DoubleAnimation(0, 360, TimeSpan.FromMilliseconds(800)) { RepeatBehavior = RepeatBehavior.Forever });
    }

    /// <summary>A window's content rises gently into place.</summary>
    public static void Appear(Window window)
    {
        if (Off || window.Content is not UIElement content) return;
        var move = new TranslateTransform(0, 10);
        content.RenderTransform = move;
        content.Opacity = 0;
        window.ContentRendered += (_, _) =>
        {
            Fade(content, 0, 1, 200);
            move.BeginAnimation(TranslateTransform.YProperty, To(10, 0, 260, Smooth));
        };
    }
}
