"""Cut each character's front, side and back pictures (art/turnarounds/<role>-front|side|back.png) from the
three-view cast sheets.

    python3 art/make_turnarounds.py

The sheets (art/turnarounds/sheets/views-*.png) show one character per row on a clear background: front on the left,
side in the middle, back on the right. Each picture goes on a white 1024 px square, the figure 900 px tall at its
tallest view, the three views at one scale with their feet on the same line, so the 3D generator sees one figure.
Needs Pillow and numpy.
"""

import os

import numpy as np
from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
SHEETS = os.path.join(HERE, "turnarounds", "sheets")
OUT = os.path.join(HERE, "turnarounds")
SIZE, FIGURE, TOP = 1024, 900, 62
VIEWS = ("front", "side", "back")

# Top to bottom on each sheet.
ROWS = {
    "views-1.png": ["villager", "villager-2", "seer", "gravedigger"],
    "views-2.png": ["nightwatch", "pickpocket", "meddler", "sleepwalker"],
    "views-3.png": ["mimic", "hunter", "protector", "matchmaker"],
    "views-4.png": ["sibling", "spy", "werewolf", "wolfshaman"],
    "views-5.png": ["henchman", "jester", "apprenticejester"],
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


def rows_of(rgba):
    rows = runs((rgba[..., 3] > 40).sum(1) > 2, 4)     # ignore faint specks the generator leaves around a figure
    return rows[0][0], rows[-1][1]


def figures(band, sheet, name):
    """Left and right edges of the three views in a row: the columns with figure in them, grouped where the gap
    between them is wider than a few pixels (a prop held out stays with its figure), and any small leftover group
    joined to its nearest neighbour."""
    cols = runs((band[..., 3] > 40).sum(0) > 2, 1)
    groups = []
    for l, r in cols:
        if groups and l - groups[-1][1] < 14:
            groups[-1][1] = r
        else:
            groups.append([l, r])
    while len(groups) > 3:
        k = min(range(len(groups)), key=lambda i: groups[i][1] - groups[i][0])
        left = groups[k][0] - groups[k - 1][1] if k > 0 else 1e9
        right = groups[k + 1][0] - groups[k][1] if k + 1 < len(groups) else 1e9
        j = k - 1 if left <= right else k + 1
        groups[min(j, k)] = [groups[min(j, k)][0], groups[max(j, k)][1]]
        del groups[max(j, k)]
    if len(groups) != 3:
        raise SystemExit(f"{sheet}, {name}: found {len(groups)} views, expected 3")
    return groups


def main():
    for sheet, names in ROWS.items():
        rgba = np.asarray(Image.open(os.path.join(SHEETS, sheet)).convert("RGBA"))
        h, w = rgba.shape[:2]
        bands = runs((rgba[..., 3] > 40).sum(1) > 2, 40)
        if len(bands) != len(names):
            raise SystemExit(f"{sheet}: found {len(bands)} rows, expected {len(names)}")
        for (s, e), name in zip(bands, names):
            band = rgba[max(0, s - 4):min(h, e + 4)]
            cuts = [band[t:b, l:r] for l, r in figures(band, sheet, name) for t, b in [rows_of(band[:, l:r])]]
            scale = FIGURE / max(c.shape[0] for c in cuts)  # one scale for all three views
            for view, cut in zip(VIEWS, cuts):
                fig = Image.fromarray(cut)
                fig = fig.resize((round(fig.width * scale), round(fig.height * scale)), Image.LANCZOS)
                out = Image.new("RGB", (SIZE, SIZE), "white")
                out.paste(fig, ((SIZE - fig.width) // 2, TOP + FIGURE - fig.height), fig)   # feet on one line
                out.save(os.path.join(OUT, f"{name}-{view}.png"), optimize=True)
            print(name)


if __name__ == "__main__":
    main()
