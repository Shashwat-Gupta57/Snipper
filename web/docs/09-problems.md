# When something doesn't work

## The shortcut does nothing

- Look for Snipper's icon in the notification area, also behind the small arrow. If it isn't there, open Snipper from the Start menu.
- If an app that runs as administrator is in front, a shortcut taken over with priority doesn't reach Snipper. Click the icon instead.
- Another app may have taken the combination. Choose another under **Settings > General > Shortcut**.

## F6 opens Windows' Snipping Tool

Some laptops turn F6 into Win+Shift+S. Choose F6 in Snipper, press it once, and tick **Give Snipper priority**. If Snipper says that F6 opened Snipping Tool without sending a key, it can't take it over: use <kbd>Fn</kbd>+<kbd>F6</kbd> or another shortcut.

## The video has no sound

Check **Settings > Video > Computer sound**, and that the PC really played something. Your own voice is never recorded, because Snipper doesn't use the microphone. If sound failed, the result bar says so.

## The video shows a still picture

The recorded window was probably minimised. Leave it open. It may be covered by others.

## The video is black

Protected video, such as many streaming services, can't be captured.

## The video doesn't play somewhere

It was probably recorded in H.265. Choose **Settings > Video > Codec > H.264** for the next one.

## Editing an H.265 recording fails

Your PC may lack Windows' decoder for it. Record in H.264, or install *HEVC Video Extensions* from the Microsoft Store.

## My recording is gone

A recording is lost if the PC shuts down or Snipper is ended by force while it is running. Otherwise look in `Videos\Snipper`. With **After recording** set to **Copy**, it is in `%TEMP%\Snipper` and deleted after a day.

## Snipper doesn't show up in my recording

That is intended. It hides its bar, results and editors from captures.

## It can't check for updates

Snipper asks GitHub. A firewall or a missing connection stops that; everything else keeps working. You can always download the [newest version](https://github.com/Shashwat-Gupta57/Snipper/releases/latest) and open it.

## An update went wrong

Snipper puts the old version back by itself. If the power failed at the wrong moment, go to `%LOCALAPPDATA%\Programs\Snipper` and rename `Snipper.exe.old` to `Snipper.exe`, or download Snipper again and open it.

## It is still not solved

Look at the [list of known problems](https://github.com/Shashwat-Gupta57/Snipper/blob/main/docs/ISSUES.md). If yours isn't there, [open an issue](https://github.com/Shashwat-Gupta57/Snipper/issues/new) with your version (**Settings > About**), what you did, and what happened. Issues are public, so don't add screenshots with private things.
