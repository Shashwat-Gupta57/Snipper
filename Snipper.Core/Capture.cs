using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Vortice.Direct3D;
using Vortice.Direct3D11;
using Vortice.DXGI;
using Windows.Foundation.Metadata;
using Windows.Graphics.Capture;
using Windows.Graphics.DirectX;
using Windows.Graphics.DirectX.Direct3D11;
using WinRT;

namespace Snipper.Core;

/// <summary>What to capture. Crop is in physical pixels relative to the monitor's top-left corner.</summary>
public sealed record CaptureTarget(GraphicsCaptureItem Item, Int32Rect? Crop)
{
    public static CaptureTarget Screen(nint monitor) => Area(monitor, null);

    public static CaptureTarget Area(nint monitor, Int32Rect? area) =>
        new(GraphicsCaptureItem.TryCreateFromDisplayId(new((ulong)monitor))
            ?? throw new InvalidOperationException("This display can't be captured."), area);

    public static CaptureTarget Window(nint hwnd) =>
        new(GraphicsCaptureItem.TryCreateFromWindowId(new((ulong)hwnd))
            ?? throw new InvalidOperationException("This window can't be captured."), null);
}

public static class Screenshot
{
    public static async Task<BitmapSource> CaptureAsync(CaptureTarget target, bool pointer = false)
    {
        using var capture = new Capture(target, pointer);
        await capture.WaitForFirstFrame();
        return capture.ReadPixels();
    }

    public static void SavePng(BitmapSource image, string path)
    {
        var png = new PngBitmapEncoder { Frames = { BitmapFrame.Create(image) } };
        using var file = File.Create(path);
        png.Save(file);
    }
}

/// <summary>Runs Windows.Graphics.Capture and keeps the newest frame on the GPU.</summary>
sealed class Capture : IDisposable
{
    readonly ID3D11Device device;
    readonly IDirect3DDevice winrtDevice;
    readonly Direct3D11CaptureFramePool pool;
    readonly GraphicsCaptureSession session;
    readonly CaptureTarget target;
    readonly TaskCompletionSource firstFrame = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly object gate = new();
    Direct3D11CaptureFrame? latest;
    Windows.Graphics.SizeInt32 poolSize;
    bool disposed;

    public ID3D11Device Device => device;
    public async Task WaitForFirstFrame()
    {
        try { await firstFrame.Task.WaitAsync(TimeSpan.FromSeconds(3)); }
        catch (TimeoutException) { throw new TimeoutException("Windows sent no picture. The window may be minimized or closed."); }
    }

    public volatile bool Closed;
    /// <summary>Frames Windows delivered, i.e. how often the picture really changed.</summary>
    public int FramesArrived;

    public Capture(CaptureTarget target, bool cursor)
    {
        this.target = target;
        D3D11.D3D11CreateDevice(null, DriverType.Hardware,
            DeviceCreationFlags.BgraSupport | DeviceCreationFlags.VideoSupport, [], out var d).CheckError();
        device = d!;
        // The capture, pacing and encoder threads all share this device.
        using (var mt = device.QueryInterface<ID3D11Multithread>()) mt.SetMultithreadProtected(true);
        using (var dxgi = device.QueryInterface<IDXGIDevice>())
        {
            Marshal.ThrowExceptionForHR(CreateDirect3D11DeviceFromDXGIDevice(dxgi.NativePointer, out var abi));
            winrtDevice = MarshalInterface<IDirect3DDevice>.FromAbi(abi);
            Marshal.Release(abi);
        }

        poolSize = target.Item.Size;
        pool = Direct3D11CaptureFramePool.CreateFreeThreaded(
            winrtDevice, DirectXPixelFormat.B8G8R8A8UIntNormalized, 3, poolSize);
        session = pool.CreateCaptureSession(target.Item);
        session.IsCursorCaptureEnabled = cursor;
        session.IsBorderRequired = false;
        // Without this, newer Windows 11 builds throttle delivery to ~60 fps, which beats against our 60 fps clock.
        if (ApiInformation.IsPropertyPresent("Windows.Graphics.Capture.GraphicsCaptureSession", "MinUpdateInterval"))
            session.MinUpdateInterval = TimeSpan.FromMilliseconds(1);
        target.Item.Closed += OnClosed;
        pool.FrameArrived += OnFrame;
        session.StartCapture();
    }

