using System.Windows.Media.Imaging;
using NAudio.Wave;
using Vortice.Direct3D11;
using Vortice.DXGI;
using Windows.Graphics.DirectX.Direct3D11;
using Windows.Media.Core;
using Windows.Media.Editing;
using Windows.Media.MediaProperties;
using Windows.Media.Transcoding;
using Windows.Storage;

namespace Snipper.Core;

/// <summary>A part of a video, in seconds.</summary>
public readonly record struct Part(double Start, double End)
{
    public double Length => End - Start;
}

/// <summary>A recording opened for editing. The file itself is never changed.</summary>
public sealed class VideoFile
{
    readonly MediaClip clip;
    public StorageFile File { get; }
    public double Length { get; }
    public int Width { get; }
    public int Height { get; }
    public double Fps { get; }
    public bool HasSound { get; }

    VideoFile(StorageFile file, MediaClip clip, Windows.Storage.FileProperties.VideoProperties properties)
    {
        (File, this.clip) = (file, clip);
        var v = clip.GetVideoEncodingProperties();
        // For H.265 the stream gives the size rounded up for the codec, with lines that are no picture.
        bool known = properties is { Width: > 0, Height: > 0 };
        (Width, Height) = known ? ((int)properties.Width, (int)properties.Height) : ((int)v.Width, (int)v.Height);
        Fps = v.FrameRate is { Numerator: > 0, Denominator: > 0 } r ? Math.Clamp((double)r.Numerator / r.Denominator, 1, 240) : 60;
        (Length, HasSound) = (clip.OriginalDuration.TotalSeconds, clip.EmbeddedAudioTracks.Count > 0);
    }

    public static async Task<VideoFile> OpenAsync(string path)
    {
        var file = await StorageFile.GetFileFromPathAsync(Path.GetFullPath(path));
        return new(file, await MediaClip.CreateFromFileAsync(file), await file.Properties.GetVideoPropertiesAsync());
    }

