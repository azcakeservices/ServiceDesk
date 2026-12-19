#!/bin/bash
set -euo pipefail
cd "$(dirname "$0")/.."
out="$PWD/artifacts/macos"
mkdir -p "$out"
work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT
(cd Web && npm ci --no-audit --no-fund && npm run build)
for arch in arm64 x64; do
  name="ServiceDesk-macOS-$arch"
  folder="$work/$name"
  dotnet publish Api/ServiceDesk.csproj -c Release -r "osx-$arch" --self-contained true -o "$folder"
  cp macos/Start.command macos/README.txt "$folder/"
  chmod 755 "$folder/Start.command" "$folder/ServiceDesk"
  for f in ServiceDesk libcoreclr.dylib libe_sqlite3.dylib wwwroot/main.js wwwroot/index.html; do
    test -s "$folder/$f"
  done
  (cd "$work" && zip -q -r "$name.zip" "$name" && unzip -tq "$name.zip")
  mv "$work/$name.zip" "$out/"
done
