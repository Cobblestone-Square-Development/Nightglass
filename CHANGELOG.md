# Changelog

All notable changes to Nightglass are recorded here. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and versions follow
[Semantic Versioning](https://semver.org/spec/v2.0.0.html).

Add entries under **Unreleased** as you go (Added / Changed / Fixed / Removed). `scripts/release.sh` turns
that section into the next version.

## [Unreleased]

## [1.5.0] - 2026-12-12

### Added

- **Night mini games** (web, One night): when it isn't your turn, the phone says "Stare at your phone it's night
  time" and offers hand cricket, rock-paper-scissors-lizard-Spock, a card trick, an impossible hangman and a tap
  counter, so everyone has a reason to be tapping. They run only on your phone.
- **Ten more night mini games** (web, One night): a pet rock, a button, a fortune teller, a customs
  officer, sheep counting, stop the clock at 10.00, circle drawing, odd one out, higher or lower, and Simon. Arrows
  step through the games; tapping the number lists them all.
- **Four more night mini games** (web, One night): Nim, bubble wrap, a staring contest, and terms and conditions. The
  pet rock may also invite a friend.
- **Night games menu** (web, One night): tapping the number opens a menu of named games. Tap a name to play it, tick
  boxes to make a shortlist, and "random" picks from the shortlist (or any game if none are ticked). The arrows
  stay inside the shortlist too. Each game has a name card that opens the menu too. Each night you start on a random one, and 🎲 rolls another. When your
  turn comes, "It's your turn" shows over your game before your choices slide in; after you act you slide back to
  the same game. Taps are ignored while things move, and anything running against the clock starts over.
- **Night games fixes** (web, One night): Simon's pads light when you touch them; hand cricket shows your number in amber and
  theirs in violet; rock paper scissors lizard Spock is now you-versus-them with five labelled buttons and says who beat
  whom; the games menu has more room between its rows.

## [1.4.0] - 2026-12-06

### Added

- **The TV plays the end of the game too:** the build-up the phones get after the last vote (the vote is over, the
  tally, each card turned, who won) plays by itself on the table screen and over the 3D table, larger for reading
  across the room, then the results. » skips it on a laptop.

### Changed

- **The 3D table has a TV mode with no shadows** (`mode=tv`, or `shadows=on|off` either way). The TV's 3D table uses
  it: a third of the drawing work per frame, for a TV's weaker graphics.

## [1.3.2] - 2026-12-05

### Fixed

- **The role figures are coloured in again on deployed servers.** The security header stopped Chrome and Firefox
  from loading the pictures inside the role models, so they showed as plain grey shapes. It allows them now
  (`connect-src 'self' blob:`).

## [1.3.1] - 2026-12-05

### Fixed

- **The 3D table shows in rooms again on deployed servers.** The security header blocked the room page from
  showing its own table (`frame-ancestors 'none'`), so phones saw an empty background. It's `'self'` now.
- **Browsers without WebGL 2 get a message, not a blank screen.** Mullvad, Tor Browser and some phone web views
  can't draw the 3D table: they now see a night backdrop that says so, with the words on top, and the table
  screen links to the 2D table. The game itself was never affected.

## [1.3.0] - 2026-12-04

### Added

- **Classic dawn plays the kill**, like the vote: "The night is over", then "The Werewolves killed …" over their card,
  face down, as three claw marks slash across it and it goes dark (or "Nobody was killed"). Web and iOS.
- **3D table** at `/scene/table.html?room=CODE` (or `/table/CODE/3d`, or "3D table" on the table screen): every
  player at a candlelit table as a stand-in figure. They sleep through the night while the waking role's model
  turns above the candle, lanterns light as votes lock, and the cards flip at dawn. Public information only, so
  it's safe on a TV. `?demo=1` plays a scripted game without a server.
- **iOS app** (`ios/`, SwiftUI): create or join a room, the lobby, your card, the night's prompts, the day, the
  vote and the results, with the 3D table above. Roster presets and the wave 2 roles included. The 3D pages and
  every role model ship inside the app, so nothing is downloaded but the live game. It talks to the same server;
  no server changes needed.
- **The Seer is the witch** from the character sheet: a generated model (`art/sources/witch.glb`) fitted onto the
  plinth by `art/roles/seer.py`, swaying in her 4-second idle, at full detail (12,000 triangles, 2048 px
  textures). She shows wherever the Seer's model does. Role models may now be up to ~6 MB.
- **Classic Werewolf**, a second game mode the host picks in the lobby: Werewolves and Villagers over many nights
  and days. While the wolves choose a victim, everyone alive answers a night question about the players (a new one
  each night, like "Who would keep a straight face while eliminating someone?"); dawn shows who died and the
  anonymous tally for the village to talk over. A tied vote gets one revote between the tied; a second tie spares everyone. Roles stay
  hidden until the end. On the web, iOS and the 3D table (`?demo=1&classic=1` previews it). Rules in
  `docs/DESIGN.md`.

### Changed

- **Role figures are back at the table:** your figure becomes your role on your own phone as the night begins and stays it through every turn, and everyone's becomes their final card at the end, all at the villagers' scale.
- **Every role has a generated figure** at the table, from its front, side and back pictures (Rodin, via `art/generate_models.py`), in place of the stand-in props: the Gravedigger, Night Watch, Pickpocket, Meddler, Sleepwalker, Mimic, Hunter, Protector, Matchmaker, Sibling, Spy, Werewolf, Wolf Shaman, Henchman, Jester and Apprentice Jester. A figure holding something is described in its pose, so it isn't given an extra hand.
- **Generated figures:** regenerated from their front, side and back pictures: the Gravedigger.
- **The Seer is regenerated** from her front, side and back pictures, with a proper face, hair and back.
- **The candle burns at night again** and goes out by day.
- **No "Start now" for the host.** Waiting for everyone's Continue, or for everyone to call the vote, has no
  shortcut on the web or on iOS.
- **Menus and sheets have ← Back at the top** in place of Done / Got it / Close at the bottom. From a sheet opened
  from the ☰ menu, Back returns to the menu. On a computer the ☰ menu and its sheets open as a panel down the
  right-hand side instead of a popover and a bottom sheet. Phones keep the dropdown and bottom sheet.
- **Pale stone walls by day**: the room's haze thins and lightens and the walls and floor turn a warm pale stone,
  so the room no longer fades to black in daylight.
- **Softer light at the table**: the candle is unlit (no flame or glow at the centre), and by day the shadows soften,
  the table's varnish stops shining and a soft light fills the room so its walls and floor show. The dust in the light
  from the window stays.
- **An eliminated player only darkens**: their figure keeps its size and stands as it was, much darker, instead of
  sinking and slumping.
- **Daytime looks like daytime**: during the talk, the vote and the dawn reveal the window shows a blue sky with the
  sun and clouds over the rooftops, daylight comes in warm through the window, and the room's lamps and glow step back
  so the table isn't glaring. Night is unchanged. The text over the window has a shadow so it reads against the sky.
- **Figures generated straight from the API**: `art/generate_models.py` sends a character's front, side and back
  pictures to fal's Rodin with the art rules' settings and saves the model into `art/sources/`. The village girl is
  regenerated with it, so her face has depth in profile too. Still 0.4 MB.
- **The bearded villager has a face in profile**: regenerated from his front, side and back pictures, so his nose,
  brow and beard have depth instead of a flat face under the hat. Still 0.4 MB.
- **A side view of every character**: each character now has a front, a side and a back picture
  (`art/turnarounds/`), cut from new three-view sheets by `art/make_turnarounds.py`, so the 3D generator gets the depth
  of the face instead of guessing it.
- **New villagers in the low-poly style**: the girl and the bearded villager are regenerated from the new cast
  pictures (fal's Rodin Gen-2.5 fast, about 9,700 triangles), each now 0.4 MB in the game (the bearded villager was
  4.9 MB). The table demo takes `&players=3` to `12` to preview a fuller table.
- **The cards show the characters**: the card you're dealt, the cards turned over at the end and the cards on the
  table now show the role's character above its name, on the web, on iOS and at the table (a Villager's card shows
  the look their seat has at the table). The card's words are one centred column: the team label no longer drifts
  right, and its letter spacing no longer pushes it off centre. Pictures in `wwwroot/cards/`, cut by
  `art/make_cards.py`.
