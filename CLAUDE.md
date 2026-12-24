# Working on Snipper

The documentation is part of every change. Transparency is a goal of this project, so update these in the same commit:

| When you change | Update |
|---|---|
| Anything read, stored, written, sent or captured; memory or disk use | `docs/PRIVACY-AND-DATA.md` |
| A file added, moved or given a new job; how something works; a dependency | `docs/ARCHITECTURE.md` |
| Tests, or a test run | `docs/TESTING.md`, failures and unexplained results included |
| A bug found or fixed, a new limit | `docs/ISSUES.md` |
| Installing or uninstalling; anything installed must also be removed by `Snipper.Unins` | `docs/INSTALLING.md` |
| A dependency | `THIRD-PARTY-NOTICES.md` as well |
| Release or update steps | `docs/RELEASING.md` |
| Anything users notice | `CHANGELOG.md`, `README.md`, and on the branch `web`: the chapter in `web/docs/` and, for facts, `web/public/llms.txt`; then `npm run deploy` in `web` |

Record only what was measured or read in the code, and mark what is calculated or unknown. This repository is public: no personal names, paths, e-mail addresses or screen contents.

Build every version into `dist/<version>/` for local testing.

Tests must not touch a copy of Snipper in use: see "Mistakes made while testing" in `docs/TESTING.md`.
