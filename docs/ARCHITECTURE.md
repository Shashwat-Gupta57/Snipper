# Architecture

C# on .NET 10, WPF for the interface. Four projects:

- **Snipper.Core** captures and records. It has no interface and can be used from code.
- **Snipper.App** is the program.
- **Snipper.Unins** is the uninstaller, a small .NET Framework program carried inside Snipper.exe.
- **Snipper.Tests** records real windows and checks the files.

## How a recording is made

```
Windows.Graphics.Capture ──► newest frame (GPU texture)
                                   │   Capture.cs
        pacing thread, one tick per frame   Recorder.cs
                                   ▼
        GPU video processor: crop, scale, convert to NV12 BT.709
                                   ▼
        bounded queue ──► MediaStreamSource ──► MediaTranscoder ──► MP4
                                   ▲
 WASAPI loopback ──► SystemSound ──┘   (AAC, only when sound is on)
```

1. **Capture.** Windows hands over a GPU texture whenever the picture changes, faster than 60 times a second on fast screens. Only the newest is kept.
2. **Pacing.** A separate thread ticks at the chosen frame rate using a high-resolution timer. Each tick draws the newest frame, so a still picture still gives a steady frame rate. If the PC falls behind, frames are skipped and counted, and the rest keep their correct times.
3. **Conversion.** The GPU crops, scales and converts in one step. Colours are always BT.709 and tagged as such. A window resized while recording is scaled with black bars.
4. **Encoding.** `MediaTranscoder` is asked for hardware encoding.
5. **Sound.** Windows stamps each packet with the same clock the video uses. Pieces are joined end to end, and only a jump over 50 ms (silence, or drift) moves the position. Sound is read 150 ms after it was heard, so late packets still make it.
6. **End.** A recording ends at its duration, when stopped, or when the recorded window closes.

## How a screenshot is made

Every screen is copied the moment the capture screen opens, and that frozen picture is what you select from. The copy is made with GDI, which needs no GPU device: creating one after a pause took 0.25 s and more. When the mouse pointer is to be in screenshots, Windows.Graphics.Capture is used instead. A window screenshot is taken from the window itself when you click it, so whatever covers it is not in the picture.

## How editing works

The result bar, the viewer and the editor look like one island: `EditorWindow` opens at the bar's place and size, the bar closes under it, and the island grows. `Picture` holds the original, the list of marks and the kept part; undo and redo go back and forth between such states. On screen the picture is scaled once to the size it is shown at. Saving draws everything at full size and then does what the settings say, as a new file.

Blur replaces each square of at least 16 pixels by its average and blends between the averages, so the details are not in the saved file. It covers the area without see-through edges.

## How video editing works

`VideoWindow` grows from the result bar like the screenshot editor. `Cuts` holds the parts that are kept, the speed and the sound, with undo; the file itself is never changed. All cuts fall on a picture of the video.

**Preview.** Windows' `MediaPlayer` plays the original with its sound and hands over each picture, which the GPU scales to the size on screen. Parts that were removed are jumped over, so a short hitch at a cut is only in the preview.

**Export.** `VideoFile.ExportAsync` goes through the new video picture by picture. For each it works out which moment of the original belongs there, reads on to it in the GPU decoder, and gives a copy to the same encoder a recording uses. So cuts are exact, a faster video skips pictures and a slower one repeats them. The frame rate stays; codec and quality are those in the settings.

**Sound.** The kept parts are joined with 5 ms fades, so that cuts don't click. For another speed, 20 ms pieces are laid over each other where their waves fit best (WSOLA), which keeps the pitch.

## How the shortcut works

| Mode | Mechanism | Used when |
|---|---|---|
| Normal | `RegisterHotKey` | The combination is free |
| Priority | Low-level keyboard hook on its own thread | It is in use and you allowed Snipper to take it |

Some laptops turn F6 into Win+Shift+S before Windows sees it. No list of registered shortcuts shows that, so choosing F6 asks you to press it once and looks at what arrives.

## Motion

The toolbar, the recording bar and the results are one black island. It comes in over the chosen edge as a small capsule and springs open, its items pop in from the centre, and it leaves by closing to a capsule and slipping over the edge. Changing between screenshot and video, and from recording to result, changes its length. On the left and right it is vertical and shows icons only; the names are in the tooltips. The recording bar and results keep off the taskbar, the toolbar covers it.

Springs are described by duration and bounce, after Apple's session *Animate with springs* (WWDC23). Apple does not publish the Dynamic Island's own values; these were tuned by looking at recorded frames. Results use slower springs. The dimming of the capture screen is the whole window fading over the desktop it pictures, done by Windows' compositor.

