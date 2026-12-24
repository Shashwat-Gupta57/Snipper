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
| editor: marks, crop, blur, undo | Untouched pixels stay exact, blur leaves no detail up to its edges, undo and redo | Pass |
| cuts: split, remove, restore, trim, undo | What is kept of a video, its limits, undo | Pass (2.4.0) |
| video editor: cutting, speed and sound | An exported file at 1×, 2× and 0.5×, H.264 and H.265: number of pictures, every cut on its exact picture, sound as long as the video and at its pitch within 25 Hz; no sound; stopping leaves no file | Pass (2.4.0) |
| quiet install: what to do | Install, replace, nothing or fail, for each state | Pass (2.5.0) |
| motion: springs | Start at 0, settle at 1, overshoot only with bounce | Pass |
| screenshot: screen, area, covered window | Exact size and exact colour | Pass |
| video: screen, 5 s | Size, length, frame rate, motion | Pass |
| video: area with odd size | 801×301 becomes 800×300, colour | Pass |
| video: window covered by another | Window content only, 60 fps | Pass |
| video: still picture keeps 60 fps | Frame rate when nothing changes | Pass |
| video: resized and then minimized | File stays valid, black bars | Pass |
| video: window closed, stop button | Ends early, playable | Pass |
| video: tiny area | 15×15 is enlarged to 160×160 | Pass |
| video: memory stays flat over 20 s | Memory, and at least 54 distinct frames a second | Pass |
| options: 30 fps, 120 fps, H.265 | Codec, frame rate, colour, drops | Pass |
| options: lower quality makes smaller files | File size | Pass |
| sound: beep is recorded at the right moment | Position in the file | Pass, 3 of 3 runs with nothing else playing |
| sound: no gaps, repeats or clicks | Compared with an independent copy of the sound | Pass in every run since the fix |
| error: failed recording leaves no empty file | Clean-up | Pass |

The whole list passed together on the code of 2.0.0, with the PC left alone. Two runs on slightly earlier 2.0.0 code each had one failure, see below.

## Measured results

| Measurement | Result |
|---|---|
| 1920×1200, 60 fps, 20 s | 1200 frames, 0 dropped in most runs, at most 2 |
| Distinct frames on a moving picture | 56.8–60 per second in complete runs. Exceptions below. |
| 120 fps, 4 s | 480 frames, 0–1 dropped |
| Colour, screenshot | Exact |
| Colour, video | Within 2 of 255 |
| Capture screen, shortcut handled to first frame (2.2.0) | first 150 ms; repeated 47–112 ms; after 35 s with memory trimmed 54 ms |
| The same before 2.2.0 | first 4.7 s in that run (graphics driver 3.6 s), repeated 169–203 ms, after 35 s 290 ms |
| Steps of the toolbar opening and leaving (2.2.0) | 6.0 ms on average, 7–9 ms at worst |
| The same before 2.2.0 | opening 9–10 ms, at worst 24–42; leaving 17–22 ms, at worst 22–31 |
| Exporting 10 s of 1920×1200 at 60 fps (2.4.0) | 128–383 pictures a second in eight runs on battery, so 2–6 times as fast as it plays. The very first export took 15.4 s, 39 a second; not explained. |
| Video editor usable after clicking Edit (2.4.0) | 0.24 s for a 3 s recording just made; 1.7–2.0 s in a freshly started test program |
| Video preview (2.4.0) | 58 screen updates a second on a 60 Hz screen, on battery |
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

### Motion and memory (2.0.0)

Filmed from the screen about 80 times a second, in a separate copy.

| Case | Result |
|---|---|
| Toolbar, recording bar and results drop, open and leave without jumps | Pass |
| Screenshot to video and back, and twelve quick changes in a row | Pass, continues from the current width |
| Recording bar glides into the result, also when stopped at once | Pass |
| Result closes itself after 8 s, also after clicking Stop | Pass |
| Animations off: everything appears at once | Pass, forced in a test build rather than by the Windows setting |
| Opening 40 times with a testing tool attached | Memory up to 565 MB. The tool keeps closed windows alive; without it memory stays flat. |
| Steps while opening, drawn by the processor and by the GPU | about 15 ms and 13 ms on average, at 1920×1200 |

