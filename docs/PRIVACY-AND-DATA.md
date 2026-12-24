# Privacy and data

Everything Snipper reads, keeps, writes or sends. Describes version 2.5.0.

**In short:** no account, no analytics, no telemetry, no log files and no crash reports. Captures are written only to your computer. The only server Snipper contacts is GitHub, for updates.

## What it captures

| What | When | Where it goes |
|---|---|---|
| A still picture of **every** screen | Each time the capture screen opens, so it can be shown frozen | Memory only. The part you select is kept; the rest is discarded when the capture screen closes. During a recording it stays in memory until the recording ends. |
| The last picture of a recording | When it ends, for the small picture in the result | Memory only, until the result closes |
| Window titles and positions | Each time the capture screen opens, so a window can be picked | Memory only |
| Screen, window or area video | Only while you record | The video file |
| Everything the computer is playing | Only while you record with **Computer sound** on | The video file. This includes calls and notifications, not only the recorded window. |
| Microphone | Never | |
| Camera | Never | |

Snipper hides its recording bar, results, viewer and editors from captures. It can't record protected video such as many streaming services; that usually appears black.

## Keyboard

- **Normal mode:** Windows tells Snipper only when its own shortcut is pressed. It sees no other keys.
- **Priority mode** (you tick *Give Snipper priority*): Snipper uses a low-level keyboard hook, which sees **every** key press on the computer. Each press is compared with the shortcut and passed on. Key presses are never stored, written or sent. The code is [KeyHook.cs](../Snipper.App/KeyHook.cs).
- **While the capture screen is open** Esc is registered with Windows as a shortcut, so Esc closes it wherever the keyboard is.
- **While the shortcut window is open** the same hook runs, so it can tell which key you pressed. It keeps a key from other apps only while that window is in front.

## Clipboard

Snipper writes to the clipboard when a capture is set to *Copy* or *Copy and save*: an image for screenshots, a file reference for videos. **Copy** in the viewer does the same. It never reads the clipboard.

## Files it writes

