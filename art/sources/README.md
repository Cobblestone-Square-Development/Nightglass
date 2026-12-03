# Source models

Generated or hand-made models that a role script in `art/roles/` builds on. The scripts fit them to the role model
rules (`art/README.md`), so these files can be larger than the budget.

| File | Used by | Where it came from |
|---|---|---|
| `witch.glb` | `roles/seer.py` | The witch from the character turnaround sheet, a second generation of it (3 December 2026: cleaner face and seams, purple robes), provided as a 500,000-triangle model with three 2048 px textures (colour, bump, shine). Cut to 25,000 triangles in Blender (Decimate, collapse), keeping the textures: 12,000 left specks along the texture seams on the face. 6.8 MB. |

The full 500,000-triangle model isn't in this repository (22 MB). To cut it down again:

```bash
blender -b --factory-startup --python-expr "import bpy; bpy.ops.import_scene.gltf(filepath='full.glb'); o=[o for o in bpy.data.objects if o.type=='MESH'][0]; m=o.modifiers.new('R','DECIMATE'); m.ratio=25000/500000; bpy.context.view_layer.objects.active=o; bpy.ops.object.modifier_apply(modifier='R'); bpy.ops.export_scene.gltf(filepath='art/sources/witch.glb')"
```

Before shipping a generated model, check the generator's terms for commercial use of what it makes.