The faster icons of 2.0.1 were filmed the same way, in both modes: nothing is cut off. Only the spring test was rerun.

Positions (2.1.0): on each of the four edges, opening, both modes, rapid switching, leaving, the recording bar, its result and leaving again were run and looked at. An unknown position in the settings file falls back to all defaults. Only the motion, update, shortcut and screenshot tests were rerun. **Not tested:** a taskbar that is always visible or on another edge, screens too low for the vertical toolbar (about 660 units), several screens.

2.1.0: every choice and switch in the new settings is saved, back returns to the toolbar or just closes, the check box and both windows were looked at. **Not tested:** dragging the windows by their top, and screens too low for the settings window, where it scrolls.

The install and uninstall cases were repeated on 2.1.1 code and passed, with three more: **Start with Windows** is ticked by default and starts the installed copy; an upgrade keeps it off when it was switched off; unticked, nothing is added. Uninstalling removes it. An actual sign-in to Windows was not tried. **Not tested:** the motion on 4K screens or slow processors, where drawing by the processor costs more.

### Editor, viewer and focus (2.2.0)

Run on the program's own windows from a test program, and once from start to end on a separate copy.

| Case | Result |
|---|---|
| Result grows into the editor; every tool; crop by corner, side, moving, redrawing, stray click; undo | Pass |
| Cancel with edits asks first; a failed save keeps the editor and says why | Pass |
| Enlarged result: longer side 400 for wide, tall and tiny pictures; shrinks back to the same size | Pass |
| Viewer: zoom, back, turning into the editor, saving from there | Pass |
| The GDI picture is identical to Windows capture | Pass, on a still test picture |
| Esc without the keyboard; another app in front closes the capture screen; same for settings | Pass, on the final code. Two earlier runs failed: the capture screen had not been given the keyboard, which is fixed, and the test had failed to move the focus. |
| Small picture in recording results, taken from the recording | Pass |

Memory and speed are above. Other automated tests rerun: motion, shortcut, update, screenshot. **Not tested:** real mouse, pen or keyboard in the editor, on battery, an idle of 10 minutes, several screens, games in full screen with the GDI picture, the viewer's Open and Show in folder, the priority shortcut with the new focus handling, and the recording and sound tests.

### Opening with screenshot (2.3.0)

Checked on 19 December 2026 by calling the opening code from a test program, without showing the capture screen: after video it goes back to screenshot, with **Last used** it stays on video, and coming back from settings keeps video. The new settings row was looked at in a drawn picture. **Not tested:** the same by hand with the shortcut and after a real recording. The automated tests were not rerun.

### Video editor (2.4.0)

Checked on 19 December 2026 on battery, by a test program working the real window, with a 10 s test video of 1920×1200 in H.265.

| Case | Result |
|---|---|
| Splitting twice and removing the middle; playing over the removed part | Pass |
| Dragging an end; the preview shows the new first picture | Pass |
| Speed, exporting, closing, length of the result | Pass |
| From recording an area to **Edit**, export and the new result; the original is kept | Pass, in H.265, with the program's own code but without its start |
| How it looks: whole, with a removed part, while exporting | Looked at in drawn pictures |

**Not tested:** a real mouse and keyboard, dragging the playhead fast, listening to the preview or to speech at another speed, long recordings, 30 and 120 fps, videos without sound in the window, other screen edges, several screens, a PC without an H.265 decoder, memory after closing. Of the other automated tests none was rerun, although the recorder's encoder settings moved to a shared function; one recording with them was made and opened.

### Quiet install (2.5.0)

Checked on 20 December 2026 with real installs of a separate copy, built from the same code under another name, with its own folder, registry entries, links, settings and signals, in versions 9.0.0 and 9.1.0. Its visible windows were looked for every 10 ms or so; notifications were not watched.

