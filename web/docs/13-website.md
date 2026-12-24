# This website

How the site itself is designed and built, for anyone who wants to know or do something similar.

## The idea

The site is the product. Its navigation is Snipper's island, you can take a real snip of the first page, and the video editor there works. Everything around that stays quiet and white.

## Colours

| Name | Value | Used for |
|---|---|---|
| Paper | `#FBFCFE` | Background |
| Ink | `#0B1220` | Text and main buttons |
| Slate | `#52606F` | Secondary text |
| Island | `#0B0B0C` | The island, editors and the privacy section. The app's own black. |
| Sky | `#4CC2FF` | Still pictures, crop corners, choices. The app's accent. |
| Deep blue | `#0A5FC4` | Buttons under the mouse, links |
| Coral | `#FF5A52` | Recording. The dot in the app's icon. |

Blue stands for pictures and coral for recording. The lines in the background change from one to the other as you scroll into the recording section.

## Type

One family, [Mona Sans](https://github.com/github/mona-sans), a variable font by GitHub under the SIL Open Font License. Headings use its widest cut, 125%, at weight 620, and widen from 75% when they come into view, the way the island opens. The font is part of the site and not loaded from anywhere else.

## Motion

- Buttons and the island use the same spring formula and values as the app: 0.42 seconds with a bounce of 0.28 to open, 0.36 with 0.14 to glide.
- Crop corners, taken from the icon, spring out around a button under the mouse.
- The lines in the background are two ribbons drawn on a canvas. They move aside from the pointer in proportion to their distance, so that they never cross or kink.
- With reduced motion turned on in your system, nothing moves by itself.

## Layout

Headings and text are aligned to the left with a lot of space around them; only the download at the end is centred, inside the corners of the icon. The page tells one story: capture, record, edit, privacy, download.

## What it is made of

Plain HTML, CSS and JavaScript without a framework, bundled by Vite. No pictures are loaded: landscapes, video and lines are drawn in the browser. These docs are Markdown files, and the build turns them into this page and into [llms-full.txt](https://snip.talken.in/llms-full.txt) for AI assistants. It is hosted on GitHub Pages. The code is on the [branch web](https://github.com/Shashwat-Gupta57/Snipper/tree/web/web).
