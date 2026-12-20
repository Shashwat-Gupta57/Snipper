# Changelog

Only versions from 1.2.0 on are published as releases. Earlier ones were local builds.

## 2.5.0 (not released yet)

- `Snipper.exe --quiet-install` lets another program's setup install or update Snipper without showing anything, see [Installing](docs/INSTALLING.md#from-another-programs-setup)
- Started with Windows before a shortcut was ever chosen, Snipper waits in the notification area and asks for one when it is opened

## 2.4.0 (2026-12-19)

- Video editor: **Edit** on a recording's result opens it with a timeline of pictures and the sound's waveform
- Drag the ends to shorten it, or split it and remove a part from the middle. Removed parts stay visible and can be restored.
- Remove the sound, or change the speed from 0.5× to 4× with voices at their normal pitch
- Exporting saves a new video; the original stays

## 2.3.0 (2026-12-19)

- Snipper always opens with screenshot, also after recording. **Open with: Last used** in settings brings back the old way.

## 2.2.1 (not published)

- Updating shows a spinner and "Connecting…" the moment it is clicked, and again when settings are reopened meanwhile

## 2.2.0 (2026-12-01)

- Editor: **Edit** on a screenshot's result grows it into an editor with crop, draw, highlight, arrow, box, text, blur, undo and redo
- Results show a small picture of the capture. Clicking one enlarges it to 400 on its longer side.
- **Inspect**: a full-size viewer with zoom, copy, open, show in folder and edit
- Opens much faster after a pause, and at the first use
- Smoother opening and leaving: the screen's dimming is no longer redrawn on every step
- Results come in more slowly and softly
- Settings, the capture screen, enlarged results and the viewer close when another app comes to the front
- Fixed: Esc did nothing when the capture screen did not have the keyboard, for example after Alt+Tab
- Fixed: a result that was only copied never closed by itself
- Less memory in use. The exe is 188 MB.

## 2.1.1 (not published)

- **Start with Windows** can be chosen when installing, and is on unless you untick it

## 2.1.0 (2026-11-30)

- Position: Snipper can appear from the top, bottom, left or right edge. Left and right are vertical.
- Settings redesigned: grouped cards, sliding choices, switches, and coloured buttons that stand out from labels
- No more white title bar; a back button in settings
- Check boxes draw their tick instead of jumping
- Dark tooltips

## 2.0.1 (not published)

- Icons start appearing earlier, follow each other faster and settle sooner

## 2.0.0 (2026-11-30)

- New look and motion: an island that drops from the top, opens, changes width and leaves with spring animations; icons that pop in; a highlight that glides between windows
- Screenshot and recording results use the same island
- Much less memory: about 50 MB at rest instead of about 300 MB. The exe is larger, 176 MB.
- Faster repeated opening
- Fixed: the result bar stayed open after clicking Stop

## 1.3.0 (2026-11-30)

- Installs itself for the current user, with an optional desktop shortcut
- Uninstaller, also from Windows Settings. Captures and settings are kept.
- Newer downloads replace an installed older version
- Licensed under GPL-3.0

## 1.2.0 (2026-11-30)

- Update check, notification and one-click update
- Version and **Quit Snipper** in settings
- Release build on GitHub
- Documentation

## 1.1.1 (2026-11-30)

- Fixed broken sound: gaps, weak bass, unclear voices

## 1.1.0 (2026-11-30)

- Settings: frame rate, codec, quality, computer sound, mouse pointer, what happens after a capture, folders, Start with Windows
- Records computer sound (broken until 1.1.1)

## 1.0.0 (2026-11-30)

- Screenshots and recording of an area, a window or a screen
- Recording until stopped or for a set time
- Global shortcut with conflict check and priority, tray icon, Start menu entry
- Single exe that needs no .NET installed
