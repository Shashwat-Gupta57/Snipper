# Testing

What was tested, what failed, and what never was. Dates are 30 November 2026 unless stated.

**Test PC:** one Windows 11 laptop (build 26200), one 1920×1200 165 Hz screen at 125% scale, Intel and NVIDIA graphics, Realtek sound, power-saving mode. Results on other hardware are unknown.

## Running the tests

```
dotnet build
Snipper.Tests\bin\Debug\net10.0-windows10.0.26100.0\Snipper.Tests.exe [output folder] [part of a test name]
```

Needs ffmpeg and ffprobe on the PATH. **The tests open windows, record your whole screen and everything it plays, and play quiet sounds.** The recordings stay in the output folder (default `%TEMP%\snipper-tests`) until you delete them. Leave the PC alone meanwhile: minimizing a test window or playing other sound makes some tests fail.

## Current state of the automated tests

| Test | Checks | Last result |
|---|---|---|
| shortcut: text round-trips | Parsing, bad input refused | Pass |
| update: only newer, checkable releases | Version order, checksum required, our repository only | Pass |
| screenshot: screen, area, covered window | Exact size and exact colour | Pass |
| video: screen, 5 s | Size, length, frame rate, motion | Pass |
| video: area with odd size | 801×301 becomes 800×300, colour | Pass |
| video: window covered by another | Window content only, 60 fps | Pass |
| video: still picture keeps 60 fps | Frame rate when nothing changes | Pass |
| video: resized and then minimized | File stays valid, black bars | Pass |
| video: window closed, stop button | Ends early, playable | Pass |
| video: tiny area | 15×15 is enlarged to 160×160 | Pass |
| **video: memory stays flat over 20 s** | Memory, and at least 54 distinct frames a second | **Failed last time**, see below |
| **options: 30 fps, 120 fps, H.265** | Codec, frame rate, colour, drops | **30 fps did not finish last time**; 120 fps and H.265 pass |
| options: lower quality makes smaller files | File size | Pass |
| **sound: beep is recorded at the right moment** | Position in the file | **Passed 1 of the last 3 runs**, see below |
| sound: no gaps, repeats or clicks | Compared with an independent copy of the sound | Pass, 7 of 7 runs since the fix |
| error: failed recording leaves no empty file | Clean-up | Pass |

"Last result" is the most recent run of that test. The whole list last passed together, 3 times in a row, before the sound fix in 1.1.1. The tests have not been rerun as a whole on 1.2.0, nor on 1.3.0. The recording code has not changed since 1.1.1. The shortcut and update tests pass on 1.3.0.

## Measured results

| Measurement | Result |
|---|---|
| 1920×1200, 60 fps, 20 s | 1200 frames, 0 dropped in most runs, at most 2 |
| Distinct frames on a moving picture | 56.8–60 per second in complete runs. Exceptions below. |
| 120 fps, 4 s | 480 frames, 0–1 dropped |
| Colour, screenshot | Exact |
| Colour, video | Within 2 of 255 |
| Processor use | About 20–25% of one core, including drawing the test animation |
| Click to first recorded frame | About 0.6 s (one early build) |
| Capture screen ready after starting the exe | Not measured on its own; the first-start window took 1.2–1.9 s |
| Update, click to new version running | About 2 s, from a local server |

### Sound continuity

Recorded sound compared with an independent copy in 0.1 s blocks.

| | Before the 1.1.1 fix | After |
|---|---|---|
| Position wanders by | 13 samples | 0 samples |
| Worst match (1 is identical) | 0.616 | 0.996 |
| Average match | 0.923 | 0.998–0.999 |

## Interface tests

Run with throwaway scripts that drove the real program; they are not in the repository. All passed in the end, but not all on the released build:

- All six capture modes, Stop, New, Esc, stray click
- First start, cancel, custom key, refused letter, key held by another app
- Priority over Win+Shift+S: 3 of 3 presses, after a restart, and stopping a recording
- Every settings choice is saved, loaded after a restart, and used
- Copy only, save, copy and save (screenshots: not with *Save* alone)
- Second copy, quiet start, damaged settings files, Exit while recording
- Running without .NET installed
- Install, upgrade and uninstall, on 1.3.0 code: see below
- Update: one click, tray item, damaged download refused, unwritable folder, Quit. Run on 1.2.0 code with a local server in place of GitHub. On 1.3.0, an installed copy updating itself and a 1.2.0 copy moving to an installed 1.3.0 were run the same way.

The published 1.2.0 exe was downloaded and its checksum matches GitHub's. It was **not** started as part of testing.

### Installing and uninstalling (1.3.0)

| Case | Result |
|---|---|
| First install with desktop shortcut: files, links, installed apps entry, shortcut key | Pass |
| The same download again opens the installed copy | Pass |
| Newer download replaces the installed version; a deleted desktop link stays deleted | Pass |
| Older download leaves the newer version alone | Pass |
| Uninstall during a recording: recording saved, program gone, settings and captures kept | Pass |
| Reinstall finds the settings; Cancel runs without installing | Pass |
| No desktop shortcut unless chosen; a desktop link of the same name to another program survives | Pass |
| Uninstaller refuses to run from another folder; answering No removes nothing | Pass |
| Uninstall with a damaged Snipper.exe | Pass |
| A 1.2.0 copy is running: the user is told to quit it, nothing is changed | Pass |

Run on a separate copy with its own name and folders. **Not tested:** starting the uninstaller from Windows Settings itself, install failures (full disk, blocked folder), other Windows accounts, and the published 1.3.0 exe.

## Failures
### Still open

| Failure | What is known |
|---|---|
| Distinct frames fell to about 24 per second in the 20 s test, twice | In the second run Windows delivered only 655 frames in 20 s, and test windows were reported minimized nearby. Probably not the recorder. **Not proven.** |
| One early 20 s run had 46 distinct frames per second | 20–35 a second for the first eight seconds, then normal. Never explained. |
| Beep test fails while other sound plays | Its detector picks up other sound. The beep's place in the file is steady (2.19–2.21 s). |
| Test windows minimized during runs | 4 tests stopped this way. Who or what minimized them is unknown. |

### Resolved

| Failure | Cause |
|---|---|
| Area selection did nothing, or was too small; recording started late; wrong colours; broken sound | App bugs, fixed. See [Issues](ISSUES.md). |
| Crash in the 120 fps and H.265 tests | Most likely a minimized test window: minimizing on purpose gives the same error. The test now says so. |
| Sound 0.4 s late | Windows was slow to start playing the test beep. The test now compares with Windows' own timestamp. |
| Area video "had no motion" | The test recorded a part of the window that does not move |
| Interface tests stopped repeatedly | They stop when they see mouse or keyboard input |

### Mistakes made while testing

- An interface test typed keys into another open window. Later tests send keys only to Snipper.
- Clean-up closed a copy of Snipper that was in use and deleted its saved shortcut. Later tests use a separate copy with its own name, settings and folders.
- The early sound test checked only *when* sound was recorded, so it passed while the sound was broken. The continuity test was written to fail on that bug first.

## Never tested

Multiple screens, HDR, other scale settings than 125%, touch and pen, games, protected video, screens wider than 4096 px, recordings longer than 20 s, the folder picker, the priority mode beside an administrator app, sound devices changed while recording, sleep while recording, other PCs, and an update downloaded from GitHub itself by the program.
