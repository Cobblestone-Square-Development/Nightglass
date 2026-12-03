"""Generate characters' 3D figures with fal's Rodin Gen-2.5 fast, from their front, side and back pictures.

    python3 art/generate_models.py --connect               # once: approve in the browser; the key goes to art/.env
    python3 art/generate_models.py --roles villager        # one character (billed: $0.10 each)
    python3 art/generate_models.py --roles villager,seer --dry-run   # what would be sent, nothing billed

Each run sends art/turnarounds/<name>-front.png, -side.png and -back.png with the settings from the character art
rules, and saves the model to art/sources/ (see SOURCES), where art/build.py picks it up. A request already sent is
remembered in art/.fal/models.json and waited on if a run is interrupted, never sent twice; pass --force to make a
character again (billed again).
"""

import argparse
import os
import sys

import fal

HERE = os.path.dirname(os.path.abspath(__file__))
PICTURES = os.path.join(HERE, "turnarounds")
OUT = os.path.join(HERE, "sources")

MODEL = "fal-ai/hyper3d/rodin/v2.5/fast"
VIEWS = ("front", "side", "back")
# The character art rules' settings: one colour texture, about 10,000 triangles, painted lighting taken out.
SETTINGS = {"tier": "Gen-2.5-Low", "material": "Shaded", "quality_mesh_option": "10K Triangle",
            "texture_delight": True, "geometry_file_format": "glb"}

# Where each character's model goes in art/sources/ (the rest: <name>.glb).
SOURCES = {"villager": "villager-girl.glb", "villager-2": "villager-guy.glb"}

STYLE = ("Stylised low-poly 3D game character, flat matte colours, large flat facets. A full face with a clear "
         "nose and brow in profile. Exactly two arms and two hands.")
# The pose, as in the pictures. Asking for an A-pose from someone drawn holding a prop gave the Night Watch both arms
# down and a third hand on his staff, so a prop holder's pose says which hand holds it and where the other arm is.
# Back pictures that don't match the front: drawn with both arms hanging and nothing in hand. Sent with the others,
# they gave the Night Watch three hands; without them, the generator works out the back from the front and side.
SKIP_VIEWS = {("nightwatch", "back"), ("meddler", "back"), ("sleepwalker", "back")}
A_POSE = "Arms down and slightly away from the body (A-pose)"
POSES = {
    "seer": "Holding the crystal ball up in her right hand, the left arm hanging at her side",
    "gravedigger": "Holding the shovel over his left shoulder in his left hand, the right arm hanging at his side",
    "nightwatch": "Holding the lantern pole upright in his left hand at his side, the right arm hanging at his other side",
    "meddler": "Holding the small brass tool against his chest in his left hand, the right arm hanging at his side",
    "sleepwalker": "Holding the candle in its dish at her chest in her right hand, the left arm hanging at her side",
    "wolfshaman": "Holding the staff upright in the right hand at the side, the left arm hanging at the other side",
}
LOOKS = {
    "villager": "a village girl in a linen blouse with puffed sleeves, a long brown pinafore dress with an apron and "
                "an amber sash, a linen headscarf over dark brown hair with a bun at the back",
    "villager-2": "a bearded village man in a linen shirt with rolled sleeves, a brown waistcoat and brown trousers, "
                  "an amber neckerchief, a brown brimmed felt hat",
    "seer": "a young witch in a layered blue-teal robe, a tall pointed hat with an amber band, holding a glowing pale "
            "blue orb at chest height",
    "gravedigger": "a bearded gravedigger in a long blue-teal work coat and an amber scarf, a flat cap, a shovel "
                   "resting on one shoulder",
    "nightwatch": "a night watchman in a long belted blue-teal coat with a short cape, a three-cornered hat with "
                  "amber trim, a lantern on a short pole held upright",
    "pickpocket": "a pickpocket in a moss green hooded jacket and brown trousers, a coin pouch on an amber strap",
    "meddler": "a meddler in a pale linen tunic with a moss green sash and head wrap, a small brass tool at the chest",
    "sleepwalker": "a sleepwalker in a long moss green nightgown, eyes closed, a drooping nightcap with an amber "
                   "bobble, holding a lit candle",
    "mimic": "a mimic in a patchwork coat of moss green and brown pieces, a hood over a pale blank mask, an amber sash",
    "hunter": "a hunter in a rust jerkin and amber scarf, a wide hat with an upright feather, a quiver on the back",
    "protector": "a bearded protector in grey plate armour over a rust tunic, a round brimmed iron helmet, a shield "
                 "strapped to the back, an amber sash",
    "matchmaker": "a matchmaker woman in a rust caped jacket over a long dress, a linen bonnet, an amber bow with a "
                  "heart at the chest",
    "sibling": "a young girl in a slate dress, two braids with amber ribbons, a half-heart locket",
    "spy": "a spy in a long slate coat with a pale fur collar, a slate bucket hat, an amber scarf over the mouth",
    "werewolf": "a werewolf standing upright, charcoal fur, tall pointed ears, glowing red eyes, a torn linen shirt, a "
                "red sash and arm band, clawed hands, a bushy tail",
    "wolfshaman": "a wolf shaman in a ragged charcoal robe of hides, a wolf-pelt hood with ears, a red bead necklace "
                  "and sash, a wooden staff topped with a red crystal",
    "henchman": "a bearded henchman in a heavy charcoal coat, a round knitted cap, a red scarf and arm band",
    "jester": "a grinning jester in a plum tunic with a pointed amber collar, a three-pointed hat with bells",
    "apprenticejester": "a young apprentice jester in a plain light plum tunic with a purple sash, a two-pointed hood "
                        "with bells",
}


