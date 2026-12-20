// Records and screenshots real windows on this desktop, then checks the files with ffmpeg/ffprobe (must be on PATH).
// Usage: Snipper.Tests [output folder] [name filter]
using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Snipper.Core;

static class Program
{
    static readonly Color Solid = Color.FromRgb(200, 60, 40);
    static string outDir = Path.Combine(Path.GetTempPath(), "snipper-tests");
    static int failures;

    [STAThread]
    static int Main(string[] args)
    {
        SetProcessDpiAwarenessContext(-4); // per-monitor v2
        if (args.Length > 0) outDir = args[0];
        Directory.CreateDirectory(outDir);
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        app.Startup += async (_, _) =>
        {
            foreach (var (name, test) in Tests())
            {
                if (args.Length > 1 && !name.Contains(args[1])) continue;
                Console.WriteLine($"\n{name}");
                try { await test(); }
                catch (Exception e) { Check(false, e.ToString()); }
            }
            Console.WriteLine(failures == 0 ? "\nALL PASSED" : $"\n{failures} CHECK(S) FAILED");
            app.Shutdown(failures == 0 ? 0 : 1);
        };
        return app.Run();
    }

    static IEnumerable<(string, Func<Task>)> Tests()
    {
        var monitor = Desktop.Monitors()[0];

        yield return ("shortcut: text round-trips and bad input is refused", () =>
        {
            foreach (var ok in new[] { "F6", "Alt+Shift+S", "Win+Ctrl+Alt+Shift+D1", "Win+Shift+S", "Shift+F9" })
                Check(Snipper.App.Hotkey.Parse(ok)?.ToString() == ok, ok);
            foreach (var bad in new[] { "", "+", "S", "Shift+S", "rubbish+++", "Alt+", "Foo+S", "Alt+999999", "Alt+None" })
                Check(Snipper.App.Hotkey.Parse(bad) is null, $"refuses '{bad}'");
            return Task.CompletedTask;
        });

        yield return ("editor: marks, crop, blur, undo", () =>
        {
            // Black and white stripes, 1 px wide: blurring must leave none of them.
            var stripes = new byte[100 * 80 * 4];
            for (int i = 0; i < stripes.Length; i++) stripes[i] = i % 4 == 3 || i / 4 % 2 == 0 ? (byte)255 : (byte)0;
            var picture = new Snipper.App.Picture(BitmapSource.Create(100, 80, 96, 96, PixelFormats.Bgr32, null, stripes, 400));
            byte[] Pixels()
            {
                var image = picture.Render();
                var p = new byte[image.PixelWidth * image.PixelHeight * 4];
                image.CopyPixels(p, image.PixelWidth * 4, 0);
                return p;
            }
            Check(Pixels().SequenceEqual(stripes), "untouched, every pixel is the same");
            picture.Blur(new(10, 10, 40, 40));
            var blurred = Pixels();
            bool flat = true, outside = true;
            for (int y = 0; y < 80; y++)
                for (int x = 0; x < 100; x++)
                {
                    int i = y * 400 + x * 4;
                    if (x is >= 10 and < 50 && y is >= 10 and < 50) flat &= blurred[i] is > 100 and < 155 && blurred[i + 3] == 255;
                    else outside &= blurred[i] == stripes[i];
                }
            Check(flat, "blur leaves no stripe, up to its edges");
            Check(outside, "and nothing outside changes");
            picture.Add(new GeometryDrawing(Brushes.Red, null, new RectangleGeometry(new(60, 60, 10, 10))));
            picture.CropTo(new(55, 55, 30, 20));
            var cropped = Pixels();
            Check(cropped.Length == 30 * 20 * 4, "crop size");
            Check(cropped[(5 * 30 + 5) * 4 + 2] == 255 && cropped[(5 * 30 + 5) * 4] == 0 && cropped[(5 * 30 + 4) * 4 + 1] == stripes[(60 * 100 + 59) * 4 + 1], "marks stay in place when cropped");
            picture.Undo(); picture.Undo(); picture.Undo();
            Check(!picture.CanUndo && Pixels().SequenceEqual(stripes), "undo brings the original back");
            picture.Redo();
            Check(Pixels().SequenceEqual(blurred), "redo");
            picture.CropTo(new(0, 0, 10, 10));
            Check(!picture.CanRedo, "a new edit ends redo");
            return Task.CompletedTask;
        });

        yield return ("cuts: split, remove, restore, trim, undo", () =>
        {
            var cuts = new Snipper.App.Cuts(10, 30);
            Check(!cuts.Any && !cuts.CanSplit(0) && !cuts.CanSplit(10), "untouched, and no splitting at the ends");
            cuts.Split(3); cuts.Split(6);
            Check(!cuts.Any && cuts.Kept.Count == 3, "splitting alone changes nothing in the result");
            cuts.Remove(cuts.At(4).Part);
            Check(cuts.Kept.SequenceEqual([new(0, 3), new(6, 10)]) && cuts.At(4) == (new Part(3, 6), false) && cuts.ResultLength == 7, "the middle is gone");
            Check(cuts.Limit(cuts.Kept[1], true, 1) == 3 && cuts.Limit(cuts.Kept[0], false, -5) is > 0 and < 0.04, "an end stops at its neighbour, and one picture stays");
            cuts.Replace(cuts.Kept[0], new(1, 3));
            cuts.SetSpeed(2);
            Check(cuts.ResultLength == 3, "trimmed and twice as fast");
            cuts.Undo(); cuts.Undo();
            cuts.Restore(cuts.At(4).Part);
            Check(!cuts.Any && !cuts.CanRedo, "undone and restored");
            cuts.Undo(); cuts.Remove(new(0, 3)); cuts.Remove(new(6, 10));
            Check(cuts.Kept.Count == 1, "the last part can't be removed");
            return Task.CompletedTask;
        });

        yield return ("video editor: cutting, speed and sound in the exported file", async () =>
        {
            // Each second has its own brightness and its own tone.
            await Run("ffmpeg", "-y -v error -f lavfi -i color=black:s=1280x720:r=60:d=10,format=yuv420p,geq=lum='40+18*floor(T)':cb=128:cr=128 "
                + $"-f lavfi -i aevalsrc='0.3*sin(2*PI*(400+100*floor(t))*t)|0.3*sin(2*PI*(400+100*floor(t))*t)':s=48000:d=10 -c:v libx264 -preset ultrafast -c:a aac -b:a 192k \"{Out("ten.mp4")}\"");
            var video = await VideoFile.OpenAsync(Out("ten.mp4"));
            Check(video is { Width: 1280, Height: 720, HasSound: true, Fps: 60 } && Math.Abs(video.Length - 10) < 0.05, $"opened, {video.Length:0.000} s");
            var film = await video.Film(8, 48);
            Check(film.Count == 8 && film[0].PixelHeight == 48, "film strip");
            var loud = video.Loudness(100, default);
            Check(loud.Min() > 0.2 && loud.Max() < 0.4, $"waveform {loud.Min():0.00} to {loud.Max():0.00}");

            foreach (var (name, speed, codec) in new[] { ("same", 1.0, VideoCodec.H264), ("fast", 2.0, VideoCodec.H265), ("slow", 0.5, VideoCodec.H264) })
            {
                var path = Out($"cut-{name}.mp4");
                var watch = Stopwatch.StartNew();
                await video.ExportAsync(path, [new(1, 3), new(6, 8)], speed, true, new(Codec: codec));
                var took = watch.Elapsed.TotalSeconds;
                var (w, h, seconds, frames) = await Probe(path);
                Check(w == 1280 && h == 720 && frames == (int)(240 / speed) && Math.Abs(seconds - 4 / speed) < 0.02, $"{name}: {frames} pictures, {seconds:0.000} s, took {took:0.0} s");
                await Run("ffmpeg", $"-y -v error -i \"{path}\" -vf scale=1:1,format=gray -f rawvideo \"{Out("grey.raw")}\"");
                await Run("ffmpeg", $"-y -v error -i \"{path}\" -ac 1 -ar 48000 -f s16le \"{Out("cut.raw")}\"");
                var grey = File.ReadAllBytes(Out("grey.raw"));
                var sound = MemoryMarshal.Cast<byte, short>(File.ReadAllBytes(Out("cut.raw"))).ToArray();
                Check(Math.Abs(sound.Length / 48000.0 - seconds) < 0.05, $"{name}: sound is as long, {sound.Length / 48000.0:0.000} s");
                // Compared with the original decoded the same way, so that colour ranges don't matter.
                int[] levels = [.. new[] { 0.5, 1.5, 2.5, 3.5 }.Select(t => (int)grey[(int)(t / speed * 60)])];
                int step = levels[1] - levels[0];
                Check(step > 10 && Math.Abs(levels[2] - levels[1] - 4 * step) <= 4 && Math.Abs(levels[3] - levels[2] - step) <= 2, $"{name}: pictures in order: {string.Join(", ", levels)}");
                Check(Enumerable.Range(1, grey.Length - 1).Count(i => Math.Abs(grey[i] - grey[i - 1]) > step / 2) == 3
                    && new[] { 1, 2, 3 }.All(s => Math.Abs(grey[(int)(s / speed * 60)] - levels[s]) <= 2 && Math.Abs(grey[(int)(s / speed * 60) - 1] - levels[s - 1]) <= 2), $"{name}: every cut is on its picture");
                foreach (var (at, tone) in new[] { (0.5, 500), (1.5, 600), (2.5, 1000), (3.5, 1100) })
                {
                    int from = (int)(at / speed * 48000) - 4800, crossings = 0;
                    for (int i = from; i < from + 9600; i++) if (sound[i] < 0 && sound[i + 1] >= 0) crossings++;
                    Check(Math.Abs(crossings * 5 - tone) < 25, $"{name}: {tone} Hz is {crossings * 5} Hz");
                }
            }
            Check((await VideoFile.OpenAsync(Out("cut-fast.mp4"))).Height == 720, "H.265 opens at its real size");
            await video.ExportAsync(Out("cut-silent.mp4"), [new(0, 1)], 1, false, new());
            Check((await Run("ffprobe", $"-v error -show_entries stream=codec_type -of csv=p=0 \"{Out("cut-silent.mp4")}\"")).Trim() == "video", "sound removed");
            using var stop = new CancellationTokenSource();
            try
            {
                await video.ExportAsync(Out("cut-stopped.mp4"), [new(0, 10)], 1, true, new(), p => { if (p > 0.2) stop.Cancel(); }, stop.Token);
                Check(false, "should have stopped");
            }
            catch (OperationCanceledException) { Check(!File.Exists(Out("cut-stopped.mp4")), "cancelled, and no file left"); }
        });

        yield return ("update: only newer, checkable releases from our repo are offered", () =>
        {
            const string ours = "https://github.com/Shashwat-Gupta57/Snipper/releases/download/v1.3.0/Snipper.exe";
            string Json(string tag, string name = "Snipper.exe", string url = ours, string digest = "sha256:ab") =>
                $$"""{"tag_name":"{{tag}}","assets":[{"name":"{{name}}","browser_download_url":"{{url}}","digest":"{{digest}}"}]}""";
            bool Offered(string json) => Snipper.App.Updater.Read(json, new(1, 2, 9)) is not null;
            Check(Offered(Json("v1.3.0")) && Offered(Json("v1.2.10")) && Offered(Json("v2.0")), "newer versions, 1.2.10 after 1.2.9");
            Check(!Offered(Json("v1.2.9")) && !Offered(Json("v1.2")) && !Offered(Json("nightly")), "not the same, older or unreadable");
            Check(!Offered(Json("v1.3.0", digest: "")) && !Offered(Json("v1.3.0", url: "https://example.com/Snipper.exe"))
                && !Offered(Json("v1.3.0", name: "Other.exe")) && !Offered("""{"tag_name":"v1.3.0","assets":[]}"""), "not without a checksum, from elsewhere, or without the exe");
            return Task.CompletedTask;
        });

        yield return ("quiet install: what to do", () =>
        {
            Snipper.App.QuietInstaller.Step Step(string? installed, bool enabled = true) =>
                Snipper.App.QuietInstaller.Decide(enabled, installed is null ? null : new(installed), new(2, 5, 0));
            Check(Step(null) == Snipper.App.QuietInstaller.Step.Install, "nothing installed: install");
            Check(Step("2.4.0") == Snipper.App.QuietInstaller.Step.Replace && Step("1.10.9") == Snipper.App.QuietInstaller.Step.Replace, "older: replace");
            Check(Step("2.5.0") == Snipper.App.QuietInstaller.Step.Nothing && Step("2.10.0") == Snipper.App.QuietInstaller.Step.Nothing, "the same or newer: nothing");
            Check(Step(null, false) == Snipper.App.QuietInstaller.Step.Fail && Step("2.4.0", false) == Snipper.App.QuietInstaller.Step.Fail, "debug build: fail");
            return Task.CompletedTask;
        });

        yield return ("motion: springs start at 0, settle at 1 and overshoot only with bounce", () =>
        {
            foreach (var (seconds, bounce) in new[] { (0.42, 0.28), (0.36, 0.14), (0.26, 0.0), (0.32, 0.34) })
            {
                var e = new Snipper.App.SpringEase(seconds, bounce);
                double peak = Enumerable.Range(0, 1001).Max(i => e.Ease(i / 1000.0)), least = Enumerable.Range(0, 1001).Min(i => e.Ease(i / 1000.0));
                Check(Math.Abs(e.Ease(0)) < 1e-6 && Math.Abs(e.Ease(1) - 1) < 0.005 && least > -1e-6 && (bounce == 0 ? peak <= 1 : peak is > 1 and < 1.15),
                    $"bounce {bounce}: ends at {e.Ease(1):0.0000}, peak {peak:0.000}");
            }
            return Task.CompletedTask;
        });

        yield return ("screenshot: screen", async () =>
        {
            using var w = await TestWindow.Open();
            var img = await Screenshot.CaptureAsync(CaptureTarget.Screen(monitor.Handle));
            Check(img.PixelWidth == monitor.Bounds.Width && img.PixelHeight == monitor.Bounds.Height, $"size {img.PixelWidth}x{img.PixelHeight}");
            var (x, y) = w.SolidPoint();
            CheckColor(Pixel(img, x - monitor.Bounds.X, y - monitor.Bounds.Y), 0);
            Screenshot.SavePng(img, Out("screen.png"));
            Check(BitmapFrame.Create(new Uri(Out("screen.png"))).PixelWidth == img.PixelWidth, "png reads back");
        });

        yield return ("screenshot: area", async () =>
        {
            using var w = await TestWindow.Open();
            var (x, y) = w.SolidPoint();
            var img = await Screenshot.CaptureAsync(CaptureTarget.Area(monitor.Handle, new(x - monitor.Bounds.X, y - monitor.Bounds.Y, 37, 21)));
            Check(img.PixelWidth == 37 && img.PixelHeight == 21, $"size {img.PixelWidth}x{img.PixelHeight}");
            CheckColor(Pixel(img, 0, 0), 0);
            CheckColor(Pixel(img, 36, 20), 0);
        });

        yield return ("screenshot: covered window", async () =>
        {
            using var w = await TestWindow.Open();
            using var cover = await w.Cover();
            var img = await Screenshot.CaptureAsync(CaptureTarget.Window(w.Handle));
            CheckColor(Pixel(img, 60, img.PixelHeight / 2), 0);
        });

        yield return ("video: screen, 5 s", async () =>
        {
            using var w = await TestWindow.Open();
            var r = await Recorder.RecordAsync(CaptureTarget.Screen(monitor.Handle), Out("screen.mp4"), TimeSpan.FromSeconds(5));
            await CheckVideo(r, 5, monitor.Bounds.Width & ~1, monitor.Bounds.Height & ~1, moving: true);
        });

        yield return ("video: area with odd size, 3 s", async () =>
        {
            using var w = await TestWindow.Open();
            var b = w.Bounds();
            var r = await Recorder.RecordAsync(CaptureTarget.Area(monitor.Handle, new(b.X - monitor.Bounds.X + 20, b.Y - monitor.Bounds.Y + 100, 801, 301)),
                Out("area.mp4"), TimeSpan.FromSeconds(3));
            await CheckVideo(r, 3, 800, 300, moving: true);
            CheckColor(await VideoPixel(r.Path, 1, 60, 150), 6);
        });

        yield return ("video: window covered by another, 5 s", async () =>
        {
            using var w = await TestWindow.Open();
            using var cover = await w.Cover();
            var r = await Recorder.RecordAsync(CaptureTarget.Window(w.Handle), Out("window.mp4"), TimeSpan.FromSeconds(5));
            await CheckVideo(r, 5, null, null, moving: true);
            CheckColor(await VideoPixel(r.Path, 4, 60, 200), 6);
        });

        yield return ("video: still picture keeps 60 fps", async () =>
        {
            using var w = await TestWindow.Open(animate: false);
            var r = await Recorder.RecordAsync(CaptureTarget.Window(w.Handle), Out("still.mp4"), TimeSpan.FromSeconds(3));
            await CheckVideo(r, 3, null, null, moving: false);
        });

        yield return ("video: window resized and then minimized", async () =>
        {
            using var w = await TestWindow.Open();
            var run = Recorder.RecordAsync(CaptureTarget.Window(w.Handle), Out("resize.mp4"), TimeSpan.FromSeconds(4));
            await Task.Delay(1200);
            w.Width /= 2; // now tall and narrow: black bars left and right
            await Task.Delay(1500);
            w.WindowState = WindowState.Minimized;
            var r = await run;
            await CheckVideo(r, 4, null, null, moving: false);
            var p = await VideoPixel(r.Path, 2.3, 10, 300);
            Check(p.R < 20 && p.G < 20 && p.B < 20, $"black bar after resize, got {p}");
        });

        yield return ("video: window closed while recording", async () =>
        {
            using var w = await TestWindow.Open();
            var run = Recorder.RecordAsync(CaptureTarget.Window(w.Handle), Out("closed.mp4"), TimeSpan.FromSeconds(20));
            await Task.Delay(2000);
            w.Close();
            var r = await run.WaitAsync(TimeSpan.FromSeconds(8));
            var (_, _, seconds, frames) = await Probe(r.Path);
            Check(seconds is > 1 and < 4 && frames == r.Written, $"playable, {seconds:0.00} s, {frames} frames");
        });

        yield return ("video: stop button", async () =>
        {
            using var w = await TestWindow.Open();
            using var stop = new CancellationTokenSource(2000);
            var r = await Recorder.RecordAsync(CaptureTarget.Screen(monitor.Handle), Out("stop.mp4"), stop: stop.Token);
            var (_, _, seconds, _) = await Probe(r.Path);
            Check(seconds is > 1 and < 2.2, $"{seconds:0.00} s");
        });

        yield return ("video: tiny area", async () =>
        {
            using var w = await TestWindow.Open();
            var (x, y) = w.SolidPoint();
            var r = await Recorder.RecordAsync(CaptureTarget.Area(monitor.Handle, new(x - monitor.Bounds.X, y - monitor.Bounds.Y, 15, 15)),
                Out("tiny.mp4"), TimeSpan.FromSeconds(1));
            await CheckVideo(r, 1, 160, 160, moving: false);
            CheckColor(await VideoPixel(r.Path, 0.5, 80, 80), 8);
        });

        yield return ("video: memory stays flat over 20 s", async () =>
        {
            using var w = await TestWindow.Open();
            var me = Process.GetCurrentProcess();
            var run = Recorder.RecordAsync(CaptureTarget.Screen(monitor.Handle), Out("long.mp4"), TimeSpan.FromSeconds(20), new(Sound: true));
            await Task.Delay(5000);
            me.Refresh(); long before = me.PrivateMemorySize64; var cpu = me.TotalProcessorTime;
            await Task.Delay(13000);
            me.Refresh(); long grown = (me.PrivateMemorySize64 - before) / 1_000_000;
            Console.WriteLine($"  info  cpu {(me.TotalProcessorTime - cpu).TotalSeconds / 13:P0} of one core (includes drawing the test window)");
            Check(grown < 100, $"grew {grown} MB from {before / 1_000_000} MB");
            Console.WriteLine("  info  test animation per second: " + string.Join(" ", w.Ticks.GroupBy(t => (int)t).Select(g => g.Count())));
            await CheckVideo(await run, 20, monitor.Bounds.Width & ~1, monitor.Bounds.Height & ~1, moving: true);
        });

        foreach (var (fps, codec, name) in new[] { (30, VideoCodec.H264, "h264"), (120, VideoCodec.H264, "h264"), (60, VideoCodec.H265, "hevc") })
            yield return ($"options: {fps} fps {codec}", async () =>
            {
                using var w = await TestWindow.Open();
                var r = await Recorder.RecordAsync(CaptureTarget.Screen(monitor.Handle), Out($"opt{fps}{codec}.mp4"), TimeSpan.FromSeconds(4), new(fps, codec, Sound: true));
                await CheckVideo(r, 4, monitor.Bounds.Width & ~1, monitor.Bounds.Height & ~1, moving: false, fps);
                var info = await Run("ffprobe", $"-v error -show_entries stream=codec_name,color_space -of csv=p=0 \"{r.Path}\"");
                Check(info.Contains(name) && info.Contains("bt709") && info.Contains("aac"), info.Trim().ReplaceLineEndings(" | "));
                var (x, y) = w.SolidPoint();
                CheckColor(await VideoPixel(r.Path, 2, x - monitor.Bounds.X, y - monitor.Bounds.Y), 8);
                Check(r.Dropped <= 4 * fps / 50, $"{r.Dropped} dropped");
            });

        yield return ("options: lower quality makes smaller files", async () =>
        {
            using var w = await TestWindow.Open();
            var sizes = new List<long>();
            foreach (var q in new[] { VideoQuality.Low, VideoQuality.High })
            {
                await Recorder.RecordAsync(CaptureTarget.Screen(monitor.Handle), Out($"q{q}.mp4"), TimeSpan.FromSeconds(3), new(Quality: q));
                sizes.Add(new FileInfo(Out($"q{q}.mp4")).Length);
            }
            Check(sizes[0] < sizes[1] * 0.7, $"low {sizes[0] / 1000} KB, high {sizes[1] / 1000} KB");
        });

        yield return ("sound: beep is recorded at the right moment", async () =>
        {
            using var w = await TestWindow.Open();
            var clock = new Stopwatch();
            // Playback starts late by an unknown amount, so listen live as well and compare the file with that.
            double stamped = -1;
            long startQpc = 0;
            using var ear = new NAudio.Wave.WasapiRecorderBuilder().WithLoopbackCapture().WithSharedMode()
                .WithFormat(new NAudio.Wave.WaveFormat(48000, 16, 2)).WithBufferLength(20).Build();
            ear.DataAvailable += (data, flags, _, qpc) =>
            {
                var v = MemoryMarshal.Cast<byte, short>(data);
                if (v.Length == 0 || stamped >= 0 || clock.Elapsed.TotalSeconds < 1.9) return; // the beep can't come earlier
                // Only the beep's pitch counts; other sound may be playing.
                double re = 0, im = 0;
                for (int i = 0; i < v.Length; i += 2)
                {
                    double hann = 1 - Math.Cos(2 * Math.PI * i / v.Length); // keeps loud low sounds out
                    re += v[i] * hann * Math.Cos(2 * Math.PI * 7350 * (i / 2) / 48000);
                    im += v[i] * hann * Math.Sin(2 * Math.PI * 7350 * (i / 2) / 48000);
                }
                if (Math.Sqrt(re * re + im * im) / (v.Length / 4.0) > 400) stamped = (qpc - startQpc * 1e7 / Stopwatch.Frequency) / 1e7;
            };
            using var beep = new System.Media.SoundPlayer(Beep());
            beep.Load();
            ear.StartRecording();
            var run = Recorder.RecordAsync(CaptureTarget.Window(w.Handle), Out("sound.mp4"), TimeSpan.FromSeconds(5), new(Sound: true), started: () => { clock.Start(); startQpc = Stopwatch.GetTimestamp(); });
            while (clock.Elapsed.TotalSeconds < 1) await Task.Delay(5);
            beep.Play();
            var r = await run;
            Check(r.SoundProblem is null, $"problem: {r.SoundProblem ?? "none"}");
            await CheckVideo(r, 5, null, null, moving: false);
            await Run("ffmpeg", $"-y -v error -i \"{r.Path}\" -af bandpass=f=7350:width_type=h:w=150,bandpass=f=7350:width_type=h:w=150 -ac 1 -ar 48000 -f s16le \"{Out("beep.raw")}\"");
            var pcm = MemoryMarshal.Cast<byte, short>(File.ReadAllBytes(Out("beep.raw"))).ToArray();
            Check(Math.Abs(pcm.Length / 48000.0 - 5) < 0.1, $"sound lasts {pcm.Length / 48000.0:0.000} s");
            var loud = pcm.Chunk(480).Select(c => Math.Sqrt(c.Average(v => (double)v * v))).ToList();
            double peak = loud.Max(), at = loud.FindIndex(v => v > peak / 2) / 100.0;
            Check(peak > 100, $"beep level {peak:0}");
            double second = at + 0.5 + loud.Skip((int)(at * 100) + 50).ToList().FindIndex(v => v > peak / 2) / 100.0;
            Check(Math.Abs(second - at - 1) < 0.015, $"two beeps 1 s apart are {second - at:0.00} s apart");
            Check(Math.Abs(at - stamped) < 0.04, $"heard at {stamped:0.000} s, in the file at {at:0.000} s");
        });

        yield return ("sound: no gaps, repeats or clicks", async () =>
        {
            using var w = await TestWindow.Open();
            // An independent copy of the same sound. Whatever else is playing is in both.
            var copy = new List<float>();
            using var ear = new NAudio.Wave.WasapiRecorderBuilder().WithLoopbackCapture().WithSharedMode()
                .WithFormat(new NAudio.Wave.WaveFormat(48000, 16, 2)).WithBufferLength(100).Build();
            ear.DataAvailable += (data, _, _, _) =>
            {
                var v = MemoryMarshal.Cast<byte, short>(data);
                lock (copy) for (int i = 0; i + 1 < v.Length; i += 2) copy.Add((v[i] + v[i + 1]) / 2f);
            };
            using var noise = new System.Media.SoundPlayer(Wav(48000 * 24, Noise()));
            noise.Load();
            noise.Play();
            await Task.Delay(700);
            ear.StartRecording();
            var r = await Recorder.RecordAsync(CaptureTarget.Screen(monitor.Handle), Out("clean.mp4"), TimeSpan.FromSeconds(20), new(Codec: VideoCodec.H265, Sound: true));
            await Task.Delay(300);
            ear.StopRecording();
            noise.Stop();
            await Run("ffmpeg", $"-y -v error -i \"{r.Path}\" -ac 1 -ar 48000 -f s16le \"{Out("clean.raw")}\"");
            var file = MemoryMarshal.Cast<byte, short>(File.ReadAllBytes(Out("clean.raw"))).ToArray().Select(v => (float)v).ToArray();
            float[] mix;
            lock (copy) mix = [.. copy];

            // Every 0.1 s must be the same sound at the same offset: a gap or repeat moves the offset, a click lowers the match.
            const int Block = 4800;
            var offsets = new List<int>();
            var matches = new List<double>();
            int around = -1;
            for (int b = 24000; b + Block < file.Length - 24000; b += Block)
            {
                var (best, match) = around < 0 ? Match(file, b, Block, mix, 0, mix.Length - Block) : Match(file, b, Block, mix, b + around - 400, b + around + 400);
                if (around < 0) around = best - b;
                offsets.Add(best - b);
                matches.Add(match);
            }
            Check(offsets.Max() - offsets.Min() <= 2, $"offset moves by {offsets.Max() - offsets.Min()} samples over {offsets.Count} blocks");
            Check(matches.Min() > 0.9, $"match with the original: worst {matches.Min():0.000}, average {matches.Average():0.000}");
        });

        yield return ("error: failed recording leaves no empty file", async () =>
        {
            try
            {
                await Recorder.RecordAsync(CaptureTarget.Window(0x7FFFFFF0), Out("bad.mp4"), TimeSpan.FromSeconds(1));
                Check(false, "should have failed");
            }
            catch (Exception e) { Check(!File.Exists(Out("bad.mp4")), e.Message); }
        });
    }

