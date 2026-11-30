using System.Diagnostics;
using NAudio.CoreAudioApi;
using NAudio.Wave;

namespace Snipper.Core;

/// <summary>What the PC is playing, as 48 kHz 16-bit stereo placed on the recording's own clock.</summary>
sealed class SystemSound : IDisposable
{
    public const int Rate = 48000, FrameBytes = 4;
    const int Capacity = Rate * 10;

    readonly WasapiRecorder recorder;
    readonly byte[] ring = new byte[Capacity * FrameBytes];
    readonly object gate = new();
    long origin = -1; // 100 ns, on the same counter WASAPI stamps its buffers with
    long next, read;  // frames since origin

    public SystemSound()
    {
        recorder = new WasapiRecorderBuilder().WithLoopbackCapture().WithSharedMode()
            .WithFormat(new WaveFormat(Rate, 16, 2)).WithBufferLength(100).Build();
        recorder.DataAvailable += OnData;
        recorder.StartRecording();
    }

    /// <summary>Makes this moment frame 0. Sound heard earlier is discarded.</summary>
    public void Start()
    {
        lock (gate) origin = (long)(Stopwatch.GetTimestamp() * (1e7 / Stopwatch.Frequency));
    }

    void OnData(ReadOnlySpan<byte> data, AudioClientBufferFlags flags, long devicePosition, long qpcPosition)
    {
        lock (gate)
        {
            // Every other packet is empty with timestamp 0; placing by it would restart the position each time.
            if (origin < 0 || data.IsEmpty) return;
            long at = (long)((qpcPosition - (double)origin) * Rate / 1e7);
            // Timestamps jitter by a few samples, so pieces are joined end to end. Only a real jump moves the position:
            // Windows sends nothing while nothing plays, and sound cards slowly drift from the system clock.
            if (Math.Abs(at - next) > Rate / 20) next = at;
            int frames = data.Length / FrameBytes;
            if (flags.HasFlag(AudioClientBufferFlags.Silent)) { next += frames; return; } // unwritten places are silence
            for (int done = 0; done < frames;)
            {
                long frame = next + done;
                int slot = (int)(Math.Max(frame, 0) % Capacity);
                int run = Math.Min(frames - done, Capacity - slot);
                if (frame < read) run = (int)Math.Min(frames - done, read - frame); // too late, or before the start
                else if (frame + run > read + Capacity) break; // the encoder is far behind
                else data.Slice(done * FrameBytes, run * FrameBytes).CopyTo(ring.AsSpan(slot * FrameBytes));
                done += run;
            }
            next += frames;
        }
    }

    /// <summary>The next frames in order; silence where nothing played.</summary>
    public byte[] Read(int frames)
    {
        var result = new byte[frames * FrameBytes];
        lock (gate)
        {
            for (int done = 0; done < frames;)
            {
                int slot = (int)((read + done) % Capacity);
                int run = Math.Min(frames - done, Capacity - slot);
                var part = ring.AsSpan(slot * FrameBytes, run * FrameBytes);
                part.CopyTo(result.AsSpan(done * FrameBytes));
                part.Clear();
                done += run;
            }
            read += frames;
        }
        return result;
    }

    public void Dispose() => recorder.Dispose();
}