Nothing waits for an animation, an interrupted one continues from where it is, and all of them are off when Windows' animation effects are off.

## Staying in front or leaving

The capture screen, settings, an enlarged result and the viewer close when another app comes to the front. The editors stay, on top, until their edits are saved or discarded. While the capture screen is open, Esc is registered as a global shortcut, so it works wherever the keyboard is; when Windows refuses the capture screen the keyboard, it joins the input of the app in front for a moment to get it.

## Only one copy runs

A second copy signals the first through the named event `Local\Snipper.Open` and exits. `Local\Snipper.Quit` asks the running copy to quit; the uninstaller and newer downloads use it. Any program of the same user can set either event.

| Argument | Used for |
|---|---|
| `--background` | Start with Windows: no capture screen, and no question for a shortcut if none was ever chosen |
| `--quiet-install`, with `--desktop` and `--autostart` | Installing from another program's setup without any window, see [Installing](INSTALLING.md#from-another-programs-setup) |
| `--install <target> <process>` | The downloaded update replaces the old exe |
| `--updated` | First start after an update |
| `--installed` | First start after installing |
| `--after <process>` | Wait until that process has ended |

## What other programs rely on

- **Window titles.** Another program finds Snipper's windows by titles that start with `Snipper`, to stay below them. Keep that for every window: the capture screen, the recording bar and results, both editors, settings and the shortcut window. Three kinds have never fitted and can't be found that way: the shortcut window when it installs (`Install Snipper`), the folder pickers, and the uninstaller's messages (`Uninstall Snipper`).
- **The quiet install:** its arguments and exit codes, the release file's name `Snipper.exe`, and the folder `%LOCALAPPDATA%\Programs\Snipper`.

## Decisions

| Decision | Reason |
|---|---|
| C#, not C++ or Java | Windows capture and encoding APIs are directly available, and errors give stack traces. The GPU does the heavy work. |
| `MediaTranscoder`, not FFmpeg | Part of Windows, uses the GPU encoder, nothing to ship |
| Own colour conversion | Windows chose BT.601 or BT.709 by frame size without saying which |
| Windows' decoder is called directly through COM | Windows offers it no other way, and a package for a dozen functions would be another dependency |
| The video editor's picture is at most 860×500 | Every picture is drawn by the processor |
| Overlays are hidden first and closed last | Closing WPF's last visible window froze the app for 1.3 s |
| The exe is its own installer | One file to download, and the updater already replaces that file |
| The uninstaller is a separate .NET Framework program | 18 KB, and works when Snipper.exe is damaged |
| The interface is drawn by the processor | A graphics driver costs over 100 MB. Capturing, converting and encoding still use the GPU. |
| The exe is not compressed | About 80 MB less memory, for a 188 MB download |
| Compiled ahead (ReadyToRun), except the Windows API projections | Nothing is compiled while being used, for 12 MB more |
| Opts out of Windows' power throttling | Programs without a visible window are slowed down, and a shortcut should be answered at once. It does nothing while waiting. |
| A hidden capture screen is built and discarded after starting | The first opening then finds its code loaded |
| The GPU device is kept for 30 s | Opening again takes 50–70 ms instead of 230 ms |
| Installs per user | No administrator rights, so updates need none either |
| Updates are installed by the new exe | A running single-file exe reads parts of itself later, so it can't safely be replaced under itself |

## Code index

### Snipper.Core

| File | What it holds |
|---|---|
| `Capture.cs` | `CaptureTarget` (screen, window or area), `Screenshot` (also the GDI copy of a screen), and `Capture`: Windows.Graphics.Capture, GPU conversion, reading pixels |
| `Recorder.cs` | `Recorder.RecordAsync`, recording options and results, pacing, encoder settings, `PreciseTimer` |
| `VideoFile.cs` | A video opened for editing: size, film strip, waveform, exporting |
| `VideoDecoder.cs` | Reads a video's pictures one by one, decoded on the GPU |
| `CutSound.cs` | The sound of the kept parts, at another speed if wanted |
| `VideoPlayer.cs` | Plays a video for the preview |
| `SystemSound.cs` | Loopback capture of what the PC plays, placed on the recording's clock |
| `SharedDevice.cs` | The one GPU device, released 30 s after its last use |
| `Desktop.cs` | Lists monitors and open windows; cursor position |

### Snipper.App

