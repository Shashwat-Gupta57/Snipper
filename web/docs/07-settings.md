# Every setting

Open Snipper and click the gear, or right-click its icon in the notification area and choose **Settings**. Changes count at once; there is no Save button. <kbd>Esc</kbd> or a click outside closes the window.

## Appearance

### Position

The edge of the screen Snipper appears from: **Top**, **Bottom**, **Left** or **Right**. At first: Top.

## Video settings

### Frame rate

How many pictures a second are recorded: **30**, **60** or **120 fps**. More is smoother and makes larger files. At first: 60 fps.

### Codec

**H.264** plays almost everywhere. **H.265** makes smaller files, but some players and sites don't support it. At first: H.264.

### Quality

**Low**, **Medium** or **High**. Higher is sharper when much moves, and larger. At first: High.

### Computer sound

Records what the PC plays. At first: on.

### Mouse pointer in videos

Shows the pointer in recordings. At first: on.

### After recording

**Save** makes a file. **Copy** puts the video on the clipboard, so you can paste it into a chat or folder; that copy is deleted after a day. **Copy and save** does both. At first: Save.

### Save videos in

The folder for recordings. **Change** chooses another. At first: `Videos\Snipper`.

## Screenshot settings

### Mouse pointer in screenshots

Shows the pointer in pictures. Snipper opens a little slower after a pause when this is on. At first: off.

### After a screenshot

**Save**, **Copy**, or **Copy and save**. At first: Copy and save.

### Save screenshots in

The folder for pictures. **Change** chooses another. At first: `Pictures\Snipper`.

## General

### Open with

**Screenshot** always begins with screenshots. **Last used** continues with video if you recorded last. At first: Screenshot.

### Start with Windows

Starts Snipper in the notification area when you sign in, without showing anything. At first: on, unless you unticked it when installing.

### Shortcut

**Change** lets you choose **F6**, **Alt+Shift+S** or **Custom**. For a custom one, press the keys you want. It needs Ctrl, Alt or Win, unless it is a function key; otherwise that key would stop typing everywhere.

Snipper checks whether the combination is already in use and tells you by what. If it is, tick **Give Snipper priority** to take it over, or choose another.

F6 has to be pressed once, because some laptops turn it into another shortcut before Windows sees it.

### Give Snipper priority

Appears only when the shortcut belongs to something else, for example Windows' Snipping Tool. Snipper then answers it first. For this it uses a keyboard hook, which sees every key press on the PC; each one is only compared with your shortcut, and never stored or sent. It doesn't work while an app that runs as administrator is in front.

## About

Shows the version and the licence. **Check for updates** looks for a new version, and turns into **Update to** with its number when there is one. **Quit Snipper** ends it.

## Where the settings are kept

In `%APPDATA%\Snipper\settings.json`, and the shortcut in `shortcut.txt` beside it. Paste `%APPDATA%\Snipper` into the address bar of File Explorer to get there.

## Reset all settings

1. Quit Snipper.
2. Delete the folder `%APPDATA%\Snipper`.
3. Open Snipper again. It asks for a shortcut, and everything else is as in the beginning. Your captures are not touched.
