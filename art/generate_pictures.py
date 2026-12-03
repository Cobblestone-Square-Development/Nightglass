"""Draw characters' front and back pictures with FLUX.2 [pro] edit on fal, following the character art rules.

    python3 art/generate_pictures.py --connect                  # once: get a fal key into art/.env (opens a sign-in link)
    python3 art/generate_pictures.py --dry-run                  # show the prompts and the cost, send nothing
    python3 art/generate_pictures.py                            # every character below (skips pictures already made)
    python3 art/generate_pictures.py --roles witch --force      # draw one again (billed again)

The front is drawn first, with the game's existing pictures attached for style. The back is then drawn with that
front attached, so both show the same figure. Pictures go to art/turnarounds/flux/<role>-front.png and -back.png for
review; copy a pair up into art/turnarounds/ once it passes the checklist in the art rules. About $0.06 a front and
$0.08 a back (FLUX.2 [pro] charges per megapixel, attached pictures included).
"""

import argparse
import os
import sys

import fal

HERE = os.path.dirname(os.path.abspath(__file__))
PICTURES = os.path.join(HERE, "turnarounds")
OUT = os.path.join(PICTURES, "flux")

MODEL = "fal-ai/flux-2-pro/edit"
SIZE = {"width": 1024, "height": 1024}

# One entry per character, filled in from the character briefs in the art rules.
CHARACTERS = {
    "werewolf": {
        "name": "Werewolf",
        "look": "a werewolf standing upright on two legs, a wolf's head on a stocky body, "
                "a torn linen shirt and ragged trousers, clawed hands",
        "head": "a wolf head with tall pointed ears that rise higher than any hat, glowing red eyes, "
                "a lighter grey muzzle",
        "prop": "none; open clawed hands, and a bushy tail hanging behind the legs",
        "main": "charcoal (#2c2a30) fur and trousers, with a lighter grey muzzle and chest so it never reads as pure "
                "black",
        "accent": "red (#d9475a)",
        "accent_on": "torn sash at the waist and a band around one arm",
        "style": ["villager-front.png", "witch-front.png"],
        "refs": "Image 1 and image 2 show the game's art style: match their rendering, low-poly faceting, "
                "proportions and height. Do not copy their clothes, faces or hats.",
    },
    "witch": {
        "name": "Witch",
        "look": "the young witch from image 1, with the same face, dark hair and layered high-collared robe",
        "head": "a tall pointed witch hat whose brim is no wider than her shoulders, the point rising straight up",
        "prop": "a glowing pale blue orb held in one hand at chest height",
        "main": "deep blue-teal (#2f5a6e) on the robe and the hat",
        "accent": "amber (#e8a94f)",
        "accent_on": "hat band and belt sash",
        "style": ["witch-front.png", "villager-front.png"],
        "refs": "Image 1 is this character as she looks today: keep her face, hair and robe shape, but narrow the "
                "hat brim to shoulder width and remove the potion bottles at the belt. Image 2 shows the game's "
                "art style and proportions.",
    },
}

TEMPLATE = """\
Stylised low-poly fantasy character for a mobile game, full body, {view},
A-pose with arms 30-40 degrees from the body, feet flat at shoulder width,
{facing}, neutral expression, large readable eyes.
Character: {name}, {look}.
Head: {head}.
Prop: {prop}, close to the body.
Colours: main {main}; small {accent} accent on the {accent_on}.
Flat colours, muted, no painted highlights or shadows.
Silhouette no wider than 0.6 of the height. Same proportions as a stocky,
slightly chibi villager about 4.5 heads tall.
Plain white background, soft even front light, no floor, no shadow, no text,
no border, one character only, centred, about 90% of the picture's height, with space around it.
{refs}"""


def prompt(c, view):
    if view == "front":
        return TEMPLATE.format(view="front view", facing="facing the camera", **c)
    back_refs = ("Image 1 is this character's front view: draw exactly the same character, same clothes, colours "
                 "and proportions, from directly behind. The other images show the game's art style.")
    return TEMPLATE.format(view="back view, the same character seen from directly behind",
                           facing="facing away from the camera", **{**c, "refs": back_refs})


