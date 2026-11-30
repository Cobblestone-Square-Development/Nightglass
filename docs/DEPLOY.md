# Deploying Nightglass at home

The goal: your own HTTPS address (here `https://play.example.com`) reaches the app running on your home server, with no ports opened on your
router. A **Cloudflare Tunnel** does this: a small `cloudflared` container on your server dials *out* to
Cloudflare, and Cloudflare serves your domain over HTTPS and passes traffic down that connection.

```
phones / TV ──https──► Cloudflare (play.example.com) ══tunnel══► cloudflared ──http──► nightglass:8080
```

What you need:
- A home server (any Linux box, NAS, mini-PC, Raspberry Pi or Mac) with **Docker** and **Docker Compose**.
- A domain you own. This guide uses **`play.example.com`**; substitute your own, either a subdomain like
  `play.yourdomain.com` or a whole domain.
- A free **Cloudflare** account.

Time: about 20 minutes the first time.

---

## 1. Put the domain on Cloudflare

Cloudflare Tunnel requires your domain's DNS to be managed by Cloudflare (the free plan is enough).

1. Sign in at <https://dash.cloudflare.com> → **Add a domain** → enter your domain (e.g. `example.com`) → choose the **Free** plan.
2. If you bought the domain **through Cloudflare Registrar**, this is already done; skip to step 2.
3. If you bought it **elsewhere**, Cloudflare shows two nameservers (like `xxx.ns.cloudflare.com`). At your
   registrar, replace the domain's nameservers with those two. It can take from minutes to a few hours; Cloudflare
   emails you when the domain is active.

Then check two settings for the domain in Cloudflare (both are off by default on new accounts, but worth confirming):
- **Speed → Optimization → Rocket Loader: Off.** It rewrites script loading and breaks Blazor apps.
- **SSL/TLS → Overview: Full** is fine (the tunnel is encrypted end to end either way).

## 2. Create the tunnel

1. Cloudflare dashboard → **Zero Trust** (left sidebar; pick the free plan if asked) → **Networks → Tunnels** →
   **Create a tunnel** → **Cloudflared** → name it `nightglass`.
2. On the "Install and run a connector" page, choose **Docker**. You'll see a command containing
   `--token eyJ...`. **Copy just the token** (the long `eyJ...` string). Don't run the command.
3. **Next** → **Public hostname**:
   - Subdomain: `play` *(or leave empty to use the whole domain)*
   - Domain: `example.com`
   - Type: `HTTP`
   - URL: `nightglass:8080`
4. Save. (WebSockets, which the game uses, are on by default.)

## 3. Run it on the server

No need to clone or build anything: the image is published at `ghcr.io/cobblestone-square-development/nightglass` for both
Intel/AMD and ARM (Raspberry Pi, ARM NAS, Apple Silicon).

```bash
mkdir nightglass && cd nightglass
curl -fsSLO https://raw.githubusercontent.com/Cobblestone-Square-Development/Nightglass/master/docker-compose.yml
cat > .env <<'END'
CLOUDFLARE_TUNNEL_TOKEN=paste-your-token-here
PUBLIC_URL=https://play.example.com
END
nano .env            # paste the real token
docker compose up -d
```

Then:

```bash
docker compose ps                      # both services "running"
docker compose logs -f cloudflared     # look for "Registered tunnel connection" (x4)
```

Open **https://play.example.com** on your phone. In Cloudflare's tunnel list the tunnel should show **Healthy**.

### Quick checks

- `https://play.example.com/health` shows `"ok"`.
- Host a room on your phone, then open `https://play.example.com/tv` on the TV device and pair it.
- Scan the TV's QR code with another phone: it should open `https://play.example.com/join/XXXX`.

## 4. Game night

1. The TV device (iPad/Mac mirrored to the Apple TV, a laptop on HDMI, or a smart-TV browser) opens
   `play.example.com/tv`. The first time, pair it from your phone's lobby (**Show on a TV**).
2. Players scan the QR code on the TV.
3. Tip for iPad: Safari → Share → **Add to Home Screen** for a full-screen app that opens straight to the TV view.

## Updating

```bash
docker compose pull
docker compose up -d
```

The running version is shown at the bottom of the home screen and at `/health`. What changed in each version is
in the [changelog](../CHANGELOG.md) and on the [releases page](https://github.com/Cobblestone-Square-Development/Nightglass/releases).

### Choosing an image tag

`docker-compose.yml` uses `:latest`, which only moves when a new version is released. To be more conservative,
change the `image:` line to:

| Tag | You get |
|---|---|
| `:latest` | every release |
| `:1` | every 1.x release: new features and fixes, but nothing that needs you to change your setup |
| `:1.2` | fixes to 1.2 only |
| `:1.2.0` | exactly that version, never changes |

Restarting ends any game in progress (rooms live in memory), so update between game nights. Phones and paired
TVs reconnect by themselves.

## Just the app, no tunnel

If you already have a reverse proxy (Caddy, Traefik, nginx, Nginx Proxy Manager…), you don't need `cloudflared`:

```bash
docker run -d --name nightglass --restart unless-stopped -p 8080:8080 ghcr.io/cobblestone-square-development/nightglass
```

Point your proxy at port 8080 and make sure it passes WebSockets through.

## Building from source

Clone the repo, replace `image: ...` with `build: .` in `docker-compose.yml`, and run `docker compose up -d --build`.

## Without Docker (optional)

Install the .NET 10 runtime, then:

```bash
dotnet publish src/Nightglass.Server -c Release -o /opt/nightglass
ASPNETCORE_ENVIRONMENT=Production ASPNETCORE_URLS=http://127.0.0.1:8080 dotnet /opt/nightglass/Nightglass.Server.dll
```

Run it as a systemd service, install `cloudflared` from Cloudflare's packages, and point the tunnel's public
hostname at `http://localhost:8080` instead of `nightglass:8080`.

## Settings

All optional, set as environment variables (in `docker-compose.yml` or `.env`):

| Variable | Default | What it does |
|---|---|---|
| `PUBLIC_URL` (`Site__PublicUrl`) | the address the TV opened | Fixed address for the join QR code. Set it if the TV ever opens the app via a local address. |
| `Rooms__AllowBots` | `false` | Show "Add a bot" in the lobby (meant for development). |

## Troubleshooting

| Symptom | Likely cause |
|---|---|
| Cloudflare error **1033** / tunnel "Down" | `cloudflared` isn't running or the token is wrong. `docker compose logs cloudflared`. |
| **502 Bad Gateway** | The tunnel is fine but can't reach the app: the public hostname URL must be `nightglass:8080` (Docker) or `localhost:8080` (no Docker), and `nightglass` must be running. |
| Page stuck on "The village is falling asleep…" | Rocket Loader is on (see step 1), or a browser extension is blocking WebAssembly. |
| Phones keep showing "Reconnecting…" | Usually a phone sleeping; it recovers on unlock. If everyone sees it, check `docker compose logs nightglass`. |
| QR code opens a local address | Set `PUBLIC_URL=https://play.example.com` in `.env` and `docker compose up -d`. |

Nothing is stored on disk and there are no accounts, so there's nothing to back up.
