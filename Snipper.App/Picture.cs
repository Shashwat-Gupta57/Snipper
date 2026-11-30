using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Snipper.App;

/// <summary>A screenshot being edited: the original, what was drawn over it, and the part that is kept. All in its pixels.</summary>
sealed class Picture
{
    sealed record State(Drawing[] Marks, Int32Rect Crop);

    readonly BitmapSource image;
    readonly Stack<State> undo = [], redo = [];
    State now;

    public event Action? Changed;
    public Int32Rect Crop => now.Crop;
    public bool CanUndo => undo.Count > 0;
    public bool CanRedo => redo.Count > 0;

    public Picture(BitmapSource image)
    {
        // Its own copy, so that the picture of the whole screen can be let go.
        this.image = new CachedBitmap(image, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
        this.image.Freeze();
        now = new([], new(0, 0, image.PixelWidth, image.PixelHeight));
    }

    public void Add(Drawing mark)
    {
        mark.Freeze();
        Do(now with { Marks = [.. now.Marks, mark] });
    }

    public void CropTo(Int32Rect area) => Do(now with { Crop = area });

    /// <summary>Covers an area with a blurred copy, which is opaque wherever the picture is, so nothing shows through.</summary>
    public void Blur(Int32Rect area) => Add(new ImageDrawing(Smear(Render(area)), new(area.X, area.Y, area.Width, area.Height)));

    public void Undo() => Step(undo, redo);

    public void Redo() => Step(redo, undo);

    void Do(State next)
    {
        undo.Push(now);
        redo.Clear();
        now = next;
        Changed?.Invoke();
    }

    void Step(Stack<State> from, Stack<State> to)
    {
        if (!from.TryPop(out var state)) return;
        to.Push(now);
        now = state;
        Changed?.Invoke();
    }

    public BitmapSource Render() => Render(Crop);

    /// <summary>Smaller, for showing it. Drawing it smaller instead skips pixels.</summary>
    public BitmapSource Render(double scale) => Shrink(Render(), scale);

    public static BitmapSource Shrink(BitmapSource image, double scale)
    {
        if (scale >= 1) return image;
        var small = new CachedBitmap(new TransformedBitmap(image, new ScaleTransform(scale, scale)), BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
        small.Freeze();
        return small;
    }

    BitmapSource Render(Int32Rect area)
    {
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            dc.PushTransform(new TranslateTransform(-area.X, -area.Y));
            dc.DrawImage(image, new(0, 0, image.PixelWidth, image.PixelHeight));
            foreach (var mark in now.Marks) dc.DrawDrawing(mark);
        }
        var result = new RenderTargetBitmap(area.Width, area.Height, 96, 96, PixelFormats.Pbgra32);
        result.Render(visual);
        result.Freeze();
        return result;
    }

    /// <summary>Averages squares of at least 16 pixels and blends between the averages. The details are gone, not just spread.</summary>
    static BitmapSource Smear(BitmapSource source)
    {
        int w = source.PixelWidth, h = source.PixelHeight, stride = w * 4;
        int cell = Math.Max(16, Math.Min(w, h) / 12), columns = (w + cell - 1) / cell, rows = (h + cell - 1) / cell;
        var pixels = new byte[stride * h];
        source.CopyPixels(pixels, stride, 0);

        var average = new float[rows * columns * 4];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
                for (int c = 0; c < 4; c++)
                    average[(y / cell * columns + x / cell) * 4 + c] += pixels[y * stride + x * 4 + c];
        for (int i = 0; i < average.Length; i++)
        {
            int column = i / 4 % columns, row = i / 4 / columns;
            average[i] /= Math.Min(cell, w - column * cell) * Math.Min(cell, h - row * cell);
        }

        for (int y = 0; y < h; y++)
        {
            float fy = Math.Clamp((y + 0.5f) / cell - 0.5f, 0, rows - 1);
            int y0 = (int)fy, y1 = Math.Min(y0 + 1, rows - 1);
            for (int x = 0; x < w; x++)
            {
                float fx = Math.Clamp((x + 0.5f) / cell - 0.5f, 0, columns - 1);
                int x0 = (int)fx, x1 = Math.Min(x0 + 1, columns - 1);
                for (int c = 0; c < 4; c++)
                {
                    float top = float.Lerp(average[(y0 * columns + x0) * 4 + c], average[(y0 * columns + x1) * 4 + c], fx - x0);
                    float bottom = float.Lerp(average[(y1 * columns + x0) * 4 + c], average[(y1 * columns + x1) * 4 + c], fx - x0);
                    pixels[y * stride + x * 4 + c] = (byte)(float.Lerp(top, bottom, fy - y0) + 0.5f);
                }
            }
        }
        var result = BitmapSource.Create(w, h, 96, 96, PixelFormats.Pbgra32, null, pixels, stride);
        result.Freeze();
        return result;
    }
}
