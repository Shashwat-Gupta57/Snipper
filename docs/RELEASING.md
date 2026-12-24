# Releasing and updating

## Publish a version

1. Set `<Version>` in `Snipper.App/Snipper.App.csproj`, and update `CHANGELOG.md` and the docs.
2. Commit and push to `main`.
3. Push a tag with the same version:

```
git tag v1.3.0
git push origin v1.3.0
```

[release.yml](../.github/workflows/release.yml) then builds `Snipper.exe` on GitHub's computers, attaches it with the licence files to a draft release, and publishes the draft. The version in the exe comes from the tag. The automated tests are not run there, because they need a real screen and sound device. Run them first.

## Publish the website

The source is in `web` on the branch `web`. What visitors get is the built copy on the branch `gh-pages`. Needs Node.js.

```
cd web
npm install
npm run dev       # look at it locally
npm run deploy    # build and publish
```

The site is at [snip.talken.in](https://snip.talken.in/). `web/public/CNAME` names that domain and must stay, or publishing removes it. The domain's DNS is at Cloudflare and points to GitHub Pages.

To change the documentation, edit the chapters in `web/docs` and publish. Cloudflare can put its own `robots.txt` before the site's and turn AI crawlers away; that is a setting of the domain at Cloudflare, under AI Crawl Control.

Its download buttons always give the newest release. The exe's size on the page is typed by hand.

## Local copies for testing

Each version is also built into its own folder, so it can be tried without downloading. Git ignores `dist`.

```
dotnet publish Snipper.App -c Release -p:DebugType=none -o dist/1.3.0
```

Running one offers to install it, or replaces an older installed version.

## What users see

Snipper asks GitHub for the newest release at start and every 12 hours. When it is newer:

- a notification appears, and **one click on it updates**
- the tray menu gets **Update to x.y.z**
- Settings, About shows the current version and the same button

## What an update does

1. Checks that the exe's folder can be written.
2. Downloads `Snipper.exe` to `%LOCALAPPDATA%\Snipper\update`. Only this repository's release addresses are accepted.
3. Compares its SHA-256 with the one GitHub lists. A release without a checksum is never offered, and a mismatch is deleted.
4. Waits for any recording to finish, starts the downloaded exe with `--install`, and quits.
5. The new exe renames the old one to `Snipper.exe.old`, copies itself into its place and starts it. If that fails, the old exe is put back, started, and the reason is shown.
6. Ten seconds later the new version deletes the old one and the download.

Snipper is one file, so this replaces all of it, and the new version rewrites `unins.exe` and the installed apps entry when it starts. Settings, shortcut and captures are untouched.

## Limits

- Versions before 1.2.0 have no updater. Download a newer one by hand once.
- A 1.2.0 copy updates itself where it is, and the new version then offers to install.
- If power is lost during step 5, `Snipper.exe` may be damaged. Rename `Snipper.exe.old` back.
- Whoever controls this repository controls the updates. The exe is not signed.
- Going back to an older version is done by downloading it by hand. Snipper will then offer the newer one.
