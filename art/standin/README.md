# Stand-in characters

`build_standins.py` builds the placeholder people for the 3D table (`scene/`): one shared, rigged base body with
swappable outfits (Villager, Pickpocket, Jester). Only the Villager is used in the game: every seat is the same
figure in a different colour, so the table never hints at roles.

```bash
python3 -m pip install bpy                     # or run it with Blender itself:
python3 art/standin/build_standins.py          # blender -b --factory-startup -P art/standin/build_standins.py
cp art/standin/out/villager.glb src/Nightglass.Web/wwwroot/scene/standin.glb
```

These are stand-ins until the final character art lands. Replacements must keep the bone names listed in
`scene/README.md`.
