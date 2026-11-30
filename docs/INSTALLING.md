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
