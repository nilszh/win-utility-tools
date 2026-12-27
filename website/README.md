# Website wut.nilszh.de

Static page in an nginx container without root. It publishes no ports, the existing Nginx Proxy Manager (NPM) sits in front of it.

## Pages

| English (default) | German | Files |
|---|---|---|
| `/` | `/de` | `index.html`, `de/index.html` |
| `/changelog` | `/de/neuerungen` | `changelog.html`, `de/neuerungen.html` |
| `/legal-notice` | `/de/impressum` | `legal-notice.html`, `de/impressum.html` |
| `/privacy` | `/de/datenschutz` | `privacy.html`, `de/datenschutz.html` |

- Make every change in both languages. Header and footer are in every file.
- A new page needs an entry in `nginx.conf`, otherwise it results in 404, plus the link to the other language and the `hreflang` lines.
- Images are in `images/en` and `images/de` and stay in the browser for a week. So store a changed image under a new name.

## On a release

First publish the release on GitHub, then the website:

1. **What's new:** in `changelog.html` and `de/neuerungen.html`, add the section of the new version at the top. Replace the placeholder of the date including `<mark>`, e.g. `<time datetime="2026-12-31">31-12-2026</time>`.
2. **Download button:** enter the same version in `index.html` and `de/index.html` at `<span class="version">`.
3. **Build:** as under "Updating". The topmost version in `changelog.html` counts. If a different one is anywhere else, the build stops with a message and the old page keeps running. To only check, use `sh check.sh`.

The download link always points to the latest release, even if the number on the button is still old. The check only mentions open placeholders as a note (visible with `docker compose build --progress=plain`).

## Before publishing

In `legal-notice.html`, `privacy.html`, `de/impressum.html` and `de/datenschutz.html`, replace all `[PLATZHALTER: …]` and `[PLACEHOLDER: …]`, check the text and remove the note "Entwurf" or "Draft". The repository is public: if you do not want the details on GitHub, enter them only on the server and do not commit them.

## Setting up

1. **DNS:** Create an A record for `wut.nilszh.de` with the IPv4 address of the server, with IPv6 an AAAA record as well.
2. **Start the stack:** The network `nginx-proxy-manager` must already exist.

   ```sh
   git clone https://github.com/nilszh/win-utility-tools.git
   cd win-utility-tools/website
   docker compose up -d --build
   docker compose ps   # after a short time "healthy"
   ```

3. **Create the proxy host in NPM:**
   - Domain Names: `wut.nilszh.de`
   - Scheme: `http`, Forward Hostname: `wut-web`, Forward Port: `8080`
   - SSL: new certificate through Let's Encrypt, and switch on *Force SSL*, *HTTP/2* and *HSTS*

## Updating

```sh
cd win-utility-tools/website
git pull
docker compose up -d --build
```

New nginx version: change the tag in the first line of the `Dockerfile`, then build the same way.
