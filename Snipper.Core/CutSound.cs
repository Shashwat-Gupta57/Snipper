using NAudio.Wave;

namespace Snipper.Core;

/// <summary>
/// The sound of the kept parts of a video, one after the other, faster or slower with voices at their own pitch.
/// For that, short pieces are laid over each other where their waves fit best (WSOLA).
/// </summary>
sealed class CutSound : IDisposable
{
    readonly MediaFoundationReader reader;
    readonly IReadOnlyList<Part> parts;
    readonly double speed;
    readonly int channels, reach, fade;
    byte[] bytes = [];
    int part;
    long at; // frames read from the file

    float[] input = []; // a stretch of the cut sound
    long start;         // where in the cut sound that begins
    int count;          // frames in it
    long step, natural; // where the last piece would simply go on

    public int Rate { get; }
    public int Channels => channels;
    /// <summary>Frames in each piece.</summary>
    public int Hop { get; }

    public CutSound(string path, IReadOnlyList<Part> parts, double speed)
    {
        reader = new MediaFoundationReader(path);
        if (reader.WaveFormat.BitsPerSample != 16) { reader.Dispose(); throw new InvalidOperationException("The video's sound has an unknown format."); }
        (this.parts, this.speed, Rate, channels) = (parts, speed, reader.WaveFormat.SampleRate, reader.WaveFormat.Channels);
        (Hop, reach, fade) = (Rate / 50, Rate / 100, Rate / 200);
    }

    /// <summary>The next 20 ms. Silence after the end.</summary>
    public byte[] Next()
    {
        long best = step == 0 ? 0 : (long)(step * Hop * speed);
        if (speed != 1 && step > 0)
        {
            Fill(Math.Min(natural, Math.Max(0, best - reach)), Math.Max(natural, best + reach) + Hop);
            best = Closest(best);
        }
        else Fill(best, best + Hop);
        step++;

        var result = new byte[Hop * channels * 2];
        var samples = System.Runtime.InteropServices.MemoryMarshal.Cast<byte, short>(result.AsSpan());
        for (int f = 0; f < Hop; f++)
        {
            float w = 0.5f - 0.5f * MathF.Cos(MathF.PI * f / Hop);
            for (int c = 0; c < channels; c++)
            {
                float v = input[(best - start + f) * channels + c];
                if (speed != 1 && step > 1) v = v * w + input[(natural - start + f) * channels + c] * (1 - w);
                samples[f * channels + c] = (short)Math.Clamp(v, short.MinValue, short.MaxValue);
            }
        }
        natural = best + Hop;
        return result;
    }

    /// <summary>Near <paramref name="target"/>, where the sound is most like the natural continuation.</summary>
    long Closest(long target)
    {
        long best = target;
        double most = double.MinValue;
        int n = (int)(natural - start) * channels;
        for (long p = Math.Max(0, target - reach); p <= target + reach; p++)
        {
            int o = (int)(p - start) * channels;
            float alike = 0, power = 1;
            for (int i = 0; i < Hop * channels; i += 4 * channels)
            {
                alike += input[o + i] * input[n + i];
                power += input[o + i] * input[o + i];
            }
            double score = alike / Math.Sqrt(power);
            if (score > most) (most, best) = (score, p);
        }
        return best;
    }

    /// <summary>Makes the input hold this stretch, and forgets what came before it.</summary>
    void Fill(long from, long to)
    {
        int gone = (int)Math.Min(from - start, count);
        if (gone > 0)
        {
            Array.Copy(input, gone * channels, input, 0, (count - gone) * channels);
            (start, count) = (start + gone, count - gone);
        }
        int wanted = (int)(to - start);
        if (wanted <= count) return;
        if (input.Length < wanted * channels) Array.Resize(ref input, wanted * channels);
        Read(input.AsSpan(count * channels, (wanted - count) * channels));
        count = wanted;
    }

    void Read(Span<float> to)
    {
        while (to.Length > 0 && part < parts.Count)
        {
            long first = (long)(parts[part].Start * Rate), end = (long)(parts[part].End * Rate);
            // Read up to the part instead of jumping there: jumps in compressed sound are not exact.
            bool skip = at < first;
            int frames = (int)Math.Min((skip ? first : end) - at, skip ? Rate : to.Length / channels);
            if (frames <= 0) { part++; continue; }
            int size = frames * channels * 2;
            if (bytes.Length < size) bytes = new byte[size];
            int got = 0;
            for (int n; got < size && (n = reader.Read(bytes, got, size - got)) > 0;) got += n;
            bytes.AsSpan(got, size - got).Clear(); // the sound may end a little before the picture
            if (!skip)
            {
                var samples = System.Runtime.InteropServices.MemoryMarshal.Cast<byte, short>(bytes.AsSpan(0, size));
                for (int i = 0; i < samples.Length; i++)
                {
                    long f = at + i / channels;
                    // 5 ms in and out, or a cut clicks.
                    to[i] = samples[i] * Math.Min(1, Math.Min(f - first, end - 1 - f) / (float)fade);
                }
                to = to[samples.Length..];
            }
            at += frames;
        }
        to.Clear();
    }

    public void Dispose() => reader.Dispose();
}