    /// <summary>Small pictures spread evenly over the video.</summary>
    public async Task<IReadOnlyList<BitmapSource>> Film(int count, int height)
    {
        var video = new MediaComposition { Clips = { clip.Clone() } };
        var times = Enumerable.Range(0, count).Select(i => TimeSpan.FromSeconds(Length * (i + 0.5) / count));
        var pictures = new List<BitmapSource>();
        foreach (var stream in await video.GetThumbnailsAsync(times, 0, height, VideoFramePrecision.NearestKeyFrame))
            using (stream)
            {
                var picture = BitmapFrame.Create(stream.AsStreamForRead(), BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
                picture.Freeze();
                pictures.Add(picture);
            }
        return pictures;
    }

    /// <summary>The loudest moment, 0 to 1, in each of <paramref name="count"/> equal stretches.</summary>
    public float[] Loudness(int count, CancellationToken stop)
    {
        var peaks = new float[count];
        using var reader = new MediaFoundationReader(File.Path);
        int channels = reader.WaveFormat.Channels;
        double total = Length * reader.WaveFormat.SampleRate * channels;
        var bytes = new byte[reader.WaveFormat.AverageBytesPerSecond / 4];
        long at = 0;
        for (int n; (n = reader.Read(bytes, 0, bytes.Length)) > 0 && !stop.IsCancellationRequested;)
            foreach (short s in System.Runtime.InteropServices.MemoryMarshal.Cast<byte, short>(bytes.AsSpan(0, n)))
            {
                int i = Math.Min(count - 1, (int)(at++ / total * count));
                peaks[i] = Math.Max(peaks[i], Math.Abs(s / 32768f));
            }
        return peaks;
    }

    /// <summary>Writes the kept parts, one after the other, as a new video.</summary>
    /// <param name="progress">0 to 1, from any thread.</param>
    public async Task ExportAsync(string path, IReadOnlyList<Part> parts, double speed, bool sound, RecordingOptions options,
        Action<double>? progress = null, CancellationToken stop = default)
    {
        sound &= HasSound;
        int width = Width & ~1, height = Height & ~1, fps = (int)Math.Round(Fps);
        long total = Math.Max(1, (long)Math.Round(parts.Sum(p => p.Length) / speed * fps));

        var (device, _) = SharedDevice.Rent();
        var all = new List<Frame>();
        var free = new Stack<Frame>();
        object pictures = new(), sounds = new(), bag = new();
        bool over = false;
        Exception? failure = null;
        VideoDecoder? decoder = null;
        CutSound? cut = null;
        VideoDecoder.Picture? now = null, next = null;
        try
        {
            decoder = new VideoDecoder(File.Path, device);
            if (sound) cut = new CutSound(File.Path, parts, speed);

            var source = new MediaStreamSource(new VideoStreamDescriptor(
                VideoEncodingProperties.CreateUncompressed(MediaEncodingSubtypes.Nv12, (uint)width, (uint)height)))
            { BufferTime = TimeSpan.Zero };
            if (cut is not null) source.AddStreamDescriptor(new AudioStreamDescriptor(AudioEncodingProperties.CreatePcm((uint)cut.Rate, (uint)cut.Channels, 16)));

            long n = 0, heard = 0;
            int part = 0;
            double before = 0; // length of the parts already done

            MediaStreamSample? NextPicture()
            {
                if (n >= total) return null;
                double t = n * speed / fps;
                while (part < parts.Count - 1 && t - before >= parts[part].Length - 1e-6)
                {
                    before += parts[part].Length;
                    part++;
                }
                // A little later, as the times of pictures are rounded.
                double wanted = parts[part].Start + t - before + 0.25 / fps;
                if (now is null || wanted - now.Time.TotalSeconds > 2 + speed / fps) // over a long gap, jumping is faster than reading on
                {
                    now?.Dispose();
                    next?.Dispose();
                    now = null;
                    if (wanted > 2) decoder.Seek(TimeSpan.FromSeconds(wanted));
                    next = decoder.Next();
                }
                while (next is not null && (now is null || next.Time.TotalSeconds <= wanted))
                {
                    now?.Dispose();
                    (now, next) = (next, null); // in case reading fails
                    next = decoder.Next();
                }
                if (now is null) throw new InvalidOperationException("The video has no pictures.");

                Frame? frame;
                lock (bag)
                    if (!free.TryPop(out frame)) all.Add(frame = NewFrame());
                now.CopyTo(device.ImmediateContext, frame.Texture);
                var sample = MediaStreamSample.CreateFromDirect3D11Surface(frame.Surface, TimeSpan.FromSeconds((double)n / fps));
                sample.Duration = TimeSpan.FromSeconds(1.0 / fps);
                sample.Processed += (_, _) => { lock (bag) free.Push(frame); }; // once the encoder has let go of it
                n++;
                progress?.Invoke((double)n / total);
                return sample;
            }

            MediaStreamSample? NextSound()
            {
                long left = total * cut!.Rate / fps - heard;
                if (left <= 0) return null;
                int frames = (int)Math.Min(left, cut.Hop);
                var sample = MediaStreamSample.CreateFromBuffer(
                    System.Runtime.InteropServices.WindowsRuntime.WindowsRuntimeBufferExtensions.AsBuffer(cut.Next(), 0, frames * cut.Channels * 2),
                    TimeSpan.FromSeconds((double)heard / cut.Rate));
                sample.Duration = TimeSpan.FromSeconds((double)frames / cut.Rate);
                heard += frames;
                return sample;
            }

            Frame NewFrame()
            {
                var texture = device.CreateTexture2D(new Texture2DDescription
                {
                    Width = (uint)width, Height = (uint)height, MipLevels = 1, ArraySize = 1,
                    Format = Format.NV12, SampleDescription = new(1, 0), BindFlags = BindFlags.RenderTarget,
                });
                return new(texture, SharedDevice.ToSurface(texture));
            }

            source.Starting += (_, e) => e.Request.SetActualStartPosition(TimeSpan.Zero);
            source.SampleRequested += (_, e) =>
            {
                bool isSound = e.Request.StreamDescriptor is AudioStreamDescriptor;
                lock (isSound ? sounds : pictures)
                {
                    if (Volatile.Read(ref over)) return; // no sample = the end
                    try { e.Request.Sample = isSound ? NextSound() : NextPicture(); }
                    catch (Exception x) { failure ??= x; }
                }
            };

            var audio = cut is null ? null : AudioEncodingProperties.CreateAac((uint)cut.Rate, (uint)cut.Channels, 192_000);
            using var file = System.IO.File.Create(path);
            var job = await new MediaTranscoder { HardwareAccelerationEnabled = true }
                .PrepareMediaStreamSourceTranscodeAsync(source, file.AsRandomAccessStream(), Recorder.Profile(width, height, fps, options, audio));
            if (!job.CanTranscode) throw new InvalidOperationException($"Windows can't encode this video: {job.FailureReason}.");
            await job.TranscodeAsync().AsTask(stop);
            if (failure is not null) throw new InvalidOperationException(failure.Message, failure);
        }
        catch
        {
            System.IO.File.Delete(path);
            throw;
        }
        finally
        {
            // A cancelled encoder may still be asking for a sample.
            lock (pictures)
                lock (sounds)
                {
                    Volatile.Write(ref over, true);
                    now?.Dispose();
                    next?.Dispose();
                    decoder?.Dispose();
                    cut?.Dispose();
                }
            foreach (var f in all) { f.Surface.Dispose(); f.Texture.Dispose(); }
            SharedDevice.Return();
        }
    }

    sealed record Frame(ID3D11Texture2D Texture, IDirect3DSurface Surface);
}