    void OnClosed(GraphicsCaptureItem item, object args) => Closed = true;

    void OnFrame(Direct3D11CaptureFramePool sender, object args)
    {
        lock (gate)
        {
            if (disposed || sender.TryGetNextFrame() is not { } frame) return;
            latest?.Dispose();
            latest = frame;
            FramesArrived++;
            var size = frame.ContentSize;
            if (size != poolSize && size.Width > 0 && size.Height > 0)
                sender.Recreate(winrtDevice, DirectXPixelFormat.B8G8R8A8UIntNormalized, 3, poolSize = size);
        }
        firstFrame.TrySetResult();
    }

    /// <summary>Pixel size of the captured content right now.</summary>
    public (int Width, int Height) Size
    {
        get
        {
            lock (gate)
            {
                using var texture = GetTexture(latest!.Surface);
                var r = SourceRect(texture);
                return (r.Width, r.Height);
            }
        }
    }

    Int32Rect SourceRect(ID3D11Texture2D texture)
    {
        // After a resize the texture keeps the old size until the pool catches up.
        int w = Math.Min(latest!.ContentSize.Width, (int)texture.Description.Width);
        int h = Math.Min(latest.ContentSize.Height, (int)texture.Description.Height);
        if (target.Crop is not { } c) return new(0, 0, w, h);
        int x = Math.Clamp(c.X, 0, w - 1), y = Math.Clamp(c.Y, 0, h - 1);
        return new(x, y, Math.Clamp(c.Width, 1, w - x), Math.Clamp(c.Height, 1, h - y));
    }

    /// <summary>
    /// Draws the newest frame into an NV12 texture: crops, scales with black bars if the source was resized, and
    /// converts to BT.709. Left to Windows, the conversion matrix depends on frame size and colours shift.
    /// </summary>
    public void DrawTo(ID3D11Texture2D dst)
    {
        lock (gate)
        {
            using var src = GetTexture(latest!.Surface);
            var r = SourceRect(src);
            int w = (int)dst.Description.Width, h = (int)dst.Description.Height;
            int dx = 0, dy = 0, dw = w, dh = h;
            // NV12 needs even sizes, so a 1 px difference is cropped rather than blurred by scaling.
            if (r.Width - w is 0 or 1 && r.Height - h is 0 or 1)
                r = new(r.X, r.Y, w, h);
            else
            {
                double s = Math.Min((double)w / r.Width, (double)h / r.Height);
                // Even offsets and sizes, because NV12 colour covers 2x2 pixels.
                dw = Math.Max(2, (int)(r.Width * s) & ~1);
                dh = Math.Max(2, (int)(r.Height * s) & ~1);
                dx = (w - dw) / 2 & ~1;
                dy = (h - dh) / 2 & ~1;
            }

            PrepareProcessor(src.Description.Width, src.Description.Height, (uint)w, (uint)h);
            using var input = video!.CreateVideoProcessorInputView(src, modes!, new VideoProcessorInputViewDescription
            { ViewDimension = VideoProcessorInputViewDimension.Texture2D });
            using var output = video.CreateVideoProcessorOutputView(dst, modes!, new VideoProcessorOutputViewDescription
            { ViewDimension = VideoProcessorOutputViewDimension.Texture2D });
            videoContext!.VideoProcessorSetStreamSourceRect(processor!, 0, true, new Vortice.RawRect(r.X, r.Y, r.X + r.Width, r.Y + r.Height));
            videoContext.VideoProcessorSetStreamDestRect(processor!, 0, true, new Vortice.RawRect(dx, dy, dx + dw, dy + dh));
            videoContext.VideoProcessorBlt(processor!, output, 0, 1, [new VideoProcessorStream { Enable = true, InputSurface = input }]).CheckError();
            device.ImmediateContext.Flush();
        }
    }

    ID3D11VideoDevice? video;
    ID3D11VideoContext1? videoContext;
    ID3D11VideoProcessorEnumerator? modes;
    ID3D11VideoProcessor? processor;
    (uint, uint) processorInput;

