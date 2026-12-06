# Design — Nightglass

An original one-night hidden-role social deduction game, played in person: every
player on their phone, plus an optional shared table screen (TV/laptop).

> Status: **agreed** (2026-11-29). Milestone 1 next.

---

## 1. Principles

1. **The room is the game.** The app removes friction (dealing, narrating,
   eyes-closed cheating, arguments about what happened) and gets out of the way
   during discussion.
2. **No tells.** Every phone does something at every night step, for a fixed
   minimum time. Watching who taps reveals nothing.
3. **Server-authoritative.** A phone only ever receives what its player is
   allowed to know. DevTools reveals nothing.
4. **Everything is an event.** The engine emits events; the end-of-game review,
   replay and "what each person knew" view are just different readings of them.
5. **Fluid over flashy.** Animation is there to explain what happened (cards
   moving, votes flipping), never to slow the game down.

---

## 2. Game flow

```
Lobby ─► Deal ─► Role reveal ─► Night (step 1..n) ─► Day (timer) ─► Vote (15s) ─► Result ─► Review ─► next round (back to Lobby/Deal)
```

| Phase | Phone | Table screen |
|---|---|---|
| **Lobby** | Join with code/QR, enter name. Host picks roster (with presets + balance warnings) and arranges the seating ring. | QR code, room code, players joining, seating ring, roster. |
| **Role reveal** | Slide-to-reveal card; hides again on release. Tap the card at any time for its info panel. | "Everyone, check your role." Ready count. |
| **Night** | One step per role *in the roster* (including roles that end up in the center). Actor gets their real prompt; everyone else gets a same-shaped decoy prompt. Each step lasts a fixed minimum (default 8s) even if the actor is fast. | "Night — the Seer wakes" + step progress. Same info a narrator would announce. |
| **Day** | Countdown, own role (slide-to-peek of *starting* role), role reference for the whole roster, night order. | Big countdown, roster, night order. |
| **Vote** | 15s. Pick a player or **No one**, then lock. Locked votes are final. | Lock count only — no votes shown. |
| **Result** | Deaths, death-trigger chains, winners. | Dramatic simultaneous vote reveal, death chain animation, final card flips. |
| **Review** | Replay / Final-card table / "What I knew" views. Share as image. | Same, larger. |

### Rules decisions so far

- Center cards: always 3 (configurable later).
- Day timer: default by player count, host-configurable, **floor 5:00**.
  Proposed default: `5:00 + 0:30 × max(0, players − 5)` → 10 players = 7:30.
- Voting: select and lock; locked votes can't change; votes are revealed only
  when everyone has locked or the 15s run out.
- Ties: every player tied for most votes dies.
- **No one** is a vote option. Village wins with "No one" when no wolf is among
  the players.
- Session scoreboard: wins per player across rounds in the room (in memory).

- If the 15s run out, your current selection auto-locks (no selection = abstain).

**How "No one" counts (agreed):** "No one" is a candidate like any
player. Most votes wins; every party tied for most is "killed" (killing No one
does nothing). So No one outright → nobody dies; No one tied with Sam → Sam
dies. (Rejected alternative: "nobody dies only if *everyone* votes No one". A
single dissenting vote would then decide the kill, e.g. the Jester votes for
themselves and wins.)

### Win conditions

Your **team is decided by your final card**, and your **night ability by your
starting card**. Daytime abilities (Hunter, Protector) also come from your final card.

- **Village** wins if at least one Werewolf dies, or if no player holds a
  Werewolf and nobody dies. (The Spy is Village; killing it is not killing a wolf.)
- **Wolves** (Werewolf, plus the helpers Henchman and Wolf Shaman) win if a player holds a Werewolf and no
  Werewolf dies. A helper dying is not a Werewolf dying. If no player holds a Werewolf, the helpers win if
  someone not on the wolf team dies.
