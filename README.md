# Nightglass

A one-night hidden-role party game for 3–12 people in the same room. Everyone plays on their phone; a TV shows
the shared table. One night, one vote, someone is lying.

- **Phones run the night.** Everyone taps along every step, with decoy prompts, so nobody can tell who's awake.
- **Slide to see your card**, and only while your thumb is on it.
- **Day timer, then a 15-second secret vote.** Ties kill everyone tied; "No one" is a choice.
- **Table screen for a TV**: join QR code, the night's progress, live lock-ins, and a dramatic dawn reveal.
- **Review**: replay the night card by card, see exactly what each player's phone showed them, and share the
  results as an image.
- **Role panels** for every role in play, with the night order.
- No accounts. Reconnects after a phone locks. Self-hosted.

Roles: Mimic, Werewolf, Henchman, Sibling, Seer, Gravedigger, Pickpocket, Meddler, Sleepwalker, Night Watch,
Hunter, Jester, Villager, Spy, Wolf Shaman, Apprentice Jester, Matchmaker, Protector, Weathervane. More are planned
(see `docs/FUTURE.md`).

## Run it locally

Needs the [.NET 10 SDK](https://dotnet.microsoft.com/download).

```bash
ASPNETCORE_ENVIRONMENT=Development dotnet run --project src/Nightglass.Server --urls http://0.0.0.0:5099
```

Open `http://localhost:5099`. Other phones on your Wi-Fi can use `http://<your-computer's-ip>:5099` (some
features, like sharing and keeping the screen awake, need HTTPS, so they only work once deployed). Development
mode adds an **Add a bot** button so you can try a full game alone.

## Tests

```bash
dotnet test
```

- **Engine**: every role, a Mimic-copies-every-role matrix, voting and win rules, and 2,000 random bot games per
  run checking invariants (cards are conserved, nobody learns what they shouldn't).
- **Server**: room logic on a fake clock, plus real SignalR end to end (joining, reconnecting, TV pairing).
- **UI** (bUnit): the real pages rendered against a real room: one test per role, the Mimic as every role,
  day/vote/results, the table screen and the review.

## Deploy

A ready-made image is published for Intel/AMD and ARM:

```bash
docker run -d -p 8080:8080 ghcr.io/cobblestone-square-development/nightglass
```

For a public HTTPS address with no router changes, use the included `docker-compose.yml` with a Cloudflare
Tunnel: see **[docs/DEPLOY.md](docs/DEPLOY.md)**.

## Releases

See the **[changelog](CHANGELOG.md)** and the [releases page](https://github.com/Cobblestone-Square-Development/Nightglass/releases).
Images are tagged `:1.2.3`, `:1.2`, `:1` and `:latest`; `:latest` only moves when a version is released.
How releases are cut: [docs/RELEASING.md](docs/RELEASING.md).

## Layout

| Path | What |
|---|---|
| `src/Nightglass.Engine` | The rules: a deterministic, event-sourced game with no I/O. |
| `src/Nightglass.Contracts` | What the server sends to phones and TVs. |
| `src/Nightglass.Server` | ASP.NET Core + SignalR: rooms, timers, host controls, TV pairing. |
| `src/Nightglass.Web` | Blazor WebAssembly app for phones (`/room`) and TVs (`/table`, `/tv`). |
| `art/` | Blender scripts that build the animated role models (see `art/README.md`). |
| `scene/` | The 3D table at `/scene/table.html`, shared by the web app and the iOS app (see `scene/README.md`). |
| `ios/` | The native iOS app (SwiftUI), playing on the same server (see `ios/README.md`). |
| `docs/DESIGN.md` | The agreed design and milestones. |
| `docs/FUTURE.md` | Parked ideas. |
| `scripts/release.sh` | Cuts a release (see `docs/RELEASING.md`). |
