using System.Runtime.InteropServices;
using Vortice.Direct3D11;
using Vortice.DXGI;
using Windows.Graphics.DirectX.Direct3D11;
using Windows.Media.Core;
using Windows.Media.Playback;

namespace Snipper.Core;

/// <summary>Plays a video with its sound and hands over each picture, already scaled, as BGRA pixels.</summary>
public sealed class VideoPlayer : IDisposable
{
    readonly MediaPlayer player;
    readonly ID3D11Device device;
    readonly ID3D11Texture2D target, readable;
    readonly IDirect3DSurface surface;
    readonly object gate = new(), seeks = new();
    TimeSpan? going, wanted; // a jump under way, and the one to make after it
    bool disposed;
    volatile bool ended;

    public int Width { get; }
    public int Height { get; }
    public byte[] Pixels { get; }

    /// <summary>New <see cref="Pixels"/>, or the video couldn't be played. Both from another thread.</summary>
    public event Action? Drawn;
    public event Action<string>? Failed;

    public VideoPlayer(VideoFile file, int width, int height)
    {
        (Width, Height, Pixels) = (width, height, new byte[width * height * 4]);
        (device, _) = SharedDevice.Rent();
        var description = new Texture2DDescription
        {
            Width = (uint)width, Height = (uint)height, MipLevels = 1, ArraySize = 1,
            Format = Format.B8G8R8A8_UNorm, SampleDescription = new(1, 0), BindFlags = BindFlags.RenderTarget | BindFlags.ShaderResource,
        };
        target = device.CreateTexture2D(description);
        readable = device.CreateTexture2D(description with { BindFlags = BindFlags.None, Usage = ResourceUsage.Staging, CPUAccessFlags = CpuAccessFlags.Read });
        surface = SharedDevice.ToSurface(target);
        player = new MediaPlayer { IsVideoFrameServerEnabled = true, AutoPlay = false };
        player.CommandManager.IsEnabled = false; // not among Windows' media controls
        player.VideoFrameAvailable += (_, _) => Draw();
        player.MediaFailed += (_, e) => Failed?.Invoke(e.ErrorMessage is { Length: > 0 } m ? m : e.Error.ToString());
        player.MediaEnded += (_, _) => ended = true;
        player.PlaybackSession.SeekCompleted += (_, _) => Arrived();
        player.Source = MediaSource.CreateFromStorageFile(file.File);
    }

    unsafe void Draw()
    {
        lock (gate)
        {
            if (disposed) return;
            try
            {
                player.CopyFrameToVideoSurface(surface);
                var context = device.ImmediateContext;
                context.CopyResource(readable, target);
                var map = context.Map(readable, 0, MapMode.Read);
                try
                {
                    for (int y = 0; y < Height; y++)
                        Marshal.Copy(map.DataPointer + (nint)(y * map.RowPitch), Pixels, y * Width * 4, Width * 4);
                }
                finally { context.Unmap(readable, 0); }
            }
            catch (Exception e) { Failed?.Invoke(e.Message); return; }
        }
        Drawn?.Invoke();
    }

    /// <summary>Reads <see cref="Pixels"/> while no new picture can arrive.</summary>
    public void Use(Action<byte[]> read) { lock (gate) read(Pixels); }

    public double Position
    {
        get { lock (seeks) return (wanted ?? going ?? player.PlaybackSession.Position).TotalSeconds; }
    }

    /// <summary>One jump at a time, then straight to the latest one asked for.</summary>
    public void Seek(double seconds)
    {
        var to = TimeSpan.FromSeconds(seconds);
        lock (seeks)
        {
            if (going is not null) { wanted = to; return; }
            going = to;
        }
        player.PlaybackSession.Position = to;
    }

    void Arrived()
    {
        TimeSpan to;
        lock (seeks)
        {
            (going, wanted) = (wanted, null);
            if (going is not { } g) return;
            to = g;
        }
        lock (gate)
            if (!disposed) player.PlaybackSession.Position = to;
    }

    /// <summary>It ran to the end since the last <see cref="Play"/>.</summary>
    public bool Ended => ended;

    public void Play()
    {
        ended = false;
        player.Play();
    }

    public void Pause() => player.Pause();
    public double Speed { set => player.PlaybackSession.PlaybackRate = value; }
    public bool Muted { set => player.IsMuted = value; }

    public void Dispose()
    {
        lock (gate)
        {
            if (disposed) return;
            disposed = true;
        }
        // Outside the lock: it waits for a picture being handed over.
        player.Dispose();
        surface.Dispose();
        target.Dispose();
        readable.Dispose();
        SharedDevice.Return();
    }
}
