# How it works

For the curious and for developers. The full version is [Architecture](https://github.com/Shashwat-Gupta57/Snipper/blob/main/docs/ARCHITECTURE.md) in the repository.

## What it is built with

| Part | Technology |
|---|---|
| Language and platform | C# on .NET 10 |
| Interface | WPF, with its own controls and animations |
| Capturing the screen | Windows.Graphics.Capture, and GDI for the frozen picture |
| Working on video | Direct3D 11 video processor, through Vortice.Direct3D11 |
| Encoding | Windows' own MediaTranscoder, with the graphics card's encoder |
| Sound | WASAPI loopback, through NAudio.Wasapi |
| Uninstaller | A small .NET Framework program carried inside the exe |

There is no Electron, no browser and no FFmpeg inside. Everything is one exe.

## The four projects

- **Snipper.Core** captures and records. It has no interface and can be used from other code.
- **Snipper.App** is the program you see.
- **Snipper.Unins** is the uninstaller.
- **Snipper.Tests** records real windows and checks the files.

## From the screen to the file

1. Windows hands over a picture on the graphics card whenever something changes.
2. A precise timer takes the newest one 30, 60 or 120 times a second. If the PC falls behind, pictures are skipped and the others keep their correct times.
3. The graphics card crops, scales and converts the colours in one step.
4. Its encoder turns that into H.264 or H.265.
5. Sound is placed on the same clock and stored as AAC. Together they become an MP4 file.

The pictures never leave the graphics card on the way to the encoder. That is why recording takes little work from the processor.

## The island

The black bar comes in over its edge as a small capsule and springs open. Every movement is a damped spring with a duration and a bounce. Nothing waits for an animation, so you can click from the first moment, and all of them are off when Windows' animation effects are off.

## Measured

All numbers are from one laptop with a 1920×1200 screen; other PCs differ.

| What | Result |
|---|---|
| Shortcut to the capture screen | 150 ms the first time, then 47–112 ms |
| Memory at rest | 25 MB after starting, 44 MB after use |
| 20 seconds at 60 fps | 1200 pictures, 0 to 2 dropped |
| Processor while recording | 20–25% of one core, with the test animation |

Every test and its result, failures included, is in [Testing](https://github.com/Shashwat-Gupta57/Snipper/blob/main/docs/TESTING.md).

## Why is the file so large?

It is about 190 MB because it carries .NET with it, so you don't have to install anything, and because it isn't compressed. A compressed file would have to be unpacked into memory, about 80 MB more all the time.

## Build it yourself

You need Git and the [.NET 10 SDK](https://dotnet.microsoft.com/download).

```
git clone https://github.com/Shashwat-Gupta57/Snipper
cd Snipper
dotnet publish Snipper.App -c Release -o dist
```

This makes `dist\Snipper.exe`.

## Take part

Snipper is under the [GPL-3.0](https://github.com/Shashwat-Gupta57/Snipper/blob/main/LICENSE): you may use, study, share and change it, and a changed version that you share stays under the same licence. Ideas and problems go to [issues](https://github.com/Shashwat-Gupta57/Snipper/issues), changes to pull requests. The [code index](https://github.com/Shashwat-Gupta57/Snipper/blob/main/docs/ARCHITECTURE.md#code-index) says what is in each file.