    void PrepareProcessor(uint srcWidth, uint srcHeight, uint width, uint height)
    {
        if (processorInput == (srcWidth, srcHeight)) return;
        DisposeProcessor();
        video ??= device.QueryInterface<ID3D11VideoDevice>();
        videoContext ??= device.ImmediateContext.QueryInterface<ID3D11VideoContext1>();
        modes = video.CreateVideoProcessorEnumerator(new VideoProcessorContentDescription
        {
            InputFrameFormat = VideoFrameFormat.Progressive,
            InputWidth = srcWidth, InputHeight = srcHeight, OutputWidth = width, OutputHeight = height,
            Usage = VideoUsage.PlaybackNormal,
        });
        processor = video.CreateVideoProcessor(modes, 0);
        videoContext.VideoProcessorSetStreamAutoProcessingMode(processor, 0, false);
        videoContext.VideoProcessorSetStreamColorSpace1(processor, 0, ColorSpaceType.RgbFullG22NoneP709);
        videoContext.VideoProcessorSetOutputColorSpace1(processor, ColorSpaceType.YcbcrStudioG22LeftP709);
        processorInput = (srcWidth, srcHeight);
    }

    void DisposeProcessor()
    {
        processor?.Dispose();
        modes?.Dispose();
    }
    public BitmapSource ReadPixels()
    {
        lock (gate)
        {
            var ctx = device.ImmediateContext;
            using var src = GetTexture(latest!.Surface);
            var r = SourceRect(src);
            using var staging = device.CreateTexture2D(new Texture2DDescription
            {
                Width = (uint)r.Width, Height = (uint)r.Height, MipLevels = 1, ArraySize = 1,
                Format = Format.B8G8R8A8_UNorm, SampleDescription = new(1, 0),
                Usage = ResourceUsage.Staging, CPUAccessFlags = CpuAccessFlags.Read,
            });
            ctx.CopySubresourceRegion(staging, 0, 0, 0, 0, src, 0,
                new Vortice.Mathematics.Box(r.X, r.Y, 0, r.X + r.Width, r.Y + r.Height, 1));
            var map = ctx.Map(staging, 0, MapMode.Read);
            try
            {
                var image = BitmapSource.Create(r.Width, r.Height, 96, 96, PixelFormats.Pbgra32, null,
                    map.DataPointer, (int)map.RowPitch * r.Height, (int)map.RowPitch);
                image.Freeze();
                return image;
            }
            finally { ctx.Unmap(staging, 0); }
        }
    }

    public IDirect3DSurface ToSurface(ID3D11Texture2D texture)
    {
        using var dxgi = texture.QueryInterface<IDXGISurface>();
        Marshal.ThrowExceptionForHR(CreateDirect3D11SurfaceFromDXGISurface(dxgi.NativePointer, out var abi));
        try { return MarshalInterface<IDirect3DSurface>.FromAbi(abi); }
        finally { Marshal.Release(abi); }
    }

    static ID3D11Texture2D GetTexture(IDirect3DSurface surface)
    {
        var id = typeof(ID3D11Texture2D).GUID;
        return new(surface.As<IDirect3DDxgiInterfaceAccess>().GetInterface(ref id));
    }

    public void Dispose()
    {
        lock (gate)
        {
            if (disposed) return;
            disposed = true;
        }
        target.Item.Closed -= OnClosed;
        pool.FrameArrived -= OnFrame;
        session.Dispose();
        pool.Dispose();
        lock (gate) latest?.Dispose();
        DisposeProcessor();
        videoContext?.Dispose();
        video?.Dispose();
        winrtDevice.Dispose();
        device.Dispose();
    }

    [ComImport, System.Runtime.InteropServices.Guid("A9B3D012-3DF2-4EE3-B8D1-8695F457D3C1"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IDirect3DDxgiInterfaceAccess
    {
        nint GetInterface(ref Guid iid);
    }

    [DllImport("d3d11")] static extern int CreateDirect3D11DeviceFromDXGIDevice(nint dxgiDevice, out nint device);
    [DllImport("d3d11")] static extern int CreateDirect3D11SurfaceFromDXGISurface(nint dxgiSurface, out nint surface);
}
