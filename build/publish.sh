#!/usr/bin/env bash
# Builds self-contained, single-file downloads for every platform into ./artifacts.
# Usage: build/publish.sh [version]     e.g. build/publish.sh 0.2.0
set -euo pipefail

VERSION="${1:-0.1.0}"
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
OUT="$ROOT/artifacts"
PROJECT="$ROOT/src/SkillManager.App/SkillManager.App.csproj"
NAME="ClaudeSkillManager"

rm -rf "$OUT"
mkdir -p "$OUT"

for RID in win-x64 win-arm64 linux-x64 osx-arm64 osx-x64; do
  echo "==> $RID"
  PUB="$OUT/publish/$RID"
  dotnet publish "$PROJECT" -c Release -r "$RID" --self-contained true \
    -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true \
    -p:EnableCompressionInSingleFile=true -p:DebugType=none -p:Version="$VERSION" -o "$PUB"
  rm -f "$PUB"/*.pdb

  case "$RID" in
    osx-*)
      APP="$OUT/publish/$RID-app/Claude Skill Manager.app"
      mkdir -p "$APP/Contents/MacOS" "$APP/Contents/Resources"
      cp -R "$PUB/." "$APP/Contents/MacOS/"
      chmod +x "$APP/Contents/MacOS/$NAME"
      cp "$ROOT/build/app.icns" "$APP/Contents/Resources/app.icns"
      sed -e "s/__VERSION__/$VERSION/g" "$ROOT/build/Info.plist" > "$APP/Contents/Info.plist"
      (cd "$OUT/publish/$RID-app" && zip -qry "$OUT/$NAME-$VERSION-$RID.zip" "Claude Skill Manager.app")
      ;;
    win-*)
      (cd "$PUB" && zip -qr "$OUT/$NAME-$VERSION-$RID.zip" .)
      ;;
    *)
      chmod +x "$PUB/$NAME"
      tar -C "$PUB" -czf "$OUT/$NAME-$VERSION-$RID.tar.gz" .
      ;;
  esac
done

rm -rf "$OUT/publish"
(cd "$OUT" && sha256sum * > SHA256SUMS.txt)
ls -la "$OUT"
