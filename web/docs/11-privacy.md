# Privacy

No account, no analytics, no telemetry, no log files and no crash reports. Your captures are written only to your PC.

## What Snipper sees

| What | When | Where it goes |
|---|---|---|
| A still picture of every screen | When you open it, so you can choose from it | Memory only. The part you choose is kept, the rest is dropped. |
| Titles and places of windows | When you open it, so you can click one | Memory only |
| Video of the screen | Only while you record | The video file |
| What the PC plays | Only while you record with **Computer sound** on | The video file |
| Microphone and camera | Never | |

## Your keyboard

Normally Windows tells Snipper only that its own shortcut was pressed. With **Give Snipper priority** it uses a hook that sees every key press, compares it with the shortcut and passes it on. Nothing is stored or sent. The same happens while the window for choosing a shortcut is open.

## What goes over the internet

Snipper contacts one server, GitHub: at the start and every 12 hours to ask for the newest version, and to download it when you say so. GitHub sees your IP address and the word "Snipper". There is no setting to turn the check off yet; a firewall can block it and Snipper still works.

## The clipboard

Snipper writes captures to it when a setting or button says so. It never reads it.

## What this website does

It sets no cookies, stores nothing in your browser and has no analytics. It is hosted by GitHub Pages and reached through Cloudflare, so Cloudflare sees your IP address, and GitHub may. The snip you can take on the first page is made in your browser and never sent. What you type into the search of these docs stays in your browser too.

## Check it yourself

The [code is open](https://github.com/Shashwat-Gupta57/Snipper), and [Privacy and data](https://github.com/Shashwat-Gupta57/Snipper/blob/main/docs/PRIVACY-AND-DATA.md) lists every file, registry value and network request.