    static async Task CheckVideo(RecordingResult r, double seconds, int? width, int? height, bool moving, int fps = 60)
    {
        var (w, h, s, frames) = await Probe(r.Path);
        Check(width is null || (w == width && h == height), $"size {w}x{h}");
        Check(Math.Abs(s - seconds) < 0.06, $"length {s:0.000} s");
        Check(frames >= seconds * fps * 0.98, $"{frames} frames = {frames / seconds:0.0} fps, {r.Dropped} dropped, {r.Captured} delivered by Windows");
        if (!moving) return;
        var log = await Run("ffmpeg", $"-hide_banner -i \"{r.Path}\" -vf mpdecimate=hi=200:lo=100:frac=0.0001 -fps_mode vfr -f null -");
        int distinct = int.Parse(System.Text.RegularExpressions.Regex.Matches(log, @"frame=\s*(\d+)")[^1].Groups[1].Value);
        Check(distinct >= seconds * 60 * 0.9, $"{distinct} distinct frames = {distinct / seconds:0.0} fps of real motion");
    }

    static async Task<(int W, int H, double Seconds, int Frames)> Probe(string path)
    {
        var o = await Run("ffprobe", $"-v error -select_streams v:0 -count_frames -show_entries stream=width,height,duration,nb_read_frames -of csv=p=0 \"{path}\"");
        var p = o.Trim().Split(',');
        return (int.Parse(p[0]), int.Parse(p[1]), double.Parse(p[2], CultureInfo.InvariantCulture), int.Parse(p[3]));
    }

