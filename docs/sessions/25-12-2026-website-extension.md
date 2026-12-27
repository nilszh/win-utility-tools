# Website: two languages, gallery, changelog, symbols

**As of:** 25-12-2026 11:13:00

## Topic
The website only existed in German and with an old state of the program. Now English is the default, German is under `/de`.

## Solution
- **Languages:** All pages twice, at the top a button to the same page in the other language. It is a normal link: without JavaScript, without cookies, without automatic redirect.
- **Addresses:** `/changelog` and `/de/neuerungen`, `/legal-notice` and `/de/impressum`, `/privacy` and `/de/datenschutz`. `/impressum` and `/datenschutz` redirect to the German pages. The 404 page matches the language.
- **Gallery:** three styles side by side, on a phone one below the other with a readable section. A click enlarges, arrow keys page, Esc closes. On a phone and without JavaScript the link opens the picture.
- **Version:** The topmost version in `changelog.html` counts. `pruefen.sh` runs on every build of the image and stops if the download button or the German page states something else.
- **Symbols:** GitHub and Ko-fi at the top, the same marks as in `src/Unten.cs`, with names for screen readers.
- **Legal notice and privacy policy:** placeholders in both languages. The English version names the German one as authoritative. New is a paragraph about the link to Ko-fi.

## Renewing pictures
- Built in a copy of the repo with `build.ps1 -Version 0.4.0 -Test`, so the right version is at the bottom left.
- Only changed in this copy: all tweaks count as off, old values as not set, system protection as on. So no picture shows the state of this PC. For cropped sections everything was drawn twice as large.
- Stored as WebP, the large pictures about 20 KB each, the dialog about 50 KB.

## Changed files
Everything under `webseite/`. New: `de/`, `changelog.html`, `legal-notice.html`, `privacy.html`, `pruefen.sh`, `bilder/en/`, `bilder/de/`. Gone: `impressum.html`, `datenschutz.html`, the old PNG pictures.

## Tests
- Container started with the real compose file (without root, read-only), only on 127.0.0.1: 869 checks passed, 0 failed. Included: every address, redirects, 404 per language, security headers, CSP, `hreflang`, all internal links and anchors.
- `nginx -t` and health check fine, reachable in the network as `wut-web:8080`. With a deliberately wrong version the build stops.
- In the internal browser at 1280, 375 and 320 pixels: no sideways scrolling, tab order with a visible border, gallery with the keyboard, no message in the console. Without JavaScript all pictures are there.
- Looked at all 14 pictures.
- Not checked: the real server with domain and SSL, a real phone, a real screen reader, the links to GitHub (repo name and 0.4.0 do not exist there yet). Copying was only checked with a replaced clipboard.

## Docker on this PC
Started from the Claude app, Docker Desktop stopped with an error about `docker-secrets-engine\engine.sock`. Through a normal terminal it started without a change. "Reset to factory defaults" in the error window is not needed.

## Steps for Nils
1. Fill in the placeholders in the legal notice and privacy policy in both languages and check the texts. The repository is public.
2. On the release of 0.4.0, enter the date in `changelog.html` and `de/neuerungen.html`. All steps are in `webseite/README.md`.
3. Approve the push, then build the page on the server.

## Commits
- 2bb6fbf Website: add English and German pages, style gallery, changelog, and icons