- **Jester** wins only if they die. A Jester dying does *not* stop the wolves:
  they still win as long as no Werewolf dies (house rule).
- **Apprentice Jester** wins if a player holding the Jester dies. If no player holds the Jester, the
  Apprentice is the Jester and wins if they die.

**Deaths** (wave 2): the vote kills everyone tied for most; then chains run until nothing changes: a dead
Hunter's vote target dies, and whoever holds a card bound (Matchmaker) to a dead player's card dies. A Protector's vote target
can't die from any of these; the save is announced at dawn.

These rules will live in one place in the engine (`WinResolver`) with a test
for every combination listed here.

---

### Classic Werewolf (a second mode)

The host picks **One night** or **Classic** in the lobby. Classic is the long game: many nights and days, players
eliminated as it goes.

- **Roles:** Werewolves and Villagers only. One wolf for 4–5 players, two for 6–8, three for 9–11, four for 12+.
  The wolves know each other.
- **Night:** the wolves agree on a victim (a living non-wolf). Meanwhile everyone else alive answers **their own
  question** about the people at the table, a different one for each player each night ("Who would keep a straight
  face while eliminating someone?", "Who is the hardest to read?"; the list is `ClassicQuestions` in the engine).
  The wolves get no question. The night
  ends once the wolves agree and everyone has answered (or the host ends it; then the wolves' most-picked victim
  dies, and a tie between picks means nobody does).
- **Day:** the phones say who the Werewolves killed (or nobody). The questions aren't shown: players talk about
  their own question and who they named, out loud.
- **Day and vote:** the living talk, then vote someone out or **No one**. If No one ties or beats the leader,
  nobody goes. A tie between players → **one revote between the tied**; a second tie → nobody, and night falls.
- **Death:** roles stay hidden until the end. The dead watch quietly; they get no prompts and can't vote.
- **End:** the village wins when no wolf is alive; the wolves win once they're at least as many as everyone else.
  Every card is shown at the end.

## 3. Roster

The roster is original. Some abilities are genre staples (peek, swap); the set as
a whole, its names and its rules text are ours. Order = wake order.

### Wave 1 — launch (13 roles)

| # | Role | Team | Night ability |
|---|---|---|---|
| 0 | **Mimic** | Copies | Wakes first. Look at another player's card and become that role: you join its team and take its night action in its normal slot. |
| 1 | **Werewolf** ×2 | Wolves | See the other Werewolves. If you wake alone, you may look at one center card. |
| 2 | **Henchman** | Wolves | See who the Werewolves are; they don't know you. |
| 3 | **Siblings** ×2 | Village | See each other. |
| 4 | **Seer** | Village | Look at one other player's card. |
| 5 | **Gravedigger** | Village | Look at two center cards. |
| 6 | **Pickpocket** | Village | Look at another player's card, then *choose* whether to swap it with yours. |
| 7 | **Meddler** | Village | Swap two other players' cards without looking. |
| 8 | **Sleepwalker** | Village | Your card is swapped with a random other player's card. You don't learn whose. |
| 9 | **Night Watch** | Village | Last to wake. Look at any one player's card, your own included. |
| — | **Hunter** | Village | No night action. If you die, the player you voted for dies too. |
| — | **Jester** | Solo | No night action. You win only if you die. |
| — | **Villager** ×3 | Village | No ability. |

Why these: they cover information (Seer, Gravedigger, Night Watch), card
movement (Pickpocket, Meddler, Sleepwalker), confirmed alliances (Siblings), a
hidden ally for the wolves (Henchman), a day-phase death chain (Hunter),
a solo goal (Jester), and the Mimic, which forces the engine to separate
"which role am I acting as" from "which card do I hold" from day one.

### Wave 2 — first expansion (built)

Agreed 2026-11-30. Wake order with wave 2: Mimic → Werewolves (+ Spy) → Wolf Shaman → Henchman →
Apprentice Jester → Siblings → Matchmaker → Seer → Gravedigger → Pickpocket → Meddler → Sleepwalker →
Night Watch.

| Role | Team | Ability | Engine feature it adds |
|---|---|---|---|
| **Spy** | Village | Wakes *in* the Werewolf step and sees the wolves; they (and the Henchman) see the Spy as a Werewolf. A Werewolf with only the Spy beside it isn't alone, so gets no center peek. A Spy who wakes with nobody learns no Werewolves are among the players. | Roles that act in another role's step; misleading information |
| **Wolf Shaman** | Wolves (helper) | Own step after the wolves: sees who woke as Werewolves with the Spy picked out. Nobody learns who it is. Wins like the Henchman. | Counter-information |
| **Apprentice Jester** | Solo | Sees who was dealt the Jester (incl. a Mimic-Jester); they don't see it. Wins if the Jester wins; with no Jester among players, is the Jester. | Solo win tied to another role |
| **Matchmaker** | Village | Binds the cards of any two players, its own included. Only the Matchmaker knows. At dawn, if one bound card's holder dies, so does the other's. The bond travels with the cards through later swaps (like every dawn effect, it follows the final cards). The replay draws a thread between bound cards. | Death links → chains |
| **Protector** | Village | No night action. The player you vote for can't die (vote, Hunter or bond). | Vote modifiers |

Considered and dropped: **Guardian** (wards a card from being looked at or moved; too invasive for every
action) and **Hermit** (wins if alive with no votes; too easy at larger tables).

### Wave 3 — complex and seating-dependent

Roles that use the seating ring (see §5). Seats run clockwise in the order the host set in the lobby, as the table
screen draws them. Wake order with wave 3: … Pickpocket → Meddler → **Weathervane** → Sleepwalker → Night Watch.

| Role | Team | Ability | Engine feature it adds |
|---|---|---|---|
| **Weathervane** (built) | Village | Wakes after the Meddler. May turn the wind clockwise or counter-clockwise: every other player's card moves one seat that way around the ring of the others, skipping the Weathervane, whose own card stays put. Nobody looks. Only the Weathervane learns the direction. Bonds ride with the cards; the Sleepwalker and Night Watch still come after. | Moves every card at once; first use of the seating ring |
| **More seating roles** (e.g. "your team is your left neighbour's final team") | — | — | Still to come. |

Balance: at small tables the wind moves nearly every card, so the Weathervane isn't in any preset yet; hosts add it
with Custom. Its picture and 3D figure are still to come: until then it shows its icon.

### Setup help

- Built-in **presets**, each a family with a roster for every player count (3–12). The host picks one with
  the lobby tabs **Classic · Moonrise · Witching Hour · Custom**; a preset follows the player count as people
  join and leave, and Custom starts from whatever is selected.
  - **Classic** (default): the standard game, mostly wave 1.
  - **Moonrise**: no plain Villagers; adds the Spy (7+), Protector (9+) and Matchmaker (11+).
  - **Witching Hour**: a Spy in every game, both Jesters from 5, the Wolf Shaman (6+) and Matchmaker (7+),
    and little information until large tables (the Seer only joins at 11).
  Every preset roster passes validation with no warnings (a test enforces it).
- Live validation: role count must equal players + 3. Warn about setups that
  give no possible wolves, more than half wolves, Siblings without their pair,
  etc.
- The room keeps the host's preset or custom roster between rounds (not across server restarts).

---

## 4. Information design (role panels)

- **Every role in the current roster** has a card you can tap anywhere: in the
  lobby, on the day screen, on the table screen. Tapping opens a panel with:
  - ability text (short version + exact rules)
  - wake position (e.g. "Wakes 5th of 9") and a mini night-order strip that
    highlights it
  - team and win condition
  - interactions ("If your card is swapped, you join the team of your new card
    but you already acted as the Seer")
- **Night order view**: every role in this game's roster in wake order. It
  shows which roles are in the game, not who holds them.
- **Your own card**: slide to peek, released = hidden. The day screen shows your
  *starting* role and what you saw at night ("You looked at Sam: Werewolf"), so
  nobody has to remember it.

---

## 5. Night phase mechanics

- **Steps are generated from the roster**, not from who is playing. A role
  that's in the center still gets its step, so the step lengths leak nothing.
- **Fixed minimum duration** per step (default 8s, max 25s before the host gets
  a "nudge/skip" button). Steps don't end early when the actor finishes.
- **Decoy prompts**: non-actors get a prompt of the same shape ("Tap any two
  cards to keep the night quiet"). Taps are discarded and never logged as
  actions.
- **Actor prompts** show results inline after acting ("Card 2 is the Seer").
- **Seating ring**: the host arranges players in a circle in the lobby
  (drag-and-drop on the host's phone or on the table screen). It sets the
  table-screen layout and the direction the Weathervane's wind moves cards.
  Seat order is clockwise.
- **Disconnects during the night**: the step waits. After the minimum time the
  host can force the step ("No action taken" goes in the log).

---

## 6. End-of-game review

Three views, generated from the event log:

1. **Replay**: a ring of player cards plus the 3 center cards. Step through
   the night (or auto-play); each step animates the cards that moved and
   highlights the ones that were looked at.
2. **Card table**: Player | Starting card | Final card | Voted for | Died | Won.
3. **What each person knew**: choose a player and see exactly what their phone
   showed them at night. Good for catching lies ("you never looked at my card").

**Share**: render the card table + outcome as a PNG on the phone (client-side,
no upload) to send to a group chat.

Only night events and the vote results are logged. Day discussion isn't.

---

## 7. Architecture

### Stack

| Layer | Choice | Why |
|---|---|---|
| Rules engine | **C# class library** (`Nightglass.Engine`), deterministic, no I/O | Your preferred language; records + pattern matching suit a rules engine; easy to test thoroughly. |
| Server | **ASP.NET Core + SignalR** (.NET 10 LTS) | SignalR handles WebSockets, reconnects and groups (one per room) for us. |
| Frontend | **Blazor WebAssembly**, served as static files by ASP.NET | All C#. Server stays authoritative; the client renders projections only. |
| Storage | **None in v1**, everything in memory | No accounts, no history. A restart ends running games (agreed). |
| Tests | xUnit + seeded random-game simulations | Invariants: cards are conserved, a player never receives an event they shouldn't see. |
| Deploy | One Docker image (multi-stage dotnet publish) | `docker run -p 8080:8080 nightglass` |

**Frontend: Blazor WebAssembly (agreed).** All C# end to end. Blazor Server
was rejected because phone screen locks kill its live connection. The client
receives only its own projection (never the game state) and sends commands.
Animation is CSS; slide-to-reveal may need a few lines of JS interop. DTOs live
in a shared `Nightglass.Contracts` project used by server and client.

### Engine shape (as built, milestone 1)

```
Game.Create(setup, seed) ─► game.Execute(Command) ─► Accepted(Event[]) | Rejected(reason)
```

- `Game` is a deterministic aggregate: no I/O, no clock, its own seeded RNG
  (SplitMix64, stable across .NET versions). Same setup + seed + command log ⇒
  same events (`Game.Replay`). Bug reports become test cases.
- **Commands**: `ChoosePlayers`, `ChooseCenter`, `PickpocketDecide`,
  `Acknowledge`, `Pass`, `SelectVote`, `LockVote` (from phones) and
  `AdvanceNight`, `ForceAdvanceNight`, `StartVoting`, `CloseVoting` (from the
  server's timers/host). Validated against the current step and the player's
  *starting* role.
- **Events** each carry a **visibility**: `Public`, `Private(seats)` or
  `Hidden`. Everything becomes visible when the game ends.
- **Projection**: `VisibleEvents(seat)`, `PublicEvents()` (table screen),
  `GetPrompt(seat)` (real or decoy). These are the only things the server sends
  to clients, which is how §1.3 is enforced.
- **Mimic**: the Mimic card's effective role becomes the copied role, so
  whoever holds it at the end is that role. The Mimic acts in the copied
  role's step. For roles that move cards (Pickpocket, Meddler, Sleepwalker) it
  acts after the original, so the order of moves is well defined.
- **Review**: `Review.NightFrames` (card positions after each night event, for
  the replay), `Review.Table`, `Review.WhatTheyKnew(seat)`.
- **Self-votes are not allowed** (default; easy to flip).
- **Tests**: per-role scenarios plus 2,000 random bot games per run, checking
  that cards are conserved, outcomes are consistent, replays are deterministic
  and the replay ends in the final positions.

### Server shape

- `RoomManager`: many rooms at once (4-letter codes). A room closes when the host closes it, when the last
  player leaves, or 2h after the last phone disconnected (a connected phone keeps it alive however long the
  break; a TV left on doesn't). Phones are sent home, paired TVs go back to "waiting", other table screens
  say the room closed, and the code stops working.
- `GameHub` (SignalR): one group per room, plus per-connection private pushes
  of the player's projection.
- **Reconnect**: on join, the server issues a seat token stored in
  `localStorage`. Reloading or relocking the phone puts you back in your seat.
- **Host**: the first player to join; can hand host to someone else. Powers:
  start, pause, restart, kick/replace, edit roster between rounds, force a
  stalled step, adjust timers.
- **Table screen**: `/table/{code}`. A read-only connection that receives the
  public projection only.
- Timers run server-side. Clients render the countdown from a deadline
  timestamp (no drift).

### Dev bots

`/dev` mode only: fill empty seats with bots that take random legal actions
and vote randomly, so a 10-player game can be tested alone in one browser
(with a seat switcher). The same bots drive engine simulation tests (thousands
of random games checking the invariants).

### Repo layout

```
src/Nightglass.Engine/        rules, roles, win resolution (no ASP.NET dependency)
src/Nightglass.Server/        ASP.NET Core host, SignalR hub, rooms, timers
src/Nightglass.Contracts/     DTOs shared by server and client
src/Nightglass.Web/           Blazor WebAssembly app (phone + table screen)
tests/Nightglass.Engine.Tests/
docs/                         this file, FUTURE.md
Dockerfile
```

---

## 8. Visual direction

- **Mood**: a village at night. Deep ink-blue/near-black background, soft
  film grain, a faint moon glow that dims as the night progresses and warms
  to dawn on the day screen.
- **Type**: an elegant serif for role names and headings (e.g. Fraunces or
  Cormorant), a clean sans for rules text.
- **Team colours**: Village = candle amber, Wolves = blood crimson, Solo =
  violet. Always paired with an icon so colour isn't the only cue.
- **Cards**: typographic cards: role name, a simple line icon, a team border.
  CSS 3D flip for reveals.
- **Motion**: the View Transitions API between phases; card swap/flip
  animations in the replay; vote reveal as a quick staggered flip. Every
  animation is under ~600ms, skippable, and honours `prefers-reduced-motion`.
- **Mobile first**: one-hand reach (actions in the bottom third), large tap
  targets, works on small phones in portrait. The table screen is a separate
  landscape layout.

---

## 9. Hosting

- Buy a domain (use the game's own name, not a trademarked one).
- **Recommended: Cloudflare Tunnel** from the home server. HTTPS is automatic,
  no ports are opened on your router, your home IP stays hidden, and WebSockets
  work through it.
- Alternative: Caddy as a reverse proxy with automatic Let's Encrypt
  certificates (needs ports 80/443 forwarded).
- No password: room codes are enough. Basic rate limiting on room creation.

---

## 10. Milestones

1. ✅ **Engine core**: state, commands, events, wave-1 roles, win resolution,
   projection, simulation tests. *No UI.*
2. ✅ **Server**: rooms, SignalR, reconnect, timers, host powers, dev bots.
   `Room` holds all room logic behind one lock (tested against a fake clock);
   `GameHub` is a thin transport; `RoomTicker` drives timers/bots every 250ms.
   Every change pushes each client a full `PlayerView`/`TableView`
   (`Nightglass.Contracts`); there are no deltas to get out of sync.
3. ✅ **Phone UI** (Blazor WebAssembly, hosted by the server): join → lobby →
   reveal → night (with decoys) → day → vote → result, role panels, host sheet,
   auto-reconnect + rejoin token. Verified end to end in a headless phone browser.
   Known trade-off: in the Werewolf step a lone wolf (center pick) and paired
   wolves (acknowledge) have different screens; the decoy can only match one.
   **Testing layers**: engine scenarios per role + a Mimic × every-role matrix +
   2,000 random games per run; server room logic on a fake clock + real
   SignalR; **UI tests (bUnit)** render the real `RoomPage` against a real
   `Room` (no network) with a known deal: one test per role, the Mimic copying
   every role, day/vote/results, and a check that every private event has
   wording. New UI bugs get a regression test here first.
4. ✅ **Table screen** _(built: `/table/{code}`: join QR served by the server at `/qr/{code}.svg`, seats ring, night step + sinking moon, day timer + roster + night order, live lock-in ticks without revealing votes, dawn reveal in beats: votes → tally → deaths incl. Hunter chain → verdict → final cards, with Skip; forwarded headers so QR links use the public https host behind a tunnel. **TVs**: `/tv` shows a 4-digit pairing code; the host enters it in the lobby ("Show on a TV") and the TV then follows whichever room that phone hosts, across reloads. No accounts: the phone holds a secret owner key, the TV stores only its hash; "Unpair all TVs" rotates the key. Table screens keep the display awake (Wake Lock), hide cursor/controls when idle, offer Fullscreen (or F), and the app is installable to the home screen; a device used as a TV opens straight to `/tv`.)_ + vote reveal and death-chain animations.
5. ✅ **Review** _(built: results have three tabs. **Summary** (verdict, everyone's cards start → final, votes, center, your night, session scores) with **Share results as an image**: drawn on a canvas in the browser, nothing uploaded, handed to the share sheet or downloaded. **Replay**: the deal, every night action as a one-line on-screen caption (no audio) from everyone's point of view ("P0 (Mimic, as Seer) looked at P3's card: Werewolf."), then dawn; cards slide when swapped and glow when looked at; step, play/pause, tap the board to advance. **Who knew what**: pick any player and see exactly what their phone showed. The TV offers **Replay the night** (auto-play, TV-sized) once the dawn reveal finishes.)_
6. ✅ **Polish** _(built: Docker image (multi-stage, non-root, ~80 MB RAM at runtime) + `docker-compose.yml` with a Cloudflare Tunnel to your own domain; `docs/DEPLOY.md` and a README. Verified by building the image and playing full games, the review and TV pairing against the container. Fixed a production-only bug: the published `index.html` kept its unfilled build placeholders, so the page never started; it now loads the plain `blazor.webassembly.js`. Security headers incl. a CSP (Blazor needs `'wasm-unsafe-eval'`). Optional `Site:PublicUrl` for the join QR. Small-phone (iPhone SE) pass: result tabs no longer wrap; on phones with 7+ players the replay shows role icons with a key instead of cramped names. Setup presets and validation were already in place from milestone 1.)_
7. ✅ **Wave 2 roles** _(built: Spy, Wolf Shaman, Apprentice Jester, Matchmaker, Protector, with rules
   panels, icons, 3D models, replay captions, and the dawn reveal showing bond deaths and Protector saves)_.
8. **Wave 3** _(started: the Weathervane)_.
