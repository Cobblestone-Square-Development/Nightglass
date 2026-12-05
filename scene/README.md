# The 3D table

`/scene/table.html` draws a room's table in 3D: a candlelit room, a stand-in figure for every player, the cards,
and the role that's awake. It watches the room exactly like the table screen does (`WatchTable`), so it only ever
shows public information and is safe on a TV.

The same page is shown by the web app and, in a web view, by the iOS app (`ios/`), so both draw the same scene.

## URLs

| URL | What |
|---|---|
| `/scene/table.html?room=ABCD` | The table for room ABCD, with the room code, phase and timers on top. |
| `/table/ABCD/3d` | Short link to the above (also: "3D table" on the table screen). |
| `…&you=2` | Mark seat 2 as you. |
| `…&embed=1` | Scene and name labels only: the phone apps write their own instructions over it. |
| `…&top=160&bottom=380` | Pixels covered by the page's own UI; the table is framed in the band between. |

The phone apps fill the screen with the scene and update "you" and the insets without reloading: the web app posts
`{ type: 'nightglass:insets', top, bottom }` and `{ type: 'nightglass:you', seat }` to the iframe, and the iOS app
calls `window.nightglassScene.setYou(seat)` and `.setInsets(top, bottom)`.

Your own figure changes into your role's model while it's your turn at night. Only the phone itself knows that, so
it tells its own scene (`{ type: 'nightglass:me', role, awake }`, or `nightglassScene.setMe(role, awake)` on iOS);
the server's table view stays public. At the end every figure changes into its final card. Preview:
`/scene/table.html?demo=1&at=Night&hold=1&you=0&me=Seer`.
| `…&server=https://host` | The page was loaded from elsewhere (the iOS app's bundle): connect to this server's hub, straight over its WebSocket. |
| `/scene/table.html?demo=1` | A scripted game, no server needed. Add `&at=Night` (or `Voting`, `Results`…) to start there and `&hold=1` to stay. |
| `/scene/role.html?role=Seer` | One role's animated model on a transparent background (the iOS app's card). |

## Build

The page loads one bundle, `src/Nightglass.Web/wwwroot/scene/table-scene.js`, built from `src/` here. It's
committed, so the .NET build doesn't need Node. After changing anything in `src/`:

```bash
cd scene
npm install
npm run build
```

## Layout

| Path | What |
|---|---|
| `src/main.js` | The page: reads the URL, connects to the hub as a table watcher (or plays the demo), draws the words. |
| `src/table.js` | The scene: room, lights, table, cards, stand-in figures and their poses for each phase. |
| `src/art.js` | Procedural textures and geometry (wood, stone, rug, sky, card art). |
| `src/text.js` | Player-facing words, matching `src/Nightglass.Web/Services/Text.cs`. |
| `src/demo.js` | The scripted game for `?demo=1`. |

## Stand-in figures

Every seat uses one stand-in model, `wwwroot/scene/standin.glb` (built by `art/standin/build_standins.py` in
Blender), recoloured per seat. Seats never look different by role. To swap in final character art, replace that
file with a rigged glTF that uses the same bone names (`hips`, `spine`, `chest`, `neck`, `head`,
`upper_arm.L/R`, `forearm.L/R`, `hand.L/R`, `thigh.L/R`, `shin.L/R`, `foot.L/R`), stands on the origin facing −Y
in Blender, and is about 1.9 units tall.

## Without WebGL 2

three.js needs WebGL 2. Where it's off (Mullvad and Tor Browser turn it off; some old phone web views lack it) the page
shows the words on a plain night backdrop with a note. Opened on its own (not inside a room or the iOS app) it also links to the 2D table
(`/table/CODE`). Preview it in Chrome started with `--disable-webgl`.

## Performance

On phones the scene drops the candle's shadow and multisampling, renders bloom at half
resolution, and lowers its resolution further if the frame rate falls below 40 fps.
