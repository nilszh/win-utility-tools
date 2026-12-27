FROM nginxinc/nginx-unprivileged:1.30.6-alpine3.24 AS base

# Stops the build if the version numbers do not match.
FROM base AS checked
COPY . /tmp/site
RUN sh /tmp/site/check.sh /tmp/site

FROM base
COPY nginx.conf /etc/nginx/conf.d/default.conf
WORKDIR /usr/share/nginx/html
COPY --from=checked --chown=nginx:nginx /tmp/site/*.html /tmp/site/*.css /tmp/site/*.js /tmp/site/*.svg ./
COPY --from=checked --chown=nginx:nginx /tmp/site/de ./de
COPY --from=checked --chown=nginx:nginx /tmp/site/images ./images
HEALTHCHECK --interval=30s --timeout=3s --start-period=5s --retries=3 \
  CMD wget -q -O /dev/null http://127.0.0.1:8080/ || exit 1
