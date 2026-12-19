using System.Collections.Concurrent;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Threading.Channels;
using System.Windows.Media.Imaging;
using Vortice.Direct3D11;
using Vortice.DXGI;
using Windows.Graphics.DirectX.Direct3D11;
using Windows.Media.Core;
using Windows.Media.MediaProperties;
using Windows.Media.Transcoding;

namespace Snipper.Core;

/// <param name="Written">Frames in the file.</param>
/// <param name="Dropped">Frames skipped because the machine couldn't keep up.</param>
/// <param name="Captured">Distinct frames Windows delivered; low for a still picture.</param>
/// <param name="SoundProblem">Why sound was asked for but is missing.</param>
/// <param name="Last">The last picture, if it could be read.</param>
public sealed record RecordingResult(string Path, int Written, int Dropped, int Captured, string? SoundProblem, BitmapSource? Last);

public enum VideoCodec { H264, H265 }
public enum VideoQuality { Low, Medium, High }

public sealed record RecordingOptions(int Fps = 60, VideoCodec Codec = VideoCodec.H264, VideoQuality Quality = VideoQuality.High,
    bool Sound = false, bool Pointer = true);

public static class Recorder
{
    sealed record Buffer(ID3D11Texture2D Texture, IDirect3DSurface Surface);

    /// <summary>
    /// Records to an MP4 until <paramref name="duration"/> passes, <paramref name="stop"/> is cancelled,
    /// or the recorded window closes.
    /// </summary>
    public static async Task<RecordingResult> RecordAsync(CaptureTarget target, string path,
        TimeSpan? duration = null, RecordingOptions? options = null, CancellationToken stop = default, Action? started = null)
    {
        options ??= new();
        int fps = options.Fps;
        using var capture = new Capture(target, options.Pointer);
        await capture.WaitForFirstFrame();

        var (width, height) = capture.Size;
        // Hardware encoders stop at 4096 px (H.264) and refuse very small frames; DrawTo scales to fit.
        double shrink = Math.Min(1, 4096.0 / Math.Max(width, height));
        width = Math.Max(160, (int)(width * shrink)) & ~1;
        height = Math.Max(160, (int)(height * shrink)) & ~1;

        var source = new MediaStreamSource(new VideoStreamDescriptor(
            VideoEncodingProperties.CreateUncompressed(MediaEncodingSubtypes.Nv12, (uint)width, (uint)height)))
        { BufferTime = TimeSpan.Zero };

        SystemSound? sound = null;
        string? soundProblem = null;
        if (options.Sound)
        {
            // Losing the sound is better than losing the recording.
            try { sound = new SystemSound(); }
            catch (Exception e) { soundProblem = e.Message; }
        }
        using var soundLifetime = sound;
        if (sound is not null)
            source.AddStreamDescriptor(new AudioStreamDescriptor(AudioEncodingProperties.CreatePcm(SystemSound.Rate, 2, 16)));

        // A quarter second: the file writer holds video back while it waits for sound.
        var queue = Channel.CreateBounded<(Buffer Buffer, long Index)>(Math.Max(8, fps / 4));
        var free = new ConcurrentBag<Buffer>();
        var all = new List<Buffer>();
        long total = duration is { } d ? (long)Math.Round(d.TotalSeconds * fps) : long.MaxValue;
        int written = 0, dropped = 0;
        bool abort = false;
        Exception? failure = null;
        Stopwatch? clock = null;
        long videoEnd = -1; // in frames, once the last one is known

        // Frames are stamped on a steady clock, independent of when Windows delivers changes or the encoder asks.
        var pacer = new Thread(() =>
        {
            try
            {
                using var timer = new PreciseTimer();
                started?.Invoke();
                sound?.Start();
                Volatile.Write(ref clock, Stopwatch.StartNew());
                long n = 0;
                for (; n < total && !capture.Closed && !Volatile.Read(ref abort); n++)
                {
                    timer.Wait(TimeSpan.FromSeconds((double)n / fps) - clock.Elapsed);
                    long now = Math.Min(total - 1, (long)(clock.Elapsed.TotalSeconds * fps));
                    if (now > n) { dropped += (int)(now - n); n = now; }

                    if (!free.TryTake(out var buffer)) all.Add(buffer = NewBuffer());
                    capture.DrawTo(buffer.Texture);
                    if (!queue.Writer.TryWrite((buffer, n))) { free.Add(buffer); dropped++; }
                    // Checked last so that stopping at once still leaves a playable file.
                    if (stop.IsCancellationRequested) { n++; break; }
                }
                Interlocked.Exchange(ref videoEnd, n);
            }
            catch (Exception e) { failure = e; }
            finally
            {
                Interlocked.CompareExchange(ref videoEnd, 0, -1); // failed: end the sound too
                queue.Writer.TryComplete();
            }
        }) { IsBackground = true, Priority = ThreadPriority.AboveNormal, Name = "Recorder pacing" };

        Buffer NewBuffer()
        {
            var texture = capture.Device.CreateTexture2D(new Texture2DDescription
            {
                Width = (uint)width, Height = (uint)height, MipLevels = 1, ArraySize = 1,
                Format = Format.NV12, SampleDescription = new(1, 0),
                BindFlags = BindFlags.RenderTarget,
            });
            return new(texture, SharedDevice.ToSurface(texture));
        }

        var startGate = new object();
        void EnsureStarted()
        {
            lock (startGate)
                if (pacer.ThreadState.HasFlag(System.Threading.ThreadState.Unstarted)) pacer.Start();
        }

        // Sound arrives a little after it is heard, so each piece is read once it must have come in.
        const int Piece = SystemSound.Rate / 50;
        long soundAt = 0;
        async Task<MediaStreamSample?> NextSound()
        {
            int frames;
            while (true)
            {
                long end = Interlocked.Read(ref videoEnd);
                long left = end < 0 ? long.MaxValue : end * SystemSound.Rate / fps - soundAt;
                if (left <= 0) return null;
                frames = (int)Math.Min(Piece, left);
                var due = TimeSpan.FromSeconds((double)(soundAt + frames) / SystemSound.Rate + 0.15);
                if (Volatile.Read(ref clock) is { } c && c.Elapsed >= due) break;
                await Task.Delay(10);
            }
            var sample = MediaStreamSample.CreateFromBuffer(sound!.Read(frames).AsBuffer(), TimeSpan.FromSeconds((double)soundAt / SystemSound.Rate));
            sample.Duration = TimeSpan.FromSeconds((double)frames / SystemSound.Rate);
            soundAt += frames;
            return sample;
        }

        source.Starting += (_, e) => e.Request.SetActualStartPosition(TimeSpan.Zero);
        source.SampleRequested += async (_, e) =>
        {
            var deferral = e.Request.GetDeferral();
            try
            {
                EnsureStarted();
                if (e.Request.StreamDescriptor is AudioStreamDescriptor)
                {
                    e.Request.Sample = await NextSound();
                    return;
                }
                if (!await queue.Reader.WaitToReadAsync() || !queue.Reader.TryRead(out var item)) return; // no sample = end of video
                var sample = MediaStreamSample.CreateFromDirect3D11Surface(
                    item.Buffer.Surface, TimeSpan.FromSeconds((double)item.Index / fps));
                sample.Duration = TimeSpan.FromSeconds(1.0 / fps);
                // Reused only once the encoder has let go of it.
                sample.Processed += (_, _) => free.Add(item.Buffer);
                e.Request.Sample = sample;
                written++;
            }
            catch (Exception x) { failure ??= x; }
            finally { deferral.Complete(); }
        };

        var profile = Profile(width, height, fps, options, sound is null ? null : AudioEncodingProperties.CreateAac(SystemSound.Rate, 2, 192_000));

        try
        {
            // shortcut: plain MP4 is unreadable if the process is killed mid-recording, use fragmented MP4 if that matters.
            using (var file = File.Create(path))
            {
                var job = await new MediaTranscoder { HardwareAccelerationEnabled = true }
                    .PrepareMediaStreamSourceTranscodeAsync(source, file.AsRandomAccessStream(), profile);
                if (!job.CanTranscode) throw new InvalidOperationException(options.Codec == VideoCodec.H265 ? "This PC can't record this as H.265. Choose H.264 in settings." : $"Windows can't encode this video: {job.FailureReason}.");
                await job.TranscodeAsync();
            }
            if (failure is not null) throw new InvalidOperationException($"Recording stopped early: {failure.Message}", failure);
            BitmapSource? last = null;
            try { last = capture.ReadPixels(); }
            catch (Exception) { } // the recording is fine without it
            return new(path, written, dropped, capture.FramesArrived, soundProblem, last);
        }
        catch
        {
            // Keep whatever was recorded; only remove files that hold nothing.
            if (written == 0) File.Delete(path);
            throw;
        }
        finally
        {
            Volatile.Write(ref abort, true);
            if (!pacer.ThreadState.HasFlag(System.Threading.ThreadState.Unstarted)) pacer.Join();
            foreach (var b in all) { b.Surface.Dispose(); b.Texture.Dispose(); }
        }
    }

