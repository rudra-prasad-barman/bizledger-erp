#!/usr/bin/env bash
# One-time server setup for the BizLedger public demo (Ubuntu 24.04, run as root).
#   bash setup-bizledger.sh bizledger.example.com
# Needs: .NET 8 ASP.NET Core runtime, PostgreSQL 16, nginx, certbot (already on the server).
# Creates: user bizledger, PostgreSQL role bizledger_app + database bizledger_demo, /etc/bizledger/bizledger.env
# (with a fresh random DB password), the systemd service, the nginx site (HTTP) and the nightly reset.
# Safe to run again: existing users, roles, env file and database are kept.
set -euo pipefail
DOMAIN="${1:?usage: setup-bizledger.sh <domain>}"
HERE="$(cd "$(dirname "$0")" && pwd)"
APP=bizledger
DB=bizledger_demo
ROLE=bizledger_app
PORT=5003

echo "==> User and folders"
id -u $APP >/dev/null 2>&1 || useradd --system --home /var/lib/$APP --shell /usr/sbin/nologin $APP
mkdir -p /var/www/$APP/releases /var/lib/$APP/keys /var/lib/$APP/client /var/lib/$APP/seed /etc/$APP
chown -R $APP:$APP /var/lib/$APP
chmod 750 /var/lib/$APP /var/lib/$APP/keys

echo "==> Environment file (secret stays on the server)"
if [ ! -f /etc/$APP/$APP.env ]; then
  DBPASS="$(openssl rand -hex 24)"
  umask 077
  cat > /etc/$APP/$APP.env <<EOF
ASPNETCORE_ENVIRONMENT=Production
ASPNETCORE_URLS=http://127.0.0.1:$PORT
ConnectionStrings__Erp=Host=localhost;Port=5432;Database=$DB;Username=$ROLE
ERP_DB_PASSWORD=$DBPASS
Storage__KeysPath=/var/lib/$APP/keys
Demo__Enabled=true
Site__HomeRedirect=/Account/Login
Dashboard__DefaultRange=TILL_DATE
DOTNET_CLI_TELEMETRY_OPTOUT=1
EOF
  chown root:$APP /etc/$APP/$APP.env
  chmod 640 /etc/$APP/$APP.env
fi

echo "==> PostgreSQL role (password read from the env file, never printed)"
DBPASS="$(grep '^ERP_DB_PASSWORD=' /etc/$APP/$APP.env | cut -d= -f2-)"
if ! sudo -u postgres psql -tAc "SELECT 1 FROM pg_roles WHERE rolname='$ROLE'" | grep -q 1; then
  sudo -u postgres psql -v ON_ERROR_STOP=1 -q -v pw="$DBPASS" <<'SQL'
CREATE ROLE bizledger_app LOGIN PASSWORD :'pw' NOSUPERUSER NOCREATEDB NOCREATEROLE CONNECTION LIMIT 30;
SQL
fi
unset DBPASS

echo "==> Programs"
install -m 755 "$HERE/bizledger-deploy.sh" /usr/local/bin/bizledger-deploy
install -m 755 "$HERE/bizledger-reset.sh" /usr/local/bin/bizledger-reset
install -m 755 "$HERE/bizledger-enable-https.sh" /usr/local/bin/bizledger-enable-https
mkdir -p /root/bizledger-server
cp "$HERE"/nginx-https.conf /root/bizledger-server/

echo "==> systemd service"
install -m 644 "$HERE/bizledger.service" /etc/systemd/system/$APP.service
systemctl daemon-reload
systemctl enable $APP >/dev/null

echo "==> nginx site (HTTP until the certificate exists)"
install -m 644 "$HERE/bizledger-app.conf" /etc/nginx/snippets/bizledger-app.conf
install -m 644 "$HERE/bizledger-proxy.conf" /etc/nginx/snippets/bizledger-proxy.conf
if [ ! -f /etc/nginx/sites-available/$APP ]; then
  sed "s/__DOMAIN__/$DOMAIN/g" "$HERE/nginx-http.conf" > /etc/nginx/sites-available/$APP
fi
ln -sfn /etc/nginx/sites-available/$APP /etc/nginx/sites-enabled/$APP
mkdir -p /var/www/letsencrypt
nginx -t && systemctl reload nginx

echo "==> Nightly demo reset at 03:30 server time"
cat > /etc/cron.d/$APP-reset <<EOF
# Restore the BizLedger demo database from the seed dump every night
30 3 * * * root /usr/local/bin/bizledger-reset >> /var/log/bizledger-reset.log 2>&1
EOF
chmod 644 /etc/cron.d/$APP-reset

echo "Setup done. Next: bizledger-deploy <package.tar.gz> (from deploy.sh), then bizledger-enable-https $DOMAIN"
