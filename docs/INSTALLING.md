# Installing and uninstalling

## Installing

There is no separate installer: `Snipper.exe` installs itself. The first time it runs, it asks for a shortcut, whether to start with Windows (ticked) and whether to add a desktop shortcut (not ticked). **Install** then:

1. copies itself to `%LOCALAPPDATA%\Programs\Snipper\Snipper.exe`
2. writes `unins.exe` beside it
3. adds the Start menu entry, and **Start with Windows** and the desktop shortcut if chosen
4. adds Snipper to Windows Settings, Apps, Installed apps
5. starts the installed copy and closes

It installs for the current Windows user and never needs an administrator. The downloaded file can be deleted afterwards.

| You run a downloaded Snipper.exe when | What happens |
|---|---|
| Nothing is installed | It offers to install |
| You press Cancel on a first start | Nothing is written; it asks again next time |
| You press Cancel but Snipper was used before | It runs from where it is until it quits, and offers again next time |
| The same or a newer version is installed | The installed copy opens |
| An older version is installed | It is replaced. Settings and **Start with Windows** stay as they are, and deleted shortcuts stay deleted. |
| Another copy is running | It is asked to quit, saving any recording. Versions before 1.3 can't be asked, so you are told to quit it. |
| Installing fails | The reason is shown and it runs from where it is |

Updates replace the installed copy in place, and the version in Installed apps follows.

## From another program's setup

```
Snipper.exe --quiet-install [--desktop] [--autostart]
```

Shows nothing at all, also when it fails, and ends when everything is finished.

| Installed already | What happens |
|---|---|
| Nothing | It installs, with the Start menu entry. The desktop shortcut only with `--desktop`, **Start with Windows** only with `--autostart`. Snipper is not started. |
| An older version | It is replaced. Settings, shortcut, links and **Start with Windows** stay as they are, and both options are ignored. A running Snipper is asked to quit, saving any recording, and the new one is started in the background. |
| The same or a newer version | Nothing |

| Exit code | Meaning |
|---|---|
| 0 | Installed, updated, or already there in this version or a newer one |
| 1 | Failed. A first install that fails halfway is taken back; a failed replacement leaves or puts back the old version. |
| 2 | The running Snipper didn't close in time, so nothing was replaced. It was asked to quit, so it may still close later, for example once a recording is saved, and is not started again. |

With 1 and 2, one line with the reason goes to standard error, in UTF-8.

It waits up to 60 seconds for a running Snipper, and up to 5 seconds each for the old and the new file if they are in use, plus the time to copy 188 MB: **about 70 seconds and the copying** at most. Ending it earlier by force can leave a half-replaced exe; the previous one is then beside it as `Snipper.exe.old`.

The first time Snipper is opened afterwards, it asks for a shortcut. Until then it only waits in the notification area if it starts with Windows.

For the program that calls it:

- Run it as the user it is for, not as administrator: it installs for whoever runs it, and starts Snipper with the same rights.
- Keep the file name `Snipper.exe`. The libraries .NET unpacks go to a temporary folder of that name, which uninstalling removes.
- It is there from version 2.5.0 on. Older versions ignore the argument and start normally, with their windows.
- Snipper is not signed. Check its SHA-256 against the one GitHub lists for the release.

## Uninstalling

Use Windows Settings, Apps, Installed apps, or run `unins.exe`. `unins.exe /quiet` asks nothing and returns 0 when done, or 2 when it can't.

| Removed | Kept |
|---|---|
| `Snipper.exe`, `unins.exe`, and their folder if nothing else is in it | Screenshots and recordings, wherever they are |
| Start menu and desktop shortcuts that open this copy | Settings and shortcut choice, in `%APPDATA%\Snipper` |
| **Start with Windows**, if it starts this copy | Copied videos in `%TEMP%\Snipper` |
| Installed apps entry | Anything else in the program folder |
| Downloaded updates, and libraries in `%TEMP%\.net\Snipper` | |

Installing again later finds the settings. To remove them too, delete `%APPDATA%\Snipper`.

How it stays safe:

- It asks Snipper to quit and waits up to a minute. It never ends it by force, so a recording is saved.
- It works only from the folder Snipper installs to.
- It deletes files by name. Only the update folder and the unpacked libraries are deleted as whole folders.
- It is a separate small program that needs only the .NET Framework in Windows, so it works when `Snipper.exe` is damaged.

## For developers

Debug builds never install, register or write an uninstaller. The code is in [Installer.cs](../Snipper.App/Installer.cs) and [Snipper.Unins](../Snipper.Unins/Program.cs).
