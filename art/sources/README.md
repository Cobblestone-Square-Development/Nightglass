# Source models

Generated or hand-made models that a role script in `art/roles/` builds on. The scripts fit them to the role model
rules (`art/README.md`), so these files can be larger than the budget.

| File | Used by | Where it came from |
|---|---|---|
| `witch.glb` | `roles/seer.py` | The witch from the character turnaround sheet, a second generation of it (3 December 2026: cleaner face and seams, purple robes), provided as a 500,000-triangle model with three 2048 px textures (colour, bump, shine). Cut to 25,000 triangles in Blender (Decimate, collapse), keeping the textures: 12,000 left specks along the texture seams on the face. 6.8 MB. |
| `villager-girl.glb` | `roles/villager.py` | The village girl from the low-poly cast (`art/turnarounds/villager-front.png` and `-back.png`), generated with fal's Rodin Gen-2.5 fast (3 December 2026: Gen-2.5-Low, Shaded, 10K Triangle, lighting removed from the texture): about 9,700 triangles and one 2048 px colour picture shown unlit. The role script makes it lit and halves the picture. 0.7 MB. |
| `villager-guy.glb` | `roles/villager-2.py` | The bearded villager from the low-poly cast, generated with fal's Rodin Gen-2.5 fast from his front, side and back pictures (`art/turnarounds/villager-2-*.png`, 3 December 2026: Gen-2.5-Low, Shaded, 10K Triangle, lighting removed from the texture). The side view gives his face real depth. 0.7 MB. |

The full 500,000-triangle models aren't in this repository (over 20 MB each). To cut one down again:

```bash
blender -b --factory-startup --python-expr "import bpy; bpy.ops.import_scene.gltf(filepath='full.glb'); o=[o for o in bpy.data.objects if o.type=='MESH'][0]; m=o.modifiers.new('R','DECIMATE'); m.ratio=25000/500000; bpy.context.view_layer.objects.active=o; bpy.ops.object.modifier_apply(modifier='R'); bpy.ops.export_scene.gltf(filepath='art/sources/witch.glb')"
```

Before shipping a generated model, check the generator's terms for commercial use of what it makes.
