# Source models

Generated or hand-made models that a role script in `art/roles/` builds on. The scripts fit them to the role model
rules (`art/README.md`), so these files can be larger than the budget.

| File | Used by | Where it came from |
|---|---|---|
| `witch.glb` | `roles/seer.py` | The witch from the character turnaround sheet, a second generation of it (3 December 2026: cleaner face and seams, purple robes), provided as a 500,000-triangle model with three 2048 px textures (colour, bump, shine). Cut to 25,000 triangles in Blender (Decimate, collapse), keeping the textures: 12,000 left specks along the texture seams on the face. 6.8 MB. |
| `villager-girl.glb` | `roles/villager.py` | A village girl (headscarf, apron, pinafore), generated with its lighting baked into one 2048 px colour picture shown unlit; the role script makes it lit. 19,500 triangles, used as is. 1 MB. |
| `villager-guy.glb` | `roles/villager-2.py` | A bearded villager (brimmed hat, waistcoat, work coat), generated at 500,000 triangles with 2048 px colour, bump and shine pictures, cut to 25,000 triangles the same way as the witch. The role script halves the bump and shine pictures. 7.8 MB. |

The full 500,000-triangle models aren't in this repository (over 20 MB each). To cut one down again:

```bash
blender -b --factory-startup --python-expr "import bpy; bpy.ops.import_scene.gltf(filepath='full.glb'); o=[o for o in bpy.data.objects if o.type=='MESH'][0]; m=o.modifiers.new('R','DECIMATE'); m.ratio=25000/500000; bpy.context.view_layer.objects.active=o; bpy.ops.object.modifier_apply(modifier='R'); bpy.ops.export_scene.gltf(filepath='art/sources/witch.glb')"
```

Before shipping a generated model, check the generator's terms for commercial use of what it makes.
