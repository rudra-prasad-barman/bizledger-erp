#!/usr/bin/env bash
# Restores the BizLedger demo database from the seed dump, so every visitor starts from the same data.
#   bizledger-reset              (nightly from cron; restarts the app)
#   bizledger-reset --no-restart (first deploy, before the app exists)
# The new copy is built beside the live one and swapped in, so the site is down only for seconds.
set -euo pipefail
APP=bizledger
DB=bizledger_demo
NEXT=${DB}_next
ROLE=bizledger_app
SEED=/var/lib/$APP/seed/bizledger_demo.dump
RESTART=1
[ "${1:-}" = "--no-restart" ] && RESTART=0

[ -f "$SEED" ] || { echo "seed dump missing: $SEED"; exit 1; }
echo "$(date -Is) reset start"

sudo -u postgres dropdb --if-exists "$NEXT"
sudo -u postgres createdb -O "$ROLE" "$NEXT"
# root opens the seed (the postgres user cannot read /var/lib/bizledger) and streams it in
sudo -u postgres pg_restore --no-owner --no-privileges --role="$ROLE" --exit-on-error -d "$NEXT" < "$SEED"

if [ $RESTART = 1 ]; then
  systemctl stop $APP
  trap 'systemctl start '"$APP" EXIT   # start again even if the swap fails
fi
sudo -u postgres psql -v ON_ERROR_STOP=1 -q \
  -c "SELECT pg_terminate_backend(pid) FROM pg_stat_activity WHERE datname = '$DB' AND pid <> pg_backend_pid();" \
  -c "DROP DATABASE IF EXISTS $DB;" \
  -c "ALTER DATABASE $NEXT RENAME TO $DB;" >/dev/null

echo "$(date -Is) reset done"
