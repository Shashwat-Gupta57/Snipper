# Issues

## Known problems and limits

| # | Problem | Why | Workaround |
|---|---|---|---|
| 1 | A recording is lost if Snipper is killed, or the PC shuts down, while recording | A plain MP4 is completed only at the end | Stop first. Exit and Quit do it for you. |
| 2 | A minimized window records as a frozen picture | Windows stops drawing it | Leave it open; it may be covered |
| 3 | An area can't span two screens | One capture per screen | Record a screen |
| 4 | Areas and windows under 160 px get black bars in video | Hardware encoders refuse very small frames | |
| 5 | Video larger than 4096 px is scaled down | Hardware encoder limit | |
| 6 | Priority doesn't work while an administrator app is in front | Windows shields such apps from keyboard hooks | Tray icon |
| 7 | With priority on Win+Shift+S, pressing those keys yourself also opens Snipper | The laptop's F6 key sends the same keys | Choose another shortcut |
| 8 | F6 can't be taken over if laptop software opens Snipping Tool without sending a key | There is nothing to intercept. Snipper says so if it notices. | Fn+F6, or another shortcut |
| 9 | Sound is everything the PC plays, even when recording one window | Not built | Turn sound off |
| 10 | No microphone | Not built | |
| 11 | Sound may jump by about 50 ms now and then in long recordings | Sound cards drift from the system clock, and the correction is a jump. Expected from the design, not observed. | |
| 12 | The update check can't be turned off | Not built | Block it in a firewall |
| 13 | The exe is not signed, so Windows may warn, and updates are trusted through GitHub alone | No certificate. The checksum protects against damaged downloads, not against someone who controls the repository. | |
| 14 | Folders from old versions stay in `%TEMP%\.net\Snipper` | .NET unpacks libraries there | Delete them |
| 15 | A copy that was not installed breaks **Start with Windows** when moved | It holds its path | Install it |
| 16 | A copy run without installing offers to install at every start | By design | Install it |
| 17 | Occasional drop in distinct frames in tests | Unexplained, see [Testing](TESTING.md#still-open) | |
| 18 | The release build reports two warnings | Old Node.js in two GitHub actions, and a Windows API check the code makes in a way the analyser doesn't recognise | |
| 19 | While uninstalling, a Snipper running from another place is not closed | Only the installed copy is asked to quit | Quit it yourself |
| 20 | The exe is 176 MB | Not compressed, to use less memory | |
| 21 | The first opening after starting takes about 0.6 s, and 0.2 s after a rest | Code and graphics driver are loaded then | |

## Solved limits

| Limit | Solved in |
|---|---|
| Not listed in Windows' installed apps, removed by hand | 1.3.0 |
| Start menu entry broke if the exe was moved | 1.3.0 |

## Fixed

| Bug | Cause | Fixed in | Found by |
|---|---|---|---|
| About 300 MB of memory after use | Compressed exe, a full graphics driver for the toolbar, a new GPU device for every capture | 2.0.0 | A user |
| The result bar stayed open after clicking Stop | It kept the keyboard focus and waited for it to leave | 2.0.0 | Test |
| The recording bar appeared late | Preparing the recorder blocked the interface | 2.0.0 | Test |
| Sound had gaps, weak bass and unclear voices | Windows sends empty packets with timestamp 0 between real ones. Each was taken for a time jump, so every 10 ms piece was placed by its jittery timestamp. | 1.1.1 | A user |
| Area selection did nothing | Releasing the mouse raises another mouse move, which cleared the selection | before 1.0 | Test |
| Area came out too small | The cursor was asked for its position instead of using the mouse event's own | before 1.0 | Test |
| Recording started 1.3 s late | Closing the last visible window made WPF rebuild its graphics device | before 1.0 | Test |
| Colours shifted in video | Untagged colour matrix that depended on frame size | before 1.0 | Test |
| Stopping at once could leave an unplayable file | No frame had been written yet. Found by reading the code; the fix was tested. | before 1.0 | Review |

## Report a problem

Open an [issue](https://github.com/Shashwat-Gupta57/Snipper/issues) with the version (Settings, About), what you recorded, and what happened. Check a recording for anything private before attaching it: issues are public.