- **New character pictures for every role**, in one low-poly style: a front and a back of all 17 roles' characters
  plus the Villager's two looks, cut from five cast sheets and enlarged to 900 px (`art/turnarounds/`), ready for
  generating the 3D figures.
- **A smaller table that fits the new characters**: every seat now has room for a figure 0.75 as wide as it is
  tall (the widest new character is 0.72, arms out), at any number of players. Up to 9 players the table is 0.82 of
  its old size and everyone stands closer, with the camera in by as much; from 10 players it grows back to full size
  as the seats move out, so nobody stands far back from it.
- **Drawing character pictures with fal**: `art/generate_pictures.py` draws a character's front and back with
  FLUX.2 [pro] edit, from prompts that follow the character art rules, starting with the Werewolf and the witch.
- **The people at the table are the new villagers** instead of the old stand-in: the girl and the bearded villager
  take turns by seat, playing their idle loop, glancing around, nodding forward at night and slumping (darkened) when
  dead. The stand-in is only a fallback if they can't load, and the loading screen waits for them.
- **The Villager has two looks**: a village girl and a bearded villager, both generated models replacing the
  cottage. Each seat always gets the same one, so two Villagers at a table don't look alike (`RoleModels.Path(role,
  seat)`, `LOOKS` in the table scene).
- **A new Seer model**: the second generation of the witch from the character sheet, with a cleaner face and
  seams and purple robes, cut to 25,000 triangles with its 2048 px textures (`art/sources/witch.glb`).
- **Classic night questions have a Submit button**: tap a name, then Submit. Then "Waiting for other players".
- **The result build-up goes at your pace**: ‹ back, › next, » skip to the table. Short lines move on by themselves;
  the tally, each turned card and who won stay up until someone taps ›.
- **The result builds up after the vote** (web and iOS): "The vote is over", then who the players voted to kill
  with the tally (who voted for whom), then each dead player's card turned over ("Cleo was…" → Werewolf, with what
  they were dealt if it changed), any Hunter or Matchmaker deaths and Protector saves, then who won. Then back to
  the table. Tap to move on a beat, or Skip. In classic, each day's vote gets the tally and who's out (cards stay
  hidden), or the revote; the end of the game turns the last card over.
- **What happened is plain bullet points**, appearing one by one: the deal, each turn of the night (with where any
  moved card ended up), the vote, and the end. It opens from the bar after the build-up. The server sends it as
  `ResultInfo.Story` (headed sections) and classic votes as `ClassicInfo.LastVote`.
- **☰ menu instead of the i button** (web and iOS): How to play (plain steps for both games, with what to do right
  now), Roles (team, what it does, how it wins), Night order (numbered; the role awake now is marked) and Party
  (players, invite, host controls, leave). Home has the same menu with How to play and All roles.
- **The bottom bar holds only your card and your actions**, and bounces (its edge glowing) on your turn until
  you've acted. Not your turn shows just the title.
- **Classic: one Werewolf chooses each night**, taking turns; they tap a name and confirm with "Kill X". The other
  Werewolves see who's choosing and who they chose.
- **"Waiting for other players"** replaces every count like "4 / 5".
- **Lobby**: only the host sees why the game can't start, behind a red ! next to Deal.
- **The end of a one-night game says what happened**: the bar lists the night, one numbered line per action
  ("Elif (Seer) looked at Ada's card: Night Watch."), then who died and how ("Cleo is voted out."). The full
  review is still a slide up. The server sends the lines as `ResultInfo.Story`.
- **A loading screen while the table loads** (web and iOS) instead of a blank screen.
- **iOS home screen matches the web**: the moon, the two tabs, the room code and name fields, How to play.
- **iOS: the server address is set when the app is built** (`NIGHTGLASS_SERVER` in `ios/project.yml`); the Server
  row on the home screen is gone.
- **The table is closer on phones**, iOS included.
- **Less text**: no tagline on the home screen; no "keep tapping your phone" or "The Werewolves hunt" on the table.
- **The tray is a slightly see-through bar** with a caret to slide it up; the table is a little closer on phones; How to play folds into one row. No more hologram over the candle, and no
  medallions on the carpet.

- **On phones the whole screen is the 3D table**, web and iOS. Only what you need right now is written over it (the
  step, the night question, the clock, who died). The tray at the bottom holds only the choice in front of you;
  slide it up for your card, then **Roles** (every role in the game and what it does) and **Settings** (host
  controls, leaving). The table frames itself in the space between.
- **On a computer the tray sits at the side** of the table, always open; the table frames itself beside it.
- **What you know (?)**: under your card, a ? button opens everything you've learned so far (the card you were
  dealt, what you saw at night, your fellow wolves).
- **The i button** (top right) explains what to do right now, and why: the screens themselves stay bare.
- **A round starts with only your card** (a new Reveal phase): slide to look, then Continue. The night begins once
  every player has; bots are ready on their own, and the host can start without anyone who's slow.
- **Classic: everyone gets their own question** each night, and the Werewolves get none: they only choose who dies.
  The questions are for talking over in the day: the phones only say who the Werewolves killed.
- **How to play** on the home screen (web and iOS): getting started, one night, classic, and every role.
- **Figures can change into their roles** (switched off until every role has its full character model; everyone is
  a generic villager for now): on your own phone your figure would become your role's model while it's your turn at
  night, and at the end everyone's the card they finished with. `ROLE_FIGURES` in `scene/src/table.js`.
- **Clearer turns in one night**: when another role is awake, the line over the table says "Not your turn / Tap
  around" and the bar is empty (except for what you just saw); on your turn it says what to do.
- **Anyone can press Vote now** by day: it shows how many are ready ("3 / 5"), and the vote starts once everyone
  still in has pressed it. The host can still start it straight away. Bots are always ready.
- **Paired werewolves know why there's no card**: their line says they see each other instead of a center card, and
  after the tap the bar says "No center card for you: there's more than one wolf." (A lone wolf still sees one.)
- **Look all the way round the table**: drag to turn the view a full 360°. The table is closer on phones only.

### Fixed

- **Card pictures** no longer spill over the role's name in Safari (phone or laptop), and the character is drawn
  much smaller, with the words centred under it. The iOS card matches.
- iOS: after the phone sleeps or the app is in the background, a connection that silently died is noticed and
  rejoined, so the app no longer stays on the previous round after the host ends the game.
- iOS: the SignalR client compiles (a type nested in a generic function).

## [1.2.0] - 2026-12-01

### Added

- **Animated 3D role models** for every role, on the TV's final cards and in the role panels. They hold still if your device asks for reduced motion, and the role's icon shows instead
  where 3D isn't available. The models are built in Blender from scripts in `art/`.
- **Five new roles (wave 2):** the **Spy** (Village) wakes with the Werewolves, who take it for one of their own;
  the **Wolf Shaman** (wolf team) sees the Werewolves with the Spy picked out; the **Apprentice Jester** knows the
  Jester and wins when they do; the **Matchmaker** (Village) secretly binds two players' cards, so if one card's holder
  dies so does the other's (the bond moves with the cards); and whoever the **Protector** (Village) votes for can't die. The dawn reveal and results show who died
  through a bond and who the Protector saved.
- **Roster presets:** besides **Classic**, the host can pick **Moonrise** (every card does something, with the
  Spy, Protector and Matchmaker) or **Witching Hour** (the most chaotic: a Spy every game, both Jesters, and
  cards on the move), or build a **Custom** roster. Presets adjust to the number of players.

### Fixed

- **Night results no longer vanish:** what your own night action shows you (the Seer's look, a center card, a
  swap, what the Mimic copied…) stays on your phone until you tap **Got it**, even if the night has already moved
  on to the next step or day has broken. Before, acting near the end of a step could flash the result for a split
  second.

## [1.1.0] - 2026-11-30

### Changed

- **New home:** Nightglass now lives at
  [Cobblestone-Square-Development/Nightglass](https://github.com/Cobblestone-Square-Development/Nightglass), and
  images are published as `ghcr.io/cobblestone-square-development/nightglass`. The 1.0.0 and 1.0.1 images stay
  at `ghcr.io/sheilkumar/nightglass` but won't get new versions, so update your `docker run` command or
  `docker-compose.yml` to the new image name.

## [1.0.1] - 2026-11-30

### Changed

- **Smoke-tested images:** every release image is started and checked (health, version, home page and its
  scripts and stylesheets) before it's published.
- **Updated build actions:** the GitHub Actions used for CI and releases are on their current major versions. If
  you run these workflows on your own self-hosted runners, they need runner v2.327.1 or later.

## [1.0.0] - 2026-11-30

### Added

- The first release of Nightglass: a one-night hidden-role party game for 3–12 players in the same room, played
  on phones with a shared TV screen.
- **Roles (wave 1):** Mimic, Werewolf, Henchman, Sibling, Seer, Gravedigger, Pickpocket, Meddler, Sleepwalker,
  Night Watch, Hunter, Jester and Villager, with recommended setups for every player count, setup warnings,
  and a role panel for every role in play including the night order.
- **Night on phones:** every phone gets a prompt every step, with decoys for anyone not acting, so nobody can
  tell who is awake. Paired Werewolves tap a center card blind so their screen matches everyone else's.
- **Slide to reveal** your card and your night, hidden again when you let go.
- **Day timer** (scales with player count, host-adjustable) and a 15-second secret vote with lock-in. Ties kill
  everyone tied; "No one" is a choice. Hunter chains and the Jester resolve as you'd expect.
- **Host controls:** roles, timer, seating, pause, skip a stuck step, start the vote early, hand a seat to a
  reconnecting player, remove players, and transfer host.
- **Reconnects** after a phone locks or loses signal, back into the same seat. No accounts.
- **Table screen for a TV** (`/table/CODE`): join QR code, seats around the table, the night's progress, live
  vote lock-ins, and a dawn reveal (votes, tally, deaths, verdict, final cards).
- **TV pairing** (`/tv`): pair a TV once with a 4-digit code and it follows whichever room you host. Table
  screens keep the display awake, hide the cursor when idle, offer fullscreen, and install to the home screen.
- **End-of-game review:** a step-by-step replay of the night where swapped cards slide and looked-at cards glow;
  "Who knew what" for any player; share the results as an image (drawn on the phone, never uploaded); and
  "Replay the night" on the TV.
- Session scores across rounds.
- **Ending a room:** the host can close the room for everyone from the lobby or the Host menu, at any point.
  Phones go back to the start, paired TVs go back to "Waiting for a game", other table screens say the room has
  closed, and the code stops working. Players can leave from the lobby or the results screen, and a room closes
  by itself when the last player leaves, or 2 hours after the last phone disconnected. A long break with phones
  open never loses the room; a TV left on doesn't keep it open.
- **Self-hosting:** a Docker image for Intel/AMD and ARM at `ghcr.io/sheilkumar/nightglass`, a Docker Compose
  file with a Cloudflare Tunnel, and a deploy guide.
- **Releases:** this changelog, versioned releases with GitHub Release notes, CI on every push and pull request,
  and Dependabot updates. The running version shows on the home screen and at `/health`.

[Unreleased]: https://github.com/Cobblestone-Square-Development/Nightglass/compare/v1.5.0...HEAD
[1.5.0]: https://github.com/Cobblestone-Square-Development/Nightglass/compare/v1.4.0...v1.5.0
[1.4.0]: https://github.com/Cobblestone-Square-Development/Nightglass/compare/v1.3.2...v1.4.0
[1.3.2]: https://github.com/Cobblestone-Square-Development/Nightglass/compare/v1.3.1...v1.3.2
[1.3.1]: https://github.com/Cobblestone-Square-Development/Nightglass/compare/v1.3.0...v1.3.1
[1.3.0]: https://github.com/Cobblestone-Square-Development/Nightglass/compare/v1.2.0...v1.3.0
[1.2.0]: https://github.com/Cobblestone-Square-Development/Nightglass/compare/v1.1.0...v1.2.0
[1.1.0]: https://github.com/Cobblestone-Square-Development/Nightglass/compare/v1.0.1...v1.1.0
[1.0.1]: https://github.com/Cobblestone-Square-Development/Nightglass/compare/v1.0.0...v1.0.1
[1.0.0]: https://github.com/Cobblestone-Square-Development/Nightglass/releases/tag/v1.0.0
