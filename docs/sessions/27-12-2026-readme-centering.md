# Readme: header centered

**As of:** 27-12-2026 04:33:48

- **Topic:** The header of the readme should be centered on GitHub.
- **Solution:** In both languages everything from the logo to the description sentence is in `<div align="center">`. Blank lines around the content make sure that GitHub still converts the Markdown in it. Lists, code blocks and instructions stay left-aligned. Texts, links and badges are unchanged.
- **Changed files:** README.md, README.de.md, docs/sitzungen/27-12-2026-readme-zentrieren.md
- **Tests:** Both files converted with GitHub's Markdown interface: heading, language switch, badges and links arrive as HTML in the centered block, the block ends before "Get started" and "Starten". `git diff --check` without a message, line endings still LF.
- **Not checked:** The view on the GitHub page itself, it only changes after the push.
- **Steps for Nils:** After the push, look at the start page of the repo once.
- **Commits:** Readme: center the header
