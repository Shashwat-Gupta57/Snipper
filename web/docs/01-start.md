# Getting started

Snipper takes screenshots and records your screen on Windows 11. You press one key, choose what to capture, and it is done. It is free, open source and needs no account.

## What you need

- A PC with **64-bit Windows 11**. Windows 10, macOS, Linux and phones are not supported.
- About 190 MB of disk space.
- No administrator rights.

## Install it

1. Download [Snipper.exe](https://github.com/Shashwat-Gupta57/Snipper/releases/latest/download/Snipper.exe). This link always gives the newest version.
2. Open the file. If Windows shows a blue warning, see [Windows warns about the file](#windows-warns-about-the-file).
3. Choose the shortcut that opens Snipper: **F6**, **Alt+Shift+S** or **Custom**.
4. Leave **Start with Windows** ticked if you want Snipper ready after every restart. Tick **Add a desktop shortcut** if you want one.
5. Press **Install**.

Snipper now waits in the notification area, next to the clock. You can delete the downloaded file.

## Windows warns about the file

The file has no paid code-signing certificate, so Windows may say that it protected your PC. If you downloaded it from the link above, choose **More info**, then **Run anyway**. On a PC with Smart App Control turned on, Windows may refuse without offering that choice.

To check the file yourself, compare its SHA-256 with the one GitHub shows on the [release page](https://github.com/Shashwat-Gupta57/Snipper/releases/latest). In PowerShell:

```
Get-FileHash .\Snipper.exe
```

## Take your first screenshot

1. Press your shortcut. The screen dims and the toolbar drops in.
2. Drag over the part you want, and let go.
3. The picture is now on your clipboard and saved in `Pictures\Snipper`. Paste it anywhere with <kbd>Ctrl</kbd>+<kbd>V</kbd>.

## Record your first video

1. Press your shortcut and click the video camera in the toolbar.
2. Drag over an area. Recording starts when you let go.
3. Press your shortcut again, or click **Stop**. The video is saved in `Videos\Snipper`.
