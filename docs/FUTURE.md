# Future features (parked)

Ideas that came up during design and are deliberately out of v1. See
[DESIGN.md](DESIGN.md) for what's in scope.

## Gameplay & rules
- **Configurable center card count** (fixed at 3 in v1).
- **Dropped wave 2 ideas**, if they come back: Guardian (ward a card from looks and moves), Hermit (wins
  alive with no votes; needs a harder condition).
- **More wave 3 roles**: seating-dependent roles beyond the Weathervane
  (neighbour swaps, neighbour-based teams). See DESIGN.md §3.
- **Weathervane art**: its card picture and 3D figure (it shows its icon until then).
- **Themes**: alternate settings beyond the classic village (role names,
  flavour text, palette).
- **Custom / house-rule roles** via config or an in-app editor.

## Players & sessions
- **Long-term stats** across sessions (needs storage, and probably accounts or
  named profiles).
- **Accounts / persistent profiles**.
- **Dedicated moderator host** who doesn't play.
- **Spectator / god view** (live view of everything, for someone sitting out).
- **Saved game history**: browse past games' reviews.
- **Survive server restarts**: persist live room state.

## Experience
- **Tutorial / first-game mode** for new players.
- **Audio narration**, ambient night sounds.
- **Haptics** (vibrate on your night turn).
- **Screen wake lock on phones** during a game (the table screen / TV already
  keeps itself awake).
- **Accessibility pass**: colour-blind palettes, large-text mode.
- **Localisation** (languages other than English).
- **Role illustrations** (commissioned or supplied art) replacing typographic
  cards.
- **Remote play** support (voice-chat groups): would need rethinking the
  table screen and the decoy design.
- **Bots as a player-facing feature** (fill seats), beyond dev-only.

## TV
- **Native TV apps** (Apple TV / tvOS, Android TV / Google TV, Samsung Tizen,
  LG webOS) so the table screen runs on the TV itself with no second device.
  tvOS has no web view, so an Apple TV app means a separate native UI (Swift or
  .NET for tvOS) rendering the same `TableView` / `ScreenView` contracts over
  SignalR. Pairing would reuse the existing `/tv` code flow.
- **Chromecast / AirPlay sender** from the host's phone (cast the table screen
  directly instead of mirroring a second device).
- **Pairing survives a server restart** fully: TVs already remember their
  pairing, but which room the host is in is in memory (the phone re-announces
  on reconnect, so this mostly heals itself).