    static async Task<Color> VideoPixel(string path, double at, int x, int y)
    {
        var png = Out("frame.png");
        await Run("ffmpeg", $"-y -v error -ss {at.ToString(CultureInfo.InvariantCulture)} -i \"{path}\" -frames:v 1 \"{png}\"");
        using var f = File.OpenRead(png);
        return Pixel(BitmapFrame.Create(f, BitmapCreateOptions.None, BitmapCacheOption.OnLoad), x, y);
    }

    static Color Pixel(BitmapSource img, int x, int y)
    {
        var px = new byte[4];
        new FormatConvertedBitmap(img, PixelFormats.Bgra32, null, 0).CopyPixels(new Int32Rect(x, y, 1, 1), px, 4, 0);
        return Color.FromRgb(px[2], px[1], px[0]);
    }

    static async Task<string> Run(string exe, string args)
    {
        using var p = Process.Start(new ProcessStartInfo(exe, args) { RedirectStandardOutput = true, RedirectStandardError = true })!;
        var o = p.StandardOutput.ReadToEndAsync();
        var e = p.StandardError.ReadToEndAsync();
        await p.WaitForExitAsync();
        return await o + await e;
    }

    /// <summary>A silent second, then two quiet quarter-second 7350 Hz tones starting 1 s apart.</summary>
    static Stream Beep() => Wav(120000, i => i < 48000 || i % 48000 >= 12000 ? 0 : 1500 * Math.Sin(2 * Math.PI * 7350 * i / 48000));

