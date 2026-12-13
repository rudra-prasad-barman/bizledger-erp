#!/usr/bin/env bash
# Installs a new release of the BizLedger demo (called by deploy.sh from a PC).
#   bizledger-deploy /tmp/bizledger-YYYYmmdd-HHMMSS.tar.gz
# Steps: unpack -> refresh the seed dump -> (first time) create the database -> switch -> restart
#        -> health check -> roll back on failure.
set -euo pipefail

PKG="${1:?usage: bizledger-deploy <package.tar.gz>}"
APP=bizledger
APP_DIR=/var/www/$APP
PORT=5003
KEEP=3
TS="$(date +%Y%m%d-%H%M%S)"
NEW="$APP_DIR/releases/$TS"
PREV="$(readlink -f "$APP_DIR/current" 2>/dev/null || true)"

echo "==> Unpacking release $TS"
mkdir -p "$NEW"
tar -xzf "$PKG" -C "$NEW"
rm -f "$NEW"/appsettings.Development.json "$NEW"/*.pdb
rm -rf "$NEW/wwwroot/client"
ln -s /var/lib/$APP/client "$NEW/wwwroot/client"

# The package carries the demo database dump; keep it outside the release for the nightly reset
if [ -f "$NEW/seed/bizledger_demo.dump" ]; then
  install -o root -g root -m 644 "$NEW/seed/bizledger_demo.dump" /var/lib/$APP/seed/bizledger_demo.dump
  rm -rf "$NEW/seed"
fi
chown -R root:$APP "$NEW"
chmod -R u=rwX,g=rX,o= "$NEW"

if ! sudo -u postgres psql -tAc "SELECT 1 FROM pg_database WHERE datname='bizledger_demo'" | grep -q 1; then
  echo "==> First deploy: creating the demo database"
  /usr/local/bin/bizledger-reset --no-restart
fi

echo "==> Switching to new release and restarting"
ln -sfn "$NEW" "$APP_DIR/current"
systemctl restart $APP

echo -n "==> Waiting for the app to answer"
for i in $(seq 1 60); do
  code="$(curl -s -o /dev/null -w '%{http_code}' -H 'X-Forwarded-Proto: https' "http://127.0.0.1:$PORT/Account/Login" || true)"
  if [ "$code" = 200 ]; then
    echo " OK"
    rm -f "$PKG"
    ls -1dt "$APP_DIR"/releases/* | tail -n +$((KEEP + 1)) | xargs -r rm -rf
    echo "==> Deployed $TS"
    exit 0
  fi
  echo -n "."; sleep 2
done

echo; echo "!! New release did not start. Last log lines:"
journalctl -u $APP -n 40 --no-pager || true
if [ -n "$PREV" ] && [ -d "$PREV" ]; then
  echo "!! Rolling back to $(basename "$PREV")"
  ln -sfn "$PREV" "$APP_DIR/current"
  systemctl restart $APP
fi
exit 1
