# Hosting on macOS

The permanent local host runs as the signed-in user. It serves Tutti through a
loopback gateway and serves the Issues Viewer at `issues.<hostname>` from a
published copy of the issue files.

## With Tutti installed

Where Tutti is installed with `installer/macos/install.sh`, the installed
gateway already serves the Issues Viewer at `https://issues.tutti.local`. It
needs no `sudo`, no `mkcert` and no second gateway:

| Label | Does |
| --- | --- |
| `to.tutti.gateway` | answers `issues.tutti.local` on ports 443 and 80 (a `308` to HTTPS), from the issues site |
| `to.tutti.issues-mdns` | publishes `issues.tutti.local` over Bonjour as `127.0.0.1`, so it resolves on this Mac only |
| `to.tutti.issues-sync` | runs this checkout's `scripts/sync-issues.sh --quiet` at login and on any change under `docs/issues`, `docs/journeys.md` or `tools/issues-viewer` (1 s throttle) |

The issues site is the folder `scripts/sync-issues.sh --target` prints, by
default `~/.local/share/tutti-host/data/issues-site`; the installer publishes it
once. The certificate is the one the gateway keeps in
`~/Library/Application Support/Tutti/tls/network.pem`, from Tutti's local
certificate authority, which the installer trusts in the login keychain. It also
names `issues.tutti.local`, and a certificate without that name is issued again
when the gateway starts.

```bash
open https://issues.tutti.local/
launchctl print "gui/$(id -u)/to.tutti.issues-sync"
tail -f ~/Library/Logs/Tutti/issues-sync.log
```

`installer/macos/uninstall.sh` removes the two issues agents and keeps the
published site. The rest of this page is for a Mac without the installer.

```
<host-root>/                       /opt/tutti, or ~/.local/share/tutti-host
├── data/issues-site/              published issues site (scripts/sync-issues.sh)
├── tls/<hostname>.pem             certificate for <hostname> and issues.<hostname>
├── tls/<hostname>-key.pem
└── logs/                          gateway.log, issues-sync.log
```

## First-time setup

1. **Name resolution.** Add the hostnames to `/etc/hosts` (the only step that
   needs administrator rights):

   ```bash
   echo "127.0.0.1 tutti.qb issues.tutti.qb" | sudo tee -a /etc/hosts
   ```

2. **Trusted certificate.** With [mkcert](https://github.com/FiloSottile/mkcert):

   ```bash
   mkcert -install
   host_root="$HOME/.local/share/tutti-host"      # or /opt/tutti
   mkdir -p "$host_root/tls"
   mkcert -cert-file "$host_root/tls/tutti.qb.pem" \
          -key-file  "$host_root/tls/tutti.qb-key.pem" \
          tutti.qb issues.tutti.qb
   ```

3. **Deploy.**

   ```bash
   TUTTI_HOSTNAME=tutti.qb ./scripts/deploy
   ```

   This sets `core.hooksPath` to `.githooks`, publishes the issues site and
   installs two user LaunchAgents:

   | Label | Runs | When |
   | --- | --- | --- |
   | `com.tutti.gateway` | `node scripts/lib/gateway.mjs` | at login, kept alive |
   | `com.tutti.issues-sync` | `scripts/sync-issues.sh --quiet` | at login, and on any change under `docs/issues`, `docs/journeys.md` or `tools/issues-viewer` (1 s throttle) |

4. Open `http://issues.tutti.qb`. The gateway answers `308` to
   `https://issues.tutti.qb`.

## How the issues site stays current

- The `com.tutti.issues-sync` LaunchAgent republishes on file changes.
- `.githooks/post-commit` and `.githooks/post-merge` republish after Git
  updates the working tree.
- `./scripts/deploy --sync` republishes on demand.

Each run copies `index.html` by atomic rename, mirrors the document folders
with `rsync -a --delete`, and writes a UTC `.deployed-at` stamp that the
viewer shows in its footer. The gateway reads the site on every request, so it
never needs a restart.

## Gateway configuration

| Variable | Default | Meaning |
| --- | --- | --- |
| `TUTTI_API_URL` | `http://127.0.0.1:5000` | Tutti.Api upstream |
| `TUTTI_HTTPS_PORT` | `443` | HTTPS listener on `127.0.0.1` |
| `TUTTI_HTTP_PORT` | `80` | HTTP listener on the bind address: `/tutti-ca.crt` (DER) and `/tutti-ca.pem`, the local CA, to this computer and, while home network access is on, the home network (L2-077); a 308 to HTTPS for everything else, the network name and address to port 7443 |
| `TUTTI_TLS_CERT`, `TUTTI_TLS_KEY` | — | certificate and key paths |
| `TUTTI_ISSUES_HOSTNAME` | — | `issues.<hostname>`; with `TUTTI_ISSUES_ROOT`, enables the issues virtual host |
| `TUTTI_ISSUES_ROOT` | — | `<host-root>/data/issues-site` |
| `TUTTI_TLS_DIR` | — | Tutti's local CA folder; the gateway keeps `network.pem`, naming `tutti.local`, `<name>.local`, the Mac's address and, with the issues host, `TUTTI_ISSUES_HOSTNAME` (L2-002 AC5), there and serves it on every HTTPS listener (L2-075), and serves `ca.pem`, never its key, as `tutti-ca.crt` over HTTP (L2-077) |
| `TUTTI_CA_SCRIPT` | — | `installer/macos/local-ca.sh`, copied beside the gateway; issues that certificate |
| `TUTTI_NETWORK_PORT` | `7443` | listener for `https://<name>.local:7443` and `https://<address>:7443`; the name and address are checked every 15 s. This Mac may always connect; the home network only while the switch is on (L2-076), also a paired tablet (L2-304) |
| `TUTTI_NETWORK_STATE` | — | the switch for home network access, `~/Library/Application Support/Tutti/home-network.json`, which the node writes from Settings > Network; missing means off |

Requests for the issues host are answered by
`scripts/lib/issues-viewer-handler.mjs`. They are never proxied to Tutti.Api
and never receive `__Host-Tutti` cookies, so the issues site cannot read or
replay an application session.

## Troubleshooting

```bash
launchctl print "gui/$(id -u)/com.tutti.issues-sync"
tail -f ~/.local/share/tutti-host/logs/issues-sync.log
curl -k https://issues.tutti.qb/__tutti_host/health
```

To remove the agents:

```bash
source scripts/lib/host-launchd.sh
uninstall_launch_agent com.tutti.issues-sync
uninstall_launch_agent com.tutti.gateway
```