def body(name):
    files = [os.path.join(PICTURES, f"{name}-{v}.png") for v in VIEWS if (name, v) not in SKIP_VIEWS]
    missing = [f for f in files if not os.path.exists(f)]
    if missing:
        sys.exit(f"{name}: missing {', '.join(os.path.relpath(f, HERE) for f in missing)}")
    return {**SETTINGS, "prompt": f"{STYLE} {POSES.get(name, A_POSE)}. Character: {LOOKS[name]}.",
            "image_urls": [fal.data_uri(f) for f in files]}


def main():
    p = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    p.add_argument("--connect", action="store_true", help="get a fal key into art/.env")
    p.add_argument("--roles", help=f"comma-separated, from: {', '.join(LOOKS)}")
    p.add_argument("--force", action="store_true", help="make it again even if it was made before (billed again)")
    p.add_argument("--dry-run", action="store_true", help="show what would be sent, send nothing")
    args = p.parse_args()

    if args.connect:
        return fal.connect()
    if not args.roles:
        sys.exit("Say which characters: --roles villager,seer")
    names = args.roles.split(",")
    unknown = [n for n in names if n not in LOOKS]
    if unknown:
        sys.exit(f"Unknown: {', '.join(unknown)}. Known: {', '.join(LOOKS)}")

    if args.dry_run:
        for n in names:
            b = body(n)
            print(f"{n} -> art/sources/{SOURCES.get(n, n + '.glb')}\n  {b['prompt']}\n  "
                  f"{', '.join(f'{k}={v}' for k, v in SETTINGS.items())}, {len(b['image_urls'])} pictures")
        print(f"\n{len(names)} model(s), ${0.10 * len(names):.2f}.")
        return

    key = fal.require_key("generate_models.py")
    log = fal.Log("models")
    for n in names:
        job, out = n, os.path.join(OUT, SOURCES.get(n, n + ".glb"))
        if job in log.jobs and (args.force or log.jobs[job].get("done") or "error" in log.jobs[job]):
            if "error" in log.jobs[job] and not args.force:
                print(f"  {n}: failed last time; run with --force to try again")
                continue
            if log.jobs[job].get("done") and not args.force:
                print(f"  {n}: already made (art/sources/{os.path.basename(out)}); --force to make it again")
                continue
            log.forget(job)
        if job not in log.jobs:
            if not fal.submit(MODEL, body(n), key, log, job):
                continue
            print(f"  {n}: generating (about a minute)…")
        res = fal.wait(key, log, job)
        mesh = res and res.get("model_mesh")
        if not mesh:
            print(f"  {n}: no model in the answer: {res}")
            continue
        fal.download(mesh["url"], out)
        log.jobs[job].update(done=True, seed=res.get("seed"))
        log.save()
        print(f"  {n}: saved art/sources/{os.path.basename(out)} ({os.path.getsize(out) // 1024} KB)")


if __name__ == "__main__":
    main()
