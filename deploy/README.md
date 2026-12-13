# Deploying the BizLedger demo

The demo runs on one Ubuntu 24.04 VPS next to other sites, so it is fenced in:

- **systemd** service `bizledger` on `127.0.0.1:5003`, `MemoryMax=1G`, `CPUQuota=100%` (one core),
  read-only file system except `/var/lib/bizledger`
- **PostgreSQL** role `bizledger_app` (not a superuser) owning only the database `bizledger_demo`
- **nginx** reverse proxy with rate limits on the login page, HTTPS from Let's Encrypt
- **Nightly reset** at 03:30: `bizledger-reset` restores the database from the seed dump into a
  second database and swaps it in, so the site is down only for seconds
- Secrets live only in `/etc/bizledger/bizledger.env` on the server (the DB password is generated there)

## First time

1. Point a DNS `A` record for the demo domain at the server.
2. From the repository root (Git Bash on Windows works):

   ```bash
   BIZLEDGER_SSH="root@SERVER -p PORT -i ~/.ssh/KEY" SETUP_DOMAIN=bizledger.example.com ./deploy/deploy.sh
   ssh ... bizledger-enable-https bizledger.example.com
   ```

## Updates

```bash
BIZLEDGER_SSH="root@SERVER -p PORT -i ~/.ssh/KEY" ./deploy/deploy.sh
```

A new release is unpacked beside the old ones; if it does not answer within two minutes, the
previous release is switched back. The package also carries `DBScript/demo/bizledger_demo.dump`,
which becomes the new seed for the nightly reset (run `bizledger-reset` to apply it at once).

## Useful commands on the server

```bash
systemctl status bizledger          # is it running
journalctl -u bizledger -n 100      # app log
bizledger-reset                     # restore the demo data now
tail /var/log/bizledger-reset.log   # nightly reset history
```
