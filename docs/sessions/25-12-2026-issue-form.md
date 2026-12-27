# Issue forms for requests

**As of:** 25-12-2026 21:44:28

## Topic
On GitHub, people should be able to request new programs and other functions through a form under "Issues".

## Solution
- **Program request:** Name, official website, category, reason and a checkbox against duplicate requests are required. WinGet ID, Store ID or GitHub project is optional, with a hint to `winget search <name>`.
- **Feature request:** Kind, description and benefit are required, source or registry path is optional.
- Both forms are in English. At the beginning it says that requests in German are welcome too and that no private data belongs in them.
- Both only set the label `enhancement`, which already exists in the repo.
- Blank issues stay allowed so that errors can still be reported freely.
- The categories are fixed in the form. If one is added in `daten/programme.json`, it must be added there too.

## Changed files
.github/ISSUE_TEMPLATE/program-request.yml, .github/ISSUE_TEMPLATE/feature-request.yml, .github/ISSUE_TEMPLATE/config.yml

## Check
- YAML read with the parser of `docker compose config`, all three files valid.
- Checked with a script of our own (not in the repo) against the GitHub documentation: required fields, field types, allowed keys, unique `id`s and labels, dropdowns.
- Cross-check: six deliberately broken forms and invalid YAML were detected.
- The categories match `daten/programme.json` and `daten/gruppen.json`.
- Not checked: the display on GitHub. It can only be seen after the push.

## Steps for Nils
1. After the push, open "Issues" and "New issue" on GitHub. Both forms and the entry for a blank issue should be there.
2. Open both forms once. GitHub also shows an error in the form in the file view under `.github/ISSUE_TEMPLATE`.

## Commits
- `f8ecaff` Add issue forms for program and feature requests

Not pushed yet.
