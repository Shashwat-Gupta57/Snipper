# Updating and removing

## Update

Snipper looks for a new version when it starts and every 12 hours. When there is one, a notification appears, and one click on it updates. You can also use **Settings > About** or right-click the icon.

It waits for a recording to finish, downloads the file, compares its checksum with the one GitHub lists, replaces itself and starts again. Settings, shortcut and captures stay.

## Uninstall

Open Windows Settings, **Apps > Installed apps**, find Snipper and choose **Uninstall**.

| Removed | Kept |
|---|---|
| The program and its folder | Your screenshots and recordings |
| Start menu and desktop shortcuts | Your settings, in `%APPDATA%\Snipper` |
| Start with Windows | Videos that were only copied, in `%TEMP%\Snipper` |
| Downloaded updates and temporary libraries | |

To remove the settings as well, delete `%APPDATA%\Snipper`.

## Go back to an older version

Uninstall Snipper, then download the version you want from the [releases](https://github.com/Shashwat-Gupta57/Snipper/releases). It will offer the newer one again.

## Where Snipper keeps things

| What | Where |
|---|---|
| Screenshots | `Pictures\Snipper` |
| Recordings and edited videos | `Videos\Snipper` |
| The program | `%LOCALAPPDATA%\Programs\Snipper` |
| Settings and shortcut | `%APPDATA%\Snipper` |
| Videos that were only copied | `%TEMP%\Snipper`, deleted after a day |

## Install it from a script or another program

From version 2.5.0 on, Snipper can install without showing anything:

```
Snipper.exe --quiet-install [--desktop] [--autostart]
```

`--desktop` adds a desktop shortcut, `--autostart` turns on Start with Windows. Both count only for a first installation; an update keeps what is there. Run it as the normal user, not as administrator, and keep the file name.

| Exit code | Meaning |
|---|---|
| 0 | Installed, updated, or the same or a newer version was already there |
| 1 | Failed. The reason is on standard error. |
| 2 | A running Snipper didn't close in time, so nothing was replaced |

It can take a bit over a minute if a running Snipper has to finish something, so don't end it early. To uninstall without questions, run `unins.exe /quiet` in the program folder. More in [Installing](https://github.com/Shashwat-Gupta57/Snipper/blob/main/docs/INSTALLING.md).
