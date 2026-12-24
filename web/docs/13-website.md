# This website

How the site itself is designed and built, for anyone who wants to know or do something similar.

## The idea

To snip is to cut, so everything is cut out of coloured paper. The dashed line is both things at once: where scissors should go, and the oldest sign in Windows for "selected". You can take a real snip of the first page, and it leaves a hole. The video editor there works too. Snipper's own toolbar and editors are shown black, as they really look.

## Colours

| Name | Value | Used for |
|---|---|---|
| Pine | `#0E3B2E` | First screen, download |
| Ink | `#0B1F18` | Text |
| Chalk | `#F4F7F0` | Navigation, light buttons, the video section, these docs |
| Blush | `#FFC2D9` | Headlines on pine, the section about the key |
| Tomato | `#FF5238` | Download buttons, the section about recording |
| Butter | `#FFD84D` | The editing section, choices, the chapter you are in |
| Sky | `#92D5FF` | Area, window and full screen, the corners at the end |
| Lilac | `#CBB9FF` | Privacy |

Each section is one sheet in one colour. There are no gradients; depth comes from shadows between sheets.

## Type

One family, [Bricolage Grotesque](https://github.com/ateliertriay/bricolage), a variable font under the SIL Open Font License. Headlines use its narrowest width, 75%, at weight 800. They arrive cut in two, and the halves slide together. The font is part of the site and not loaded from anywhere else.

## Motion

- Scissors cut a wavy line between two sections as you scroll, and cut back when you scroll up.
- The shapes on the first screen sway, slide over each other with the pointer and the scrolling, and rise under the pointer. They are drawn on a canvas.
- Buttons are loose pieces of paper: under the mouse they lift, tilt, and show the dashed line they were cut along.
- Buttons and the navigation use the same spring formula and values as the app: 0.42 seconds with a bounce of 0.28 to open, 0.36 with 0.14 to glide.
- With reduced motion turned on in your system, nothing moves by itself.

## Layout

Every section is set differently: headline and text at opposite sides, text beside the editor, centred above the video, a list of strips. Navigation is a strip of paper at the bottom edge. The end is the app's icon made of paper, a red disc inside four corners. The page tells one story: capture, record, edit, privacy, download.

## What it is made of

Plain HTML, CSS and JavaScript without a framework, bundled by Vite. No pictures are loaded: shapes, landscapes and video are drawn in the browser. These docs are Markdown files, and the build turns them into this page and into [llms-full.txt](https://snip.talken.in/llms-full.txt) for AI assistants. It is hosted on GitHub Pages. The code is on the [branch web](https://github.com/Shashwat-Gupta57/Snipper/tree/web/web).
