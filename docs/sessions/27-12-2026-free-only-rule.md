# Rule: only free programs

**As of:** 27-12-2026 04:04:01

- **Topic:** Only completely free programs go into the program list. The exception is large, well-known programs that can be used free of charge without a time limit, e.g. AnyDesk for private use.
- **Cause:** A program was suggested that can only be tried for three days and costs money after that. So far the form stated no rule about this.
- **Solution:** The form for program suggestions states the rule in English and German, asks "Is it free?" in a required field and has a second required checkbox. `CLAUDE.md` has a section "Programme in der Liste" with the same rule.
- **Changed files:** .github/ISSUE_TEMPLATE/program-request.yml, CLAUDE.md, docs/sitzungen/27-12-2026-kostenlos-regel.md
- **Tests:** Structure and indentation of the form read against the existing fields, `id` values are unique, `git diff --check` without a message.
- **Not checked:** No YAML parser ran. Whether GitHub shows the form correctly will only be seen after the push.
- **Steps for Nils:**
  1. After the push, open the form on GitHub once and look at it.
  2. Decide whether existing programs that are not completely free stay in the list. None was changed here.
- **Commits:** Program requests: only accept free programs