def attachments(role, c, view):
    style = [os.path.join(PICTURES, p) for p in c["style"]]
    if view == "front":
        return style
    return [os.path.join(OUT, f"{role}-front.png")] + style


def cost(n_attached):
    # $0.03 for the first megapixel of output, $0.015 per further megapixel of input and output (1024² ≈ 1 MP).
    return 0.03 + 0.015 * n_attached


def main():
    p = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    p.add_argument("--connect", action="store_true", help="get a fal key into art/.env")
    p.add_argument("--roles", help=f"comma-separated, from: {', '.join(CHARACTERS)} (default: all)")
    p.add_argument("--views", default="front,back", help="front, back or both (default: front,back)")
    p.add_argument("--seed", type=int, help="fixed seed, to compare prompt changes fairly")
    p.add_argument("--force", action="store_true", help="draw again even if the picture exists (billed again)")
    p.add_argument("--dry-run", action="store_true", help="print the prompts and the cost, send nothing")
    args = p.parse_args()

    if args.connect:
        return fal.connect()

    roles = args.roles.split(",") if args.roles else list(CHARACTERS)
    unknown = [r for r in roles if r not in CHARACTERS]
    if unknown:
        sys.exit(f"Unknown: {', '.join(unknown)}. Known: {', '.join(CHARACTERS)}")
    views = [v for v in ("front", "back") if v in args.views.split(",")]
    if not views:
        sys.exit("--views takes front, back or front,back")

    todo = [(r, v) for r in roles for v in views
            if args.force or not os.path.exists(os.path.join(OUT, f"{r}-{v}.png"))]
    total = sum(cost(len(attachments(r, CHARACTERS[r], v))) for r, v in todo)
    print(f"{len(todo)} picture(s) with {MODEL}, about ${total:.2f}.")

    if args.dry_run:
        for r, v in todo:
            names = [os.path.relpath(a, HERE) for a in attachments(r, CHARACTERS[r], v)]
            print(f"\n--- {r}-{v}  (attached: {', '.join(names)})\n{prompt(CHARACTERS[r], v)}")
        return

    key = fal.require_key("generate_pictures.py")
    log = fal.Log("pictures")
    made = 0
    for r, v in todo:                       # in order, so each back is drawn from its fresh front
        job = f"{r}-{v}"
        out = os.path.join(OUT, f"{job}.png")
        files = attachments(r, CHARACTERS[r], v)
        missing = [f for f in files if not os.path.exists(f)]
        if missing:
            print(f"  {job}: needs {', '.join(os.path.relpath(f, HERE) for f in missing)} first; skipped")
            continue
        if args.force or log.jobs.get(job, {}).get("done") or "error" in log.jobs.get(job, {}):
            if not args.force and "error" in log.jobs.get(job, {}):
                print(f"  {job}: failed last time; run with --force to try again")
                continue
            log.forget(job)
        if job not in log.jobs:             # a request already sent is waited on, never sent twice
            body = {"prompt": prompt(CHARACTERS[r], v), "image_urls": [fal.data_uri(f) for f in files],
                    "image_size": SIZE, "output_format": "png"}
            if args.seed is not None:
                body["seed"] = args.seed
            if not fal.submit(MODEL, body, key, log, job):
                continue
            print(f"  {job}: drawing…")
        res = fal.wait(key, log, job)
        if not res or not res.get("images"):
            continue
        fal.download(res["images"][0]["url"], out)
        log.jobs[job].update(done=True, seed=res.get("seed"))
        log.save()
        made += 1
        print(f"  {job}: saved art/turnarounds/flux/{job}.png (seed {res.get('seed')})")
    print(f"Done: {made} picture(s). Check them against the art rules' checklist before generating models.")


if __name__ == "__main__":
    main()