    internal static MediaEncodingProfile Profile(int width, int height, int fps, RecordingOptions options, AudioEncodingProperties? audio)
    {
        var profile = options.Codec == VideoCodec.H265
            ? MediaEncodingProfile.CreateHevc(VideoEncodingQuality.HD1080p)
            : MediaEncodingProfile.CreateMp4(VideoEncodingQuality.HD1080p);
        profile.Audio = audio;
        profile.Video.Width = (uint)width;
        profile.Video.Height = (uint)height;
        profile.Video.FrameRate.Numerator = (uint)fps;
        profile.Video.FrameRate.Denominator = 1;
        // Matches what Capture.DrawTo produces; untagged files make players guess.
        profile.Video.Properties[new("3e23d450-2c75-4d25-a00e-b91670d12327")] = 1u; // MF_MT_YUV_MATRIX = BT.709
        profile.Video.Properties[new("dbfbe4d7-0740-4ee0-8192-850ab0e21935")] = 2u; // MF_MT_VIDEO_PRIMARIES = BT.709
        profile.Video.Properties[new("5fb0fce9-be5c-4935-a811-ec838f8eed93")] = 5u; // MF_MT_TRANSFER_FUNCTION = BT.709
        profile.Video.Properties[new("c21b8ee5-b956-4071-8daf-325edf5cab11")] = 2u; // MF_MT_VIDEO_NOMINAL_RANGE = 16-235
        int divisor = options.Quality switch { VideoQuality.Low => 24, VideoQuality.Medium => 14, _ => 8 };
        long bitrate = Math.Max(32_000_000 / divisor, width * (long)height * fps / divisor);
        // H.265 needs about 60% of the bits for the same picture.
        profile.Video.Bitrate = (uint)(options.Codec == VideoCodec.H265 ? bitrate * 6 / 10 : bitrate);
        return profile;
    }

    /// <summary>Sub-millisecond waits; Thread.Sleep and Task.Delay round to ~15 ms, a whole 60 fps frame.</summary>
    sealed class PreciseTimer : IDisposable
    {
        readonly nint handle = CreateWaitableTimerExW(0, 0, 2 /* high resolution */, 0x1F0003);

        public void Wait(TimeSpan time)
        {
            if (time <= TimeSpan.Zero) return;
            long due = -time.Ticks;
            if (SetWaitableTimer(handle, ref due, 0, 0, 0, false)) WaitForSingleObject(handle, 1000);
            else Thread.Sleep(time);
        }

        public void Dispose() => CloseHandle(handle);

        [DllImport("kernel32")] static extern nint CreateWaitableTimerExW(nint attributes, nint name, uint flags, uint access);
        [DllImport("kernel32")] static extern bool SetWaitableTimer(nint timer, ref long due, int period, nint routine, nint arg, bool resume);
        [DllImport("kernel32")] static extern uint WaitForSingleObject(nint handle, uint ms);
        [DllImport("kernel32")] static extern bool CloseHandle(nint handle);
    }
}