| Case | Result |
|---|---|
| First install without options, and with both | Pass, 0.4–0.5 s |
| The same version again, and an older one over a newer one | Pass, nothing changed |
| Older version replaced, running and not running; settings, shortcut, links and **Start with Windows** stay | Pass, 1.0 and 0.2 s |
| The caller's output is closed although Snipper keeps running | Pass |
| A running copy that doesn't react | Exit code 2 after 3.8 s, old version kept. Simulated by a signal without a program, so the full 60 s were not waited for. |
| A first install that fails at the Start menu link | Exit code 1, the reason, and taken back. An empty folder was left, which was changed afterwards and not run again. |
| `--background` without a shortcut waits without a window, and asks when opened; a normal first start asks | Pass |
| Uninstalling removes it all | Pass |
| Debug build | Exit code 1 and the reason |

**Not tested:** the released file itself, replacing a version before 2.5.0, a recording during the update, failing while replacing, a full disk, running as administrator, antivirus software, choosing a shortcut afterwards.

### Website

Checked on 24 December 2026 in headless Microsoft Edge on the test PC, at 1440×860 and 390×844. Repeated the same day after the site was redesigned, also at 1024×700 and 1920×1080.

| Case | Result |
|---|---|
| Nothing wider than the page, no cut-off headings, no script errors | Pass |
| Drawing speed | 164–167 pictures a second, the screen's limit |
| Snip by dragging and by keyboard, enlarge, Esc | Pass |
| Edge choice, F6 key, editing tools | Pass |
| Video editor: restore, trim, split, remove, 2× | Pass, lengths are right |
| Requests to other servers | None locally. On the domain, Cloudflare's added analytics script loaded; now blocked by the page. |
| Docs page: search with 16 questions, jumping to answers, nothing wider than a phone's screen | Pass. The order of answers was improved afterwards. |
| Reading as an AI | On 24 December 2026 Cloudflare answered GPTBot and ClaudeBot with 403. ChatGPT-User, Claude-User and PerplexityBot got the page. |
| Background lines near the pointer | Reported: lines kinked where they crossed the pointer's height, because the push changed direction there at once. Fixed, compared side by side. |
| Redesign: width | On phones the scissors made the page wider than the screen, and the navigation fell out of view. Fixed, passed at all four sizes. |
| Redesign: docs page | Reported: dark text on a dark ground, because the first page's section colour also applied to the chapters. Fixed before publishing. |
| Redesign: drawing speed | 164–167 pictures a second; 89 once at 1440×860, while three other browsers were tested at the same time |
| Reduced motion | Sections that came into view stayed undrawn; fixed and passed |

**Not tested:** Firefox, Safari, real phones, slow computers, screen readers, **Copy** and **Save** of a snip.

## Failures

### Still open

| Failure | What is known |
|---|---|
| Distinct frames fell to about 24 per second in the 20 s test, twice | In the second run Windows delivered only 655 frames in 20 s, and test windows were reported minimized nearby. Probably not the recorder. **Not proven.** |
| Area video had 29.7 distinct frames per second once (2.0.0 code, 57–59 in the other runs) | Not explained. How many frames Windows delivered was not noted. |
| Low quality was not clearly smaller than high once (800 against 1105 KB) | The picture hardly changed in that run. The limit in the test is probably too strict. |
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
- A check of the video editor started the program's real start-up code, which found the installed copy and asked it to open. It may have shown its capture screen once; it kept running. The check now uses a plain application.
- A leftover debug build from November was run instead of the new one. It didn't know `--quiet-install`, started normally and asked the Snipper in use to open. Nothing was changed.
- Memory was misread twice: first as having no problem, because it levelled off, and then memory that a testing tool kept alive was taken for a leak in Snipper.
- The early sound test checked only *when* sound was recorded, so it passed while the sound was broken. The continuity test was written to fail on that bug first.

## Never tested

Multiple screens, HDR, other scale settings than 125%, touch and pen, games, protected video, screens wider than 4096 px, recordings longer than 20 s, the folder picker, the priority mode beside an administrator app, sound devices changed while recording, sleep while recording, other PCs, and an update downloaded from GitHub itself by the program.
