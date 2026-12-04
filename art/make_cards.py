"""Build each role's card picture (src/Nightglass.Web/wwwroot/cards/<role>.webp) from the see-through cast sheets.

    python3 art/make_cards.py

The sheets (art/turnarounds/sheets/clear-*.png) show each character from the front (left) and back (right), one per
row, on a clear background. The front is cut out, scaled to 600 px tall and centred on the character's head (not its
outline), so a prop held to one side doesn't push it off centre on a card. Needs Pillow and numpy.
"""

import os

import numpy as np
from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
SHEETS = os.path.join(HERE, "turnarounds", "sheets")
OUT = os.path.join(os.path.dirname(HERE), "src", "Nightglass.Web", "wwwroot", "cards")
HEIGHT = 600

# Top to bottom on each sheet.
ROWS = {
    "clear-1.png": ["villager", "villager-2", "seer", "gravedigger"],
    "clear-2.png": ["nightwatch", "pickpocket", "meddler", "sleepwalker"],
    "clear-3.png": ["mimic", "hunter", "protector", "matchmaker"],
    "clear-4.png": ["sibling", "spy", "werewolf", "wolfshaman"],
    "clear-5.png": ["henchman", "jester", "apprenticejester"],
}


def runs(filled, min_len):
    """Start and end of each run of True at least min_len long."""
    out, start = [], None
    for i, f in enumerate(list(filled) + [False]):
        if f and start is None:
            start = i
        elif not f and start is not None:
            if i - start >= min_len:
                out.append((start, i))
            start = None
    return out


def card(rgba):
    a = rgba[..., 3]
    solid = a > 40                                     # ignore faint specks the generator leaves around a figure
    rows = runs(solid.sum(1) > 2, 4)
    top, bottom = rows[0][0], rows[-1][1]
    cols = runs(solid[top:bottom].sum(0) > 2, 2)
    left, right = cols[0][0], cols[-1][1]
    fig = Image.fromarray(rgba[top:bottom, left:right])
    sc = HEIGHT / fig.height
    fig = fig.resize((round(fig.width * sc), HEIGHT), Image.LANCZOS)
    # Centre on the head: the figure's middle across the band from 6% to 20% of its height (below ear and hat tips).
    head = np.asarray(fig)[int(HEIGHT * 0.06):int(HEIGHT * 0.2), :, 3] > 128
    hc = np.where(head.any(0))[0]
    cx = (hc.min() + hc.max() + 1) / 2
    half = int(np.ceil(max(cx, fig.width - cx)))
    canvas = Image.new("RGBA", (2 * half, HEIGHT), (0, 0, 0, 0))
    canvas.paste(fig, (int(round(half - cx)), 0))
    return canvas


def main():
    os.makedirs(OUT, exist_ok=True)
    for sheet, names in ROWS.items():
        rgba = np.asarray(Image.open(os.path.join(SHEETS, sheet)).convert("RGBA"))
        h, w = rgba.shape[:2]
        bands = runs((rgba[..., 3] > 40).sum(1) > 2, 40)
        if len(bands) != len(names):
            raise SystemExit(f"{sheet}: found {len(bands)} rows, expected {len(names)}")
        for (s, e), name in zip(bands, names):
            front = rgba[max(0, s - 4):min(h, e + 4), : w // 2]
            card(front).save(os.path.join(OUT, f"{name}.webp"), quality=84, method=6)
            print(f"cards/{name}.webp")


if __name__ == "__main__":
    main()
