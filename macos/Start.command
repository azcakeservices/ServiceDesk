#!/bin/bash
set -eu
umask 077
root="$(cd "$(dirname "$0")" && pwd -P)"
data="$HOME/Library/Application Support/ServiceDesk-Demo"
url=http://localhost:5080
mkdir -p "$data"
cd "$data"
echo "Service Desk · $url"
echo "Оставьте это окно открытым. Для остановки нажмите Ctrl+C."
if curl -s -o /dev/null --noproxy '*' --max-time 1 "$url"; then
  echo 'Порт 5080 уже занят. Проверьте, не запущен ли Service Desk.'
  exit 1
fi
"$root/ServiceDesk" --contentRoot "$root" --urls "$url" &
server=$!
trap 'kill "$server" 2>/dev/null || true' EXIT
trap 'exit 130' INT TERM HUP
for ((i=0; i<60; i++)); do
  if ! kill -0 "$server" 2>/dev/null; then
    wait "$server"
    exit 1
  fi
  if curl -fs --noproxy '*' --max-time 1 "$url/api/profiles" >/dev/null; then
    open "$url" || echo "Откройте $url вручную."
    break
  fi
  sleep 0.5
done
wait "$server"
