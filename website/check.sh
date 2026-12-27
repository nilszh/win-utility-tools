#!/bin/sh
# Runs on every build of the image. The topmost version in changelog.html counts,
# the other pages must show the same one, otherwise the build stops.
cd "${1:-.}" || exit 1
versions() { grep -o '<span class="version">[^<]*' "$1" | cut -d'>' -f2; }

expected=$(versions changelog.html | head -n 1)
echo "$expected" | grep -Eqx '[0-9]+\.[0-9]+\.[0-9]+' || { echo "ERROR: no valid version in changelog.html: '$expected'"; exit 1; }
failed=0
for file in index.html de/index.html; do
  actual=$(versions "$file")
  [ "$actual" = "$expected" ] || { echo "ERROR: $file shows '$actual', expected $expected"; failed=1; }
done
[ "$(versions changelog.html)" = "$(versions de/neuerungen.html)" ] || { echo "ERROR: changelog.html and de/neuerungen.html list different versions"; failed=1; }
[ $failed = 0 ] || exit 1
echo "Version $expected is the same everywhere."

open=$(grep -lE '\[(PLATZHALTER|PLACEHOLDER)' ./*.html de/*.html)
[ -z "$open" ] || echo "NOTE: placeholders still open in" $open
