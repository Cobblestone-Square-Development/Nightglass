# Role models

Each role is a small animated 3D model, built by a Python script that runs inside Blender. The scripts
write glTF binaries to `src/Nightglass.Web/wwwroot/models/<role>.glb`, which the web app loads.

## Build

Needs [Blender](https://www.blender.org/) 5.3 or later on your `PATH` (`brew install --cask blender`).

```bash
blender -b --factory-startup -P art/build.py                      # every role
blender -b --factory-startup -P art/build.py -- --roles seer      # one role
blender -b --factory-startup -P art/build.py -- --previews        # also render art/previews/<role>.png
```

The previews are a strip of four frames across the loop, lit like a night table. They aren't committed.

## Drawing character pictures with fal

`generate_pictures.py` draws a character's front and back pictures with FLUX.2 [pro] edit on fal
(`fal-ai/flux-2-pro/edit`), from prompts that follow the character art rules. The front is drawn with the game's
existing pictures attached for style, then the back with that front attached, so both show the same figure. The
pictures land in `turnarounds/flux/` for review; copy a pair up into `turnarounds/` once it passes the rules'
checklist. Each picture costs about $0.06 to $0.08.

```bash
python3 art/generate_pictures.py --connect                # once: approve in the browser; the key goes to art/.env
python3 art/generate_pictures.py --dry-run                # the prompts and the cost, nothing sent
python3 art/generate_pictures.py                          # draw every character in the script
python3 art/generate_pictures.py --roles witch --force    # draw one again (billed again)
```

Only Python's standard library is needed. Submitted requests are remembered in `art/.fal/` (git-ignored), so an
interrupted run waits for them instead of paying twice.

## Layout

| Path | What |
|---|---|
| `kit.py` | Shared pieces: materials, primitives, the plinth every role stands on, looping animation, export. |
| `roles/<role>.py` | One file per role: `TEAM` (its colour) and `build()`. |
| `build.py` | Builds roles, exports `.glb`, renders previews. |
| `figure.py` | Shared steps for roles built on a generated model: load, fit to the rules, material, idle loop. |
| `fal.py` | fal access for the scripts here: the key, the sign-in, the request queue. |
| `generate_models.py` | Generates characters' 3D figures with fal's Rodin from their front, side and back pictures, into `sources/` (see the script). |
| `generate_pictures.py` | Draws characters' front and back pictures with fal (see above). |
| `make_turnarounds.py` | Cuts each character's front, side and back pictures (`turnarounds/`) from the three-view sheets. |
| `make_cards.py` | Cuts each role's card picture (`wwwroot/cards/`) from the clear cast sheets. |
| `turnarounds/` | Front and back pictures of each character; `turnarounds/flux/` holds new ones for review. |
| `sources/` | Generated or hand-made models a role builds on (the Seer's witch, the two Villagers). |

## Making or replacing a model by hand

A `.glb` made in Blender by hand works as long as it follows the same rules:

- **Ground and size:** the model stands on the origin, its base at height 0, and fits inside a cylinder
  0.65 wide (radius) and 1.4 tall. Front faces −Y in Blender (towards the viewer).
- **Animation:** every animation loops in exactly 4 seconds (96 frames at 24 fps, frames 0–96, with the last
  frame matching the first). The game plays every clip in the file together, on repeat.
- **Team colour:** the material named `Team` may be re-tinted by the game, so use it for team-coloured trim.
- **Budget:** players load models over Wi-Fi, so detail wins over size: up to ~6 MB per file and 2048 px textures
  (colour, bump and shine). Simple procedural roles stay small on their own.
- Transform animation (move, rotate, scale) only. Animated lights and material values aren't exported.

Every role has a model. A new role needs `art/roles/<role>.py` and an entry in
`src/Nightglass.Web/Services/RoleModels.cs`; a test checks the two agree.

A role can have more than one look: `roles/<role>-2.py` builds `<role>-2.glb`, and so on. Add the count to `Looks` in
`RoleModels.cs` and `LOOKS` in `scene/src/table.js`; each seat always gets the same look. The Villager has two.
