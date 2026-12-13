#!/usr/bin/env bash
# Gets a free Let's Encrypt certificate for the demo and switches its nginx site to HTTPS.
#   bizledger-enable-https bizledger.example.com
# Needs: the domain's A record points to this server.
set -euo pipefail
DOMAIN="${1:?usage: bizledger-enable-https <domain>}"

mkdir -p /var/www/letsencrypt
certbot certonly --webroot -w /var/www/letsencrypt -d "$DOMAIN" \
  --register-unsafely-without-email --agree-tos -n --keep-until-expiring \
  --deploy-hook "systemctl reload nginx"

sed "s/__DOMAIN__/$DOMAIN/g" /root/bizledger-server/nginx-https.conf > /etc/nginx/sites-available/bizledger
nginx -t && systemctl reload nginx
echo "HTTPS is on for https://$DOMAIN"