    /// <summary>Quiet, soft noise: never repeats, so it can only match itself at one offset.</summary>
    static Func<int, double> Noise()
    {
        var random = new Random(1);
        double v = 0;
        return _ => v = v * 0.8 + (random.NextDouble() - 0.5) * 1000;
    }

    static Stream Wav(int samples, Func<int, double> sample)
    {
        var s = new MemoryStream();
        var w = new BinaryWriter(s);
        int bytes = samples * 2;
        w.Write("RIFF"u8); w.Write(36 + bytes); w.Write("WAVEfmt "u8); w.Write(16); w.Write((short)1); w.Write((short)1);
        w.Write(48000); w.Write(96000); w.Write((short)2); w.Write((short)16); w.Write("data"u8); w.Write(bytes);
        for (int i = 0; i < samples; i++) w.Write((short)sample(i));
        s.Position = 0;
        return s;
    }

    /// <summary>Where in b, between from and to, the block of a fits best, and how well (1 = identical).</summary>
    static (int At, double Match) Match(float[] a, int start, int length, float[] b, int from, int to)
    {
        var results = new double[Math.Max(0, Math.Min(to, b.Length - length) - Math.Max(0, from) + 1)];
        Parallel.For(0, results.Length, k =>
        {
            int at = Math.Max(0, from) + k;
            double ab = 0, aa = 1e-9, bb = 1e-9;
            for (int i = 0; i < length; i++)
            {
                double x = a[start + i], y = b[at + i];
                ab += x * y; aa += x * x; bb += y * y;
            }
            results[k] = ab / Math.Sqrt(aa * bb);
        });
        int best = Array.IndexOf(results, results.Max());
        return (Math.Max(0, from) + best, results[best]);
    }
    static string Out(string name) => Path.Combine(outDir, name);

