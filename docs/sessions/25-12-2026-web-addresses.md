# Web addresses without file names

**As of:** 25-12-2026 01:12:20

- **Topic:** The addresses of the website contained file names such as `index.html` and `impressum.html`.
- **Cause:** nginx only served the files under their name, and the links pointed to them. `/bilder/` answered with 403 and so revealed that the folder exists.
- **Solution:**
  - `/impressum` and `/datenschutz` serve the pages. The old addresses and those with a slash at the end redirect there with 301, `/index.html` to `/`. A query part is kept, the redirects are relative.
  - All other HTML files result in 404, also `/404.html` and `/50x.html` from the base image. Folders result in 404 too.
  - New pages need an entry of their own in `nginx.conf`, otherwise they are not reachable.
- **Changed files:** `webseite/nginx.conf`, links in `index.html`, `impressum.html`, `datenschutz.html` and `404.html`. The README is still right.
- **Tests:** In Docker with the restrictions from the compose file: `nginx -t` and health check fine, 36 addresses checked with curl. All six security headers also come with 301 and 404, gzip, caching and ETag work. Configuration files result in 404. In the internal browser the links lead to the short addresses, the console only showed the deliberate 404 request of `/bilder/`.
- **Not checked:** the real server with Nginx Proxy Manager and https
- **Steps for Nils:** Approve the push. If the page is already running on the server, update it there following `webseite/README.md`.
- **Commit:** bbd9519 Website: serve pages without file names in the URL
