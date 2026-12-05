# Nightglass for iOS

A native SwiftUI app that plays on the same Nightglass server as the web app. The whole screen is the 3D table:
the shared web scene (`/scene/table.html`, see `scene/README.md`) in a web view, so the phone and the TV draw the
same table. The instructions are written over it (`Views/TableHud.swift`) and the native controls sit in a tray at
the bottom (`GameScreen`).

The web assets (the scene pages, three.js and every role model) are **bundled in the app**: `project.yml` adds
`src/Nightglass.Web/wwwroot` as a folder reference, and `Views/WebScenes.swift` serves it to the web views under
`nightglass-app://bundle/`. Models load instantly and are never downloaded; only the live game comes from the
server (the table page connects straight to its WebSocket, so the server needs no changes). New character art
reaches iPhones with the next app build. If the app is built without the folder, it falls back to loading the
pages from the server.

## Run it

Needs Xcode 16 or later and [XcodeGen](https://github.com/yonaskolb/XcodeGen).

```bash
brew install xcodegen
cd ios
xcodegen                 # writes Nightglass.xcodeproj from project.yml
open Nightglass.xcodeproj
```

Set your team under Signing to run on a device. Start a server (see the main README) and set its address in
`project.yml` as `NIGHTGLASS_SERVER` before running `xcodegen`: `http://<your computer's IP>:5099` on your Wi-Fi
(`ipconfig getifaddr en0`), or your public `https://` address once deployed. There's no setting for it in the
app. Plain `http` is only allowed for local-network addresses.

## What it covers

Create or join a room, the lobby (host: start, add bots in development, make host, remove), your card (hold to
see it, with the role's 3D model), every night prompt including decoys for players who aren't awake, the day
with "your night", the vote, and the results. In One night, a phone that isn't up has the same sixteen night mini
games as the web app. It reconnects after the phone locks and rejoins your seat.

Also: the roster presets (Classic, Moonrise, Witching Hour), the wave 2 roles (Spy, Wolf Shaman, Apprentice
Jester, Matchmaker, Protector), deaths by bond and Protector saves at dawn, and night results that stay on screen
until you tap Got it.

Still in the web app only: a custom roster and seat order, day length, pairing a TV, pausing, and the night
replay and "who knew what" tabs on the results.

## Layout

| Path | What |
|---|---|
| `Nightglass/Net/HubConnection.swift` | A small SignalR client (JSON hub protocol over a WebSocket). No dependencies. |
| `Nightglass/Net/GameClient.swift` | The connection to the game: latest view, joining, reconnecting, actions. Mirrors `Services/GameClient.cs`. |
| `Nightglass/Model/Contracts.swift` | Codable mirrors of `Nightglass.Contracts` (`PlayerView` and what it carries). |
| `Nightglass/Model/Words.swift` | Role facts and all wording, mirroring `Roles.cs` and `Services/Text.cs`. |
| `Nightglass/Model/NightGames.swift` | The night mini games' logic, mirroring `Services/NightGames.cs`. Nothing in it talks to the server. |
| `Nightglass/Views/` | The screens, the hold-to-see card, and the web views for the table and role models. |

When the contracts change on the server, update `Contracts.swift` to match. Fields the app doesn't know are
ignored, and unknown enum values decode as `.unknown` rather than failing.