    static void CheckColor(Color c, int tolerance) =>
        Check(Math.Abs(c.R - Solid.R) <= tolerance && Math.Abs(c.G - Solid.G) <= tolerance && Math.Abs(c.B - Solid.B) <= tolerance,
            $"colour {c.R},{c.G},{c.B} (expected {Solid.R},{Solid.G},{Solid.B})");

    static void Check(bool ok, string what)
    {
        if (!ok) failures++;
        Console.WriteLine($"  {(ok ? "ok  " : "FAIL")}  {what}");
    }

    [DllImport("user32")] static extern bool SetProcessDpiAwarenessContext(nint value);

    /// <summary>Left half a known colour, right half moving on every display refresh.</summary>
    sealed class TestWindow : Window, IDisposable
    {
        readonly TranslateTransform move = new();
        readonly Stopwatch clock = Stopwatch.StartNew();
        bool closed;

        public static async Task<TestWindow> Open(bool animate = true)
        {
            var w = new TestWindow
            {
                Title = "Snipper test", Left = 100, Top = 80, Width = 700, Height = 480, Topmost = true, ShowActivated = false,
            };
            w.Closed += (_, _) => w.closed = true;
            var bar = new Border { Width = 60, Background = Brushes.White, HorizontalAlignment = HorizontalAlignment.Left, RenderTransform = w.move };
            var right = new Grid { Background = Brushes.DarkBlue, ClipToBounds = true, Children = { bar } };
            Grid.SetColumn(right, 1);
            w.Content = new Grid
            {
                Background = new SolidColorBrush(Solid),
                ColumnDefinitions = { new(), new() },
                Children = { right },
            };
            if (animate) CompositionTarget.Rendering += w.Tick;
            w.Show();
            await Task.Delay(700);
            return w;
        }

        public readonly List<double> Ticks = [];

        void Tick(object? s, EventArgs e)
        {
            Ticks.Add(clock.Elapsed.TotalSeconds);
            move.X = Ticks[^1] * 300 % 280;
        }

        public nint Handle => new WindowInteropHelper(this).Handle;

        public (int X, int Y) SolidPoint()
        {
            if (WindowState == WindowState.Minimized) throw new InvalidOperationException("Someone minimized the test window, run this test again.");
            var p = PointToScreen(new Point(80, 200));
            return ((int)p.X, (int)p.Y);
        }

        public Int32Rect Bounds()
        {
            var p = PointToScreen(new Point(0, 0));
            return new((int)p.X, (int)p.Y, 0, 0);
        }

        public async Task<TestWindow> Cover()
        {
            var c = new TestWindow
            {
                Title = "Snipper cover", Left = Left - 20, Top = Top - 20, Width = Width + 40, Height = Height + 40,
                Topmost = true, ShowActivated = false, Background = Brushes.Green,
            };
            c.Show();
            await Task.Delay(700);
            return c;
        }

        public void Dispose()
        {
            CompositionTarget.Rendering -= Tick;
            if (!closed) Close();
        }
    }
}
