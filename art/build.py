"""Build the role models.

    blender -b --factory-startup -P art/build.py -- [--roles werewolf,seer] [--previews]

Writes src/Nightglass.Web/wwwroot/models/<role>.glb and, with --previews, a strip of frames per role to
art/previews/<role>.png.
"""

import argparse
import importlib
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)

import bpy  # noqa: E402
import kit  # noqa: E402

ROOT = os.path.dirname(HERE)
MODELS = os.path.join(ROOT, "src", "Nightglass.Web", "wwwroot", "models")
PREVIEWS = os.path.join(HERE, "previews")
ROLES_DIR = os.path.join(HERE, "roles")


def all_roles():
    return sorted(f[:-3] for f in os.listdir(ROLES_DIR) if f.endswith(".py") and not f.startswith("_"))


def strip(frames, out):
    """Lay rendered frames side by side in one PNG."""
    import numpy as np
    images = [bpy.data.images.load(f) for f in frames]
    w, h = images[0].size
    sheet = np.zeros((h, w * len(images), 4), dtype=np.float32)
    for i, img in enumerate(images):
        px = np.array(img.pixels[:], dtype=np.float32).reshape(h, w, 4)
        sheet[:, i * w:(i + 1) * w] = px
    result = bpy.data.images.new("strip", w * len(images), h, alpha=True)
    result.pixels = sheet.ravel()
    result.filepath_raw = out
    result.file_format = "PNG"
    result.save()
    for f in frames:
        os.remove(f)


def main():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    parser = argparse.ArgumentParser()
    parser.add_argument("--roles", default=",".join(all_roles()))
    parser.add_argument("--previews", action="store_true")
    args = parser.parse_args(argv)

    os.makedirs(MODELS, exist_ok=True)
    for name in args.roles.split(","):
        role = importlib.import_module(f"roles.{name}")
        kit.reset()
        role.build()
        out = os.path.join(MODELS, f"{name}.glb")
        kit.export(out, getattr(role, "IMAGE_FORMAT", "AUTO"))
        print(f"MODEL {out} {os.path.getsize(out) // 1024} KB")

        if args.previews:
            os.makedirs(PREVIEWS, exist_ok=True)
            kit.stage(role.TEAM)
            frames = []
            for i, frame in enumerate((0, 24, 48, 72)):
                path = os.path.join(PREVIEWS, f"{name}_{i}.png")
                kit.render(path, frame)
                frames.append(path)
            strip(frames, os.path.join(PREVIEWS, f"{name}.png"))
            print(f"PREVIEW {os.path.join(PREVIEWS, name + '.png')}")


main()