| File | What it holds |
|---|---|
| `App.xaml` | Colours and control styles. Coloured text or background means clickable; grey text is a value. |
| `App.xaml.cs` | Start, tray icon, opening windows, taking captures, update flow, quitting; toolbar `Options` and `Selection` |
| `OverlayWindow` | Frozen capture screen, toolbar, selecting an area, window or screen |
| `PillWindow` | Recording bar with Stop, and the result afterwards, small or enlarged |
| `EditorWindow` | Viewer and editor for a screenshot |
| `Picture.cs` | A screenshot being edited: marks, crop, blur, undo, drawing it all |
| `VideoWindow` | Editor for a recording: preview, timeline, exporting |
| `Cuts.cs` | What is kept of a recording, its speed and sound, undo |
| `SettingsWindow` | Settings, version, updates, quit |
| `SetupWindow` | Installing, choosing the shortcut, conflict check, priority consent |
| `Settings.cs` | Settings file, and **Start with Windows** |
| `Hotkey.cs` | Shortcut text format, registering, conflict detection; creating Start menu and desktop links |
| `Island.cs` | The island and the edge it belongs to |
| `Segmented.cs` | A row of choices with a sliding highlight |
| `Frameless.cs` | Windows without the system title bar; noticing that another app came to the front |
| `Motion.cs` | All animations, and the spring they use |
| `KeyHook.cs` | Low-level keyboard hook |
| `Updater.cs` | Check, download, verify and install updates; replacing an exe safely |
| `Installer.cs` | Installing, taking back a failed install, and the installed apps entry |
| `QuietInstaller.cs` | `--quiet-install`: deciding what to do, and the exit codes |
| `app.manifest` | Per-monitor scaling |
| `Snipper.ico` | Icon |

### Snipper.Unins

| File | What it holds |
|---|---|
| `Program.cs` | The uninstaller |
| `app.manifest` | States that no administrator is needed |

### Elsewhere

| File | What it holds |
|---|---|
| `Snipper.Tests/Program.cs` | All automated tests |
| `.github/workflows/release.yml` | Builds and publishes a release when a version tag is pushed |
| `Snipper.slnx` | Solution file |
| `web/` | The website, on the branch `web`; see below |
| `LICENSE`, `THIRD-PARTY-NOTICES.md` | GPL-3.0, and the licences of components |
| `CLAUDE.md` | Instructions for AI coding assistants working here |

### The website

[snip.talken.in](https://snip.talken.in/): one page in plain HTML, CSS and JavaScript, bundled by Vite. No picture is loaded: the paper shapes, wallpapers and video are drawn in the browser. The previews are redrawn versions of Snipper's interface, not screenshots.

| File in `web` | What it holds |
|---|---|
| `index.html` | All text and structure |
| `src/style.css` | Looks and transitions |
| `src/main.js` | Scrolling, parallax, the scissors between sections, the shortcut, shape and frame rate sections |
| `src/art.js` | Draws the paper shapes, and the landscape used as wallpaper and video |
| `src/snip.js` | The navigation strip, and taking a real snip of the first screen, which leaves a hole |
| `src/film.js` | The small video editor |
| `src/parts.js` | Sliding choices, icons, headlines cut in two; the springs of `Motion.cs` as CSS curves |
| `docs/*.md` | The documentation for users, one file per chapter, in the order of their numbers. The only source: the build makes `docs.html` and `llms-full.txt` from it, and fails on two headings with the same name or a link to a missing one. |
| `docs.html`, `src/docs.css`, `src/docs.js` | The page around it, its looks, and the search. Each table row and each part under a heading is one answer. |
| `vite.config.js` | Turns the chapters into the page and the text file |
| `public/llms.txt` | Written by hand for AI assistants: facts, how to help a user, what not to say, the site's design |
| `public/` | Also the icon, picture for shared links, font licence, `robots.txt`, `sitemap.xml`, and `CNAME` with the site's domain |

With reduced motion turned on in the system, nothing moves by itself.

## Dependencies

| Package | Version | Used for |
|---|---|---|
| Vortice.Direct3D11 | 3.8.3 | Direct3D 11 from C# |
| NAudio.Wasapi | 3.3.0 | Sound capture, reading the sound of a video |

They bring in Vortice.DXGI, Vortice.DirectX, Vortice.Mathematics, SharpGen.Runtime (a 2.4.2 beta, required by Vortice), NAudio.Core and System.Numerics.Tensors. The tests also need ffmpeg and ffprobe on the PATH; the app does not.

The website uses the font Bricolage Grotesque (`@fontsource-variable/bricolage-grotesque` 5.3.2), Vite and marked to build, and gh-pages to publish. None of it is part of Snipper.exe.