| Location | Contents | Removed |
|---|---|---|
| `Pictures\Snipper\Snip <date time>.png` | Screenshots. Folder can be changed. | Never by Snipper |
| `Videos\Snipper\Recording <date time>.mp4` | Recordings and edited videos. Folder can be changed. | Never by Snipper, except a failed recording that holds nothing |
| `%TEMP%\Snipper\Recording *.mp4` | Videos set to *Copy* only, so there is a file to paste; and an edited video while it is being exported | A finished export moves to the video folder, a stopped or failed one is deleted at once. The rest at the next start after they are a day old. |
| `%LOCALAPPDATA%\Programs\Snipper\Snipper.exe` and `unins.exe` | The installed program, 188 MB and 18 KB | By uninstalling |
| `%APPDATA%\Snipper\settings.json` | The settings window's choices, including the two folder paths | Never by Snipper |
| `%APPDATA%\Snipper\shortcut.txt` | The shortcut, and `priority` on a second line if chosen | Never by Snipper |
| `%LOCALAPPDATA%\Snipper\update\Snipper.exe` | A downloaded update | 10 seconds after the new version starts |
| `Snipper.exe.old`, next to the exe | The previous version, during an update | 10 seconds after the new version starts |
| `Snipper.exe.probe`, next to the exe | Empty file, to check that the folder can be written | Immediately |
| `%TEMP%\.net\Snipper\<id>\` | Five native Windows UI libraries the .NET runtime unpacks from the exe, about 8 MB per version | By uninstalling. Old versions' folders can be deleted. |
| Start menu `Programs\Snipper.lnk` | Start menu entry, added when installing | By uninstalling. If you delete it, updates do not add it again. |
| Desktop `Snipper.lnk` | Only if chosen when installing | The same |

**Cloud folders:** if your Pictures or Videos folder is synchronised, for example by OneDrive, captures saved there are uploaded by that service. Change the folder in settings to avoid this.

File names contain the date and time only. Snipper adds no name, computer name or location to captures.

**Editing** saves or copies the edited screenshot as a new capture. The original file stays where it is, **including whatever you blurred or cropped away**; delete it yourself if it must not be kept. The edited file contains only what you see in it.

The same goes for **edited videos**: the original recording stays, **with the parts and the sound you removed**. The exported file is encoded anew from the kept parts and contains nothing of the rest. While the editor is open, Snipper reads the recording, its pictures for the film strip, and its sound for the waveform; these are kept in memory only.

### settings.json

| Key | Values | Default |
|---|---|---|
| `Edge` | `Top`, `Bottom`, `Left`, `Right` | `Top` |
| `KeepMode` | true (open with screenshot or video, whichever was last used), false (always screenshot) | false |
| `Fps` | 30, 60, 120 | 60 |
| `Codec` | `H264`, `H265` | `H264` |
| `Quality` | `Low`, `Medium`, `High` | `High` |
| `Sound` | true, false | true |
| `VideoPointer` | true, false | true |
| `ScreenshotPointer` | true, false | false |
| `AfterScreenshot` | `Save`, `Copy`, `CopyAndSave` | `CopyAndSave` |
| `AfterVideo` | `Save`, `Copy`, `CopyAndSave` | `Save` |
| `ScreenshotFolder`, `VideoFolder` | paths | `Pictures\Snipper`, `Videos\Snipper` |

A file that can't be read is ignored and the defaults are used. The toolbar's last choices (picture or video, shape, duration) are kept in memory until Snipper exits; video goes back to picture at the next opening unless `KeepMode` is on.

## Registry

| Value | When |
|---|---|
| `HKCU\Software\Microsoft\Windows\CurrentVersion\Run\Snipper` | Only while **Start with Windows** is on, which it is after installing unless you untick it. Holds the exe's path. |
| `HKCU\Software\Microsoft\Windows\CurrentVersion\Uninstall\Snipper` | While installed. Name, version, publisher, size, and the paths of the program and uninstaller. |

A quiet install turns on **Start with Windows** only when it is told to. Nothing else is written, and nothing needs administrator rights.

## Network

| Request | When | What GitHub learns |
|---|---|---|
| `GET api.github.com/repos/Shashwat-Gupta57/Snipper/releases/latest` | At start, every 12 hours, and when you press *Check for updates* | Your IP address, and the word `Snipper` as the client name |
| `GET github.com/Shashwat-Gupta57/Snipper/releases/download/...` | Only when you choose to update. GitHub redirects this to its own file servers. | The same |

There is currently no setting to turn off the update check. A firewall can block it; Snipper works without it.

### The website

[snip.talken.in](https://snip.talken.in/) sets no cookies, stores nothing in the browser, has no analytics and loads nothing from other servers; the font is part of it. It is hosted by GitHub Pages and reached through Cloudflare, so Cloudflare sees visitors' IP addresses, and GitHub may. Cloudflare adds a script of its own analytics to the page; the page's content security policy keeps it from running. A snip taken on it is a picture of the page itself, made in the browser and never sent. What is typed into the search of the docs isn't sent either. **Copy** writes it to the clipboard, **Save** downloads it.

## Memory

| What | Size | Source |
|---|---|---|
| At rest after starting, never used | 25 MB private (21 MB in 2.0.0) | Measured, 2.2.0, 1920×1200 |
| While being used, after 4, 8 and 12 openings in a row | 57, 71 and 77 MB private (110–114 MB in 2.0.0) | Measured, 2.2.0. Not followed further. |
| At rest, 45 s after the last use | 44 MB private (48 MB in 2.0.0) | Measured, 2.2.0 |
| With the editor open on a full-screen picture | 108–119 MB private | Measured, 2.2.0, with a testing tool attached |
| With the video editor playing a 1920×1200 H.265 video | 278–280 MB working set | Measured, 2.4.0, in a test program. After closing it was not measured. |
| 45 s after editing and recording | 126 MB private, with a testing tool attached, on an earlier 2.2.0 build | Measured. Such tools keep closed windows alive; without one it was not measured after a recording. |
| The same before 2.0.0 | 160 MB at rest, about 300 MB after use | Measured |
| Test program while recording 1920×1200 at 60 fps for 20 s | 231–423 MB at 5 s, depending on the build; then +28 MB at most, with no steady growth | Measured, several runs. Includes drawing the test animation. |
| Frozen picture of each screen | width × height × 4 bytes: 9.2 MB at 1920×1200, 33 MB at 4K | Calculated |
| Video frames waiting for the encoder | up to *fps ÷ 4* (at least 8) × width × height × 1.5 bytes, plus those being encoded: 52 MB at 1920×1200 60 fps, 187 MB at 4K 60 fps. GPU memory. | Calculated |
| Frames held for Windows capture | 3 × width × height × 4 bytes of GPU memory while capturing | Calculated |
| Sound buffer | 1.9 MB (10 s) while recording with sound | Calculated |

Most of the working set is the program file itself, which Windows can drop from memory at any time. What was saved in 2.0.0: the exe is no longer compressed (a compressed one is unpacked into memory), the interface is drawn by the processor so that no graphics driver is loaded for it, and the GPU device is released 30 s after the last capture.

Video frames go to the encoder, then to disk. A recording's length does not increase memory use in the 20 s tests; longer recordings have not been measured.

## Disk use while recording

Target bit rate is `width × height × fps ÷ d` bits per second, where *d* is 8 for High, 14 for Medium and 24 for Low. H.265 uses 60% of that. The minimum before that 60% is 4, 2.3 and 1.3 Mbit/s. Sound adds 192 kbit/s.

At 1920×1200, 60 fps, H.264, High that is 17 Mbit/s, or up to about 130 MB per minute. Still pictures come out much smaller.

## Removing Snipper

Uninstall it in Windows Settings, Apps, Installed apps. Captures and settings are kept; see [Installing](INSTALLING.md#uninstalling) for the full list. To remove the settings too, delete `%APPDATA%\Snipper`.
