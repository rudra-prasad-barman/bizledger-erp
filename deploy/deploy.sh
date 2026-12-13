#!/usr/bin/env bash
# Builds BizLedger and installs it on the server.
#   BIZLEDGER_SSH="root@your-server -p 22 -i ~/.ssh/key" ./deploy/deploy.sh
# First time on a new server, also pass SETUP_DOMAIN=bizledger.example.com to run setup-bizledger.sh.
set -euo pipefail
: "${BIZLEDGER_SSH:?set BIZLEDGER_SSH, for example: root@203.0.113.10 -p 22 -i ~/.ssh/id_ed25519}"
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
TS="$(date +%Y%m%d-%H%M%S)"
OUT="$(mktemp -d)"
PKG="bizledger-$TS.tar.gz"

read -r -a SSH_ARGS <<< "$BIZLEDGER_SSH"
HOST="${SSH_ARGS[0]}"; OPTS=("${SSH_ARGS[@]:1}")
SCP_OPTS=(); for ((i = 0; i < ${#OPTS[@]}; i++)); do
  if [ "${OPTS[$i]}" = "-p" ]; then SCP_OPTS+=(-P "${OPTS[$((i + 1))]}"); i=$((i + 1)); else SCP_OPTS+=("${OPTS[$i]}"); fi
done

echo "==> Publishing (Release, linux-x64, framework-dependent)"
dotnet publish "$ROOT/BizLedger.Web/BizLedger.Web.csproj" -c Release -r linux-x64 --self-contained false \
  -p:DebugType=None -p:DebugSymbols=false -o "$OUT/app" --nologo -v q
mkdir -p "$OUT/app/seed"
cp "$ROOT/DBScript/demo/bizledger_demo.dump" "$OUT/app/seed/"
tar -czf "$OUT/$PKG" -C "$OUT/app" .

if [ -n "${SETUP_DOMAIN:-}" ]; then
  echo "==> First-time server setup for $SETUP_DOMAIN"
  tar -czf "$OUT/server.tar.gz" -C "$ROOT/deploy/server" .
  scp "${SCP_OPTS[@]}" "$OUT/server.tar.gz" "$HOST:/tmp/bizledger-server.tar.gz"
  ssh "${OPTS[@]}" "$HOST" "rm -rf /tmp/bizledger-server && mkdir -p /tmp/bizledger-server && tar -xzf /tmp/bizledger-server.tar.gz -C /tmp/bizledger-server && bash /tmp/bizledger-server/setup-bizledger.sh '$SETUP_DOMAIN'"
fi

echo "==> Uploading $PKG"
scp "${SCP_OPTS[@]}" "$OUT/$PKG" "$HOST:/tmp/$PKG"
ssh "${OPTS[@]}" "$HOST" "bizledger-deploy /tmp/$PKG"
rm -rf "$OUT"
