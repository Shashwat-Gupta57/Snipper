# Snipper

Screenshots and screen recording for Windows 11, in one exe. Pick an area, a window or a whole screen, then take a picture or record it at up to 120 fps. Frames stay on the GPU from capture to encoder.

**[snip.talken.in](https://snip.talken.in/)**, where you can try a snip and the video editor.

**[Download Snipper.exe](https://github.com/Shashwat-Gupta57/Snipper/releases/latest)**. Run it and it installs itself for you, without administrator rights. The exe is not code-signed, so Windows may warn you the first time.

## What it does

- **Screenshots and video** of an area, a window (even one covered by others) or a whole screen
- **Recording** until stopped, or for 5, 10, 15, 30 or 60 seconds
- **Video settings:** 30, 60 or 120 fps, H.264 or H.265, three quality levels, computer sound on or off, mouse pointer on or off
- **After a capture:** save, copy, or copy and save
- **Edit screenshots:** crop, draw, highlight, arrows, boxes, text and blur; or inspect them at full size
- **Edit recordings:** shorten, cut parts out, remove the sound, change the speed
- **A global shortcut:** F6, Alt+Shift+S or your own. Snipper checks what the key already does on your computer and asks before taking it over.
- **Opens with screenshot,** or with whichever of screenshot and video was last used
- **Position:** it appears from the top, bottom, left or right edge of the screen
- **One-click updates** from this repository's releases
- **Quiet install** for the setup of other programs, see [Installing](docs/INSTALLING.md#from-another-programs-setup)

## Requirements

64-bit Windows 11. Automated checks have only run on one PC with one screen; see [test results](docs/TESTING.md).

## Documentation

| Document | What is in it |
|---|---|
| [How to use it](https://snip.talken.in/docs.html) | Every button, setting and shortcut, and what to do when something doesn't work |
| [Installing](docs/INSTALLING.md) | What installing and uninstalling do |
| [Privacy and data](docs/PRIVACY-AND-DATA.md) | Every file, registry value, network request, key press and clipboard use; memory and disk use |
| [Architecture](docs/ARCHITECTURE.md) | How it works, and an index of every file in the code |
| [Testing](docs/TESTING.md) | What is tested, every result including failures, and what has never been tested |
| [Issues](docs/ISSUES.md) | Known problems and limits, and every bug found so far with its cause |
| [Releasing](docs/RELEASING.md) | How versions are built, published and installed by the updater, and how the website is published |
| [Changelog](CHANGELOG.md) | What changed in each version |

## Build it yourself

Needs the [.NET 10 SDK](https://dotnet.microsoft.com/download).

```
dotnet publish Snipper.App -c Release -o dist
```

This makes `dist\Snipper.exe`. The first build downloads the packages, including the .NET Framework reference assemblies for the uninstaller. To run the tests, read the warnings in [Testing](docs/TESTING.md) first: they open windows, record your screen and play quiet sounds.

## Licence

[GPL-3.0](LICENSE). You may use, study, share and change Snipper; if you share a changed version, it must stay under the same licence. It comes without any warranty. Components by others are listed in [third-party notices](THIRD-PARTY-NOTICES.md).
