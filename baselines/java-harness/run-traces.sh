#!/usr/bin/env bash
# Builds the legacy Java tree + harness and regenerates the golden physics traces.
# Usage: run-traces.sh [outDir] [timeoutSeconds]
# Requires a JDK (8+) and the legacy Java repo (ygames): $YPOOL_LEGACY_REPO, or a "ygames" folder next to this
# repo. Each scenario runs in its own JVM so a physics hang (a real bug in the legacy po2 engine) is recorded
# instead of blocking the run.
set -euo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"
ROOT="$(cd "$HERE/../.." && pwd)"
REPO="${YPOOL_LEGACY_REPO:-$(dirname "$ROOT")/ygames}"
[ -d "$REPO/newyahoo/WEB-INF/src" ] || { echo "Legacy Java repo not found at $REPO; set YPOOL_LEGACY_REPO to your ygames checkout." >&2; exit 1; }
OUT="${1:-$HERE/../physics}"
TIMEOUT="${2:-120}"
BUILD="${BUILD_DIR:-$HERE/build}"
rm -rf "$BUILD"; mkdir -p "$BUILD/legacy" "$BUILD/harness"
find "$REPO/newyahoo/WEB-INF/src" -name '*.java' > "$BUILD/legacy.txt"
javac -nowarn -encoding UTF-8 --release 8 -cp "$REPO/lib/*:$HERE/stubs" -d "$BUILD/legacy" \
  @"$BUILD/legacy.txt" $(find "$HERE/stubs" -name '*.java') 2>&1 | grep -E "error" && exit 1 || true
javac -nowarn --release 8 -cp "$BUILD/legacy" -d "$BUILD/harness" $(find "$HERE/src" -name '*.java')
CP="$BUILD/legacy:$BUILD/harness"
for v in ${VARIANTS:-po}; do
  mkdir -p "$OUT/$v"
  for s in $(java -cp "$CP" harness.TraceMain --list 2>/dev/null); do
    if timeout "$TIMEOUT" java -Dvariant=$v -Dscenario=$s -cp "$CP" harness.TraceMain "$OUT" >/dev/null 2>"$BUILD/$v.$s.err"; then
      echo "ok    $v/$s"
    else
      echo "HANG timeout=${TIMEOUT}s" >> "$OUT/$v/$s.trace"
      echo "HANG  $v/$s (no result after ${TIMEOUT}s)"
    fi
  done
done
