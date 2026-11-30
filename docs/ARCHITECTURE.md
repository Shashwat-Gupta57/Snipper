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

Every screen is captured the moment the capture screen opens, and that frozen picture is what you select from. A window screenshot is taken from the window itself when you click it, so whatever covers it is not in the picture.

## How the shortcut works

| Mode | Mechanism | Used when |
|---|---|---|
| Normal | `RegisterHotKey` | The combination is free |
| Priority | Low-level keyboard hook on its own thread | It is in use and you allowed Snipper to take it |

Some laptops turn F6 into Win+Shift+S before Windows sees it. No list of registered shortcuts shows that, so choosing F6 asks you to press it once and looks at what arrives.

## Motion

The toolbar, the recording bar and the results are one black island. It comes in over the chosen edge as a small capsule and springs open, its items pop in from the centre, and it leaves by closing to a capsule and slipping over the edge. Changing between screenshot and video, and from recording to result, changes its length. On the left and right it is vertical and shows icons only; the names are in the tooltips. The recording bar and results keep off the taskbar, the toolbar covers it.

Springs are described by duration and bounce, after Apple's session *Animate with springs* (WWDC23). Apple does not publish the Dynamic Island's own values; these were tuned by looking at recorded frames. Nothing waits for an animation, an interrupted one continues from where it is, and all of them are off when Windows' animation effects are off.

## Only one copy runs

A second copy signals the first through the named event `Local\Snipper.Open` and exits. `Local\Snipper.Quit` asks the running copy to quit; the uninstaller and newer downloads use it. Any program of the same user can set either event.

| Argument | Used for |
|---|---|
| `--background` | Start with Windows: no capture screen |
| `--install <target> <process>` | The downloaded update replaces the old exe |
| `--updated` | First start after an update |
| `--installed` | First start after installing |
| `--after <process>` | Wait until that process has ended |

## Decisions

| Decision | Reason |
|---|---|
| C#, not C++ or Java | Windows capture and encoding APIs are directly available, and errors give stack traces. The GPU does the heavy work. |
| `MediaTranscoder`, not FFmpeg | Part of Windows, uses the GPU encoder, nothing to ship |
| Own colour conversion | Windows chose BT.601 or BT.709 by frame size without saying which |
| Overlays are hidden first and closed last | Closing WPF's last visible window froze the app for 1.3 s |
| The exe is its own installer | One file to download, and the updater already replaces that file |
| The uninstaller is a separate .NET Framework program | 18 KB, and works when Snipper.exe is damaged |
| The interface is drawn by the processor | A graphics driver costs over 100 MB. Capturing, converting and encoding still use the GPU. |
| The exe is not compressed | About 80 MB less memory, for a 176 MB download |
| The GPU device is kept for 30 s | Opening again takes 50–70 ms instead of 230 ms |
| Installs per user | No administrator rights, so updates need none either |
| Updates are installed by the new exe | A running single-file exe reads parts of itself later, so it can't safely be replaced under itself |

## Code index

### Snipper.Core

| File | What it holds |
|---|---|
| `Capture.cs` | `CaptureTarget` (screen, window or area), `Screenshot`, and `Capture`: Windows.Graphics.Capture, GPU conversion, reading pixels |
| `Recorder.cs` | `Recorder.RecordAsync`, recording options and results, pacing, encoder settings, `PreciseTimer` |
| `SystemSound.cs` | Loopback capture of what the PC plays, placed on the recording's clock |
| `SharedDevice.cs` | The one GPU device, released 30 s after its last use |
| `Desktop.cs` | Lists monitors and open windows; cursor position |

### Snipper.App

| File | What it holds |
|---|---|
| `App.xaml` | Colours and control styles. Coloured text or background means clickable; grey text is a value. |
| `App.xaml.cs` | Start, tray icon, opening windows, taking captures, update flow, quitting; toolbar `Options` and `Selection` |
| `OverlayWindow` | Frozen capture screen, toolbar, selecting an area, window or screen |
| `PillWindow` | Recording bar with Stop, and the result afterwards |
| `SettingsWindow` | Settings, version, updates, quit |
| `SetupWindow` | Installing, choosing the shortcut, conflict check, priority consent |
| `Settings.cs` | Settings file, and **Start with Windows** |
| `Hotkey.cs` | Shortcut text format, registering, conflict detection; creating Start menu and desktop links |
| `Island.cs` | The island and the edge it belongs to |
| `Segmented.cs` | A row of choices with a sliding highlight |
| `Frameless.cs` | Windows without the system title bar |
| `Motion.cs` | All animations, and the spring they use |
| `KeyHook.cs` | Low-level keyboard hook |
| `Updater.cs` | Check, download, verify and install updates; replacing an exe safely |
| `Installer.cs` | Installing, and the installed apps entry |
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
| `LICENSE`, `THIRD-PARTY-NOTICES.md` | GPL-3.0, and the licences of components |
| `CLAUDE.md` | Instructions for AI coding assistants working here |

## Dependencies

| Package | Version | Used for |
|---|---|---|
| Vortice.Direct3D11 | 3.8.3 | Direct3D 11 from C# |
| NAudio.Wasapi | 3.3.0 | Sound capture |

They bring in Vortice.DXGI, Vortice.DirectX, Vortice.Mathematics, SharpGen.Runtime (a 2.4.2 beta, required by Vortice), NAudio.Core and System.Numerics.Tensors. The tests also need ffmpeg and ffprobe on the PATH; the app does not.
