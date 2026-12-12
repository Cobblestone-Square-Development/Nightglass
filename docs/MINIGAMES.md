# Night mini games

In a One night game on the web, a phone that isn't up shows small games under "Stare at your phone it's night time",
so everyone has a reason to be tapping. They're deliberately unexplained and a bit silly.

## Rules

- Nothing from a game goes to the server.
- C# and CSS only, no new JavaScript.
- It's a dark room: keep it dim, and there's no sound.
- No scrolling on a 375×667 screen. Narrower phones exist, so avoid fixed widths over about 270px.

## Where things are (`src/Nightglass.Web/`)

| File | What's in it |
|---|---|
| `Services/NightGames.cs` | One plain class per game, plus `NightGamesState`, which holds them all |
| `Components/NightGames.razor` | One `case` per game, the name card, the menu and the footer |
| `Components/NightScreen.razor` | Swaps between the games and your night action |
| `wwwroot/css/app.css` | `ng-` classes for the games, `slot` for the slide between games and choices |

Tests are in `tests/Nightglass.Web.Tests/NightGamesTests.cs`.

## The games

The number is the menu position; the code uses it minus one.

| # | Menu name | Class | In short |
|---|---|---|---|
| 1 | Hand cricket | `HandCricket` | One wicket each, then a chase |
| 2 | RPSLS | `HandShapes` | Rock paper scissors lizard Spock |
| 3 | Card trick | `CardTrick` | Your card disappears |
| 4 | Hangman | `Hangman` | No word is chosen, so you can't force it |
| 5 | Tap counter | `TapPace` | A made-up, moving "average" |
| 6 | Pet rock | `PetRock` | Mostly does nothing. 1 in 100 per pat brings a friend |
| 7 | The button | `TheButton` | It asks you not to |
| 8 | Fortune teller | `FortuneTeller` | Hold your thumb down |
| 9 | Customs | `Customs` | Let them in or don't; you're judged either way |
| 10 | Sheep | `SheepCount` | Some are not sheep |
| 11 | Stop at 10.00 | `StopAtTen` | The clock hides after 3 seconds |
| 12 | Circle | `CircleTrace` | Draw one, get scored |
| 13 | Odd one out | `OddOneOut` | One letter is tilted |
| 14 | Higher or lower | `HigherLower` | 1 to 100 |
| 15 | Simon | `Simon` | Copy the pattern |
| 16 | Nim | `Nim` | 21 flags, take 1 to 3, last flag wins |
| 17 | Bubble wrap | `BubbleWrap` | Some bubbles refuse |
| 18 | Staring contest | `StaringContest` | It gives up and compliments you |
| 19 | Terms and conditions | `Terms` | The only button is accept |

## Adding a game

1. Write its class in `NightGames.cs`. Take `Random`, `TimeProvider` and a `changed` callback as needed, so tests can
   control chance and time.
2. In `NightGamesState`: create it, expose it, add its name to the end of `Names` and bump `Count`.
3. Add a `case` in `NightGames.razor`, wrapped in `<div class="ng-box">`.
4. If it runs against a clock or a held finger, give it an `Interrupt()` and call it from
   `NightGamesState.Interrupt()`, so it doesn't carry on unseen when your turn arrives.
5. Add tests, and update the `"n / 19"` strings in the existing ones.
6. Add a line under **Unreleased** in `CHANGELOG.md`.

Don't reuse the `.choice`, `.panel` or `.reveal-line` classes; they belong to the real night screen.

**Removing or reordering games** shifts positions: renumber the `case`s, and check the tap counter's refresh
(`Games.Open == 4`) and the menu positions the tests click.

## Trying one

```bash
ASPNETCORE_ENVIRONMENT=Development dotnet run --project src/Nightglass.Server --urls http://127.0.0.1:5099
```

Host a One Night game, then ☰ → Party → **Add a bot (dev)** until there are 3 players, tap **Deal**, then **Continue**. Games
show while it isn't your turn.

## iOS

The iPhone port is a separate copy of the logic ([#28](https://github.com/Cobblestone-Square-Development/Nightglass/pull/28)),
so a change here has to be made there by hand. It's currently behind the web version.
