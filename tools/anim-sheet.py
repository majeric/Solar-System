"""Contact sheets from AnimationSheet's frames (Assets/Scripts/Game/Editor/AnimationSheet.cs).

    python tools/anim-sheet.py DIR                     # one sheet per clip in DIR: DIR/sheet_<clip>.png (front row, side row)
    python tools/anim-sheet.py DIR --overview out.png  # also one image of every clip's first front and side frame
    python tools/anim-sheet.py DIR --pair BEFORE_DIR   # before/after: BEFORE's sheet above DIR's, for each clip in both

Frames are named <clip>_<i>_<view>.png, as AnimationSheet writes them: views front and side for the figure, or
Lfront, Lside, Lpalm, Rfront, Rside, Rpalm for hand close-ups (AnimationSheet.Hands); one row per view.
"""
import os
import re
import sys

from PIL import Image, ImageDraw

THUMB = 256
VIEW_ORDER = ["front", "side", "Lfront", "Lside", "Lpalm", "Rfront", "Rside", "Rpalm"]


def views(shots):
    """The views present in a clip's frames, in sheet row order"""
    present = {v for k in shots for v in shots[k]}
    return sorted(present, key=lambda v: (VIEW_ORDER.index(v) if v in VIEW_ORDER else len(VIEW_ORDER), v))


def frames(folder):
    """{clip: {i: {view: path}}}"""
    found = {}
    for name in os.listdir(folder):
        m = re.match(r"(.+)_(\d+)_([A-Za-z]+)\.png$", name)
        if m:
            found.setdefault(m.group(1), {}).setdefault(int(m.group(2)), {})[m.group(3)] = os.path.join(folder, name)
    return found


def thumb(path):
    im = Image.open(path).convert("RGB")
    return im.resize((THUMB, int(THUMB * im.height / im.width)))


def clip_sheet(clip, shots, title=None):
    keys = sorted(shots)
    first = thumb(next(iter(shots[keys[0]].values())))
    w, h = first.width, first.height
    rows = views(shots)
    sheet = Image.new("RGB", (w * len(keys), h * len(rows) + 28), (30, 30, 34))
    draw = ImageDraw.Draw(sheet)
    draw.text((6, 6), title or clip, fill=(240, 240, 240))
    for c, k in enumerate(keys):
        for r, view in enumerate(rows):
            if view in shots[k]:
                sheet.paste(thumb(shots[k][view]), (c * w, 28 + r * h))
                draw.text((c * w + 4, 30 + r * h), f"frame {k} {view}", fill=(20, 20, 20))
    return sheet


def stack(images):
    w = max(i.width for i in images)
    out = Image.new("RGB", (w, sum(i.height for i in images)), (30, 30, 34))
    y = 0
    for i in images:
        out.paste(i, (0, y))
        y += i.height
    return out


def main():
    args = sys.argv[1:]
    if not args:
        print(__doc__)
        return 1
    folder = args[0]
    found = frames(folder)
    if "--pair" in args:
        before = frames(args[args.index("--pair") + 1])
        for clip in sorted(set(found) & set(before)):
            out = os.path.join(folder, f"pair_{clip}.png")
            stack([clip_sheet(clip, before[clip], clip + "  BEFORE"), clip_sheet(clip, found[clip], clip + "  AFTER")]).save(out)
            print(out)
        return 0
    for clip, shots in sorted(found.items()):
        out = os.path.join(folder, f"sheet_{clip}.png")
        clip_sheet(clip, shots).save(out)
        print(out)
    if "--overview" in args:
        clips = sorted(found)
        tiles = []
        for clip in clips:
            k = sorted(found[clip])[0]
            tiles.append((clip, thumb(found[clip][k]["front"]), thumb(found[clip][k]["side"])))
        w, h = tiles[0][1].width, tiles[0][1].height
        cols = 4
        rows = (len(tiles) + cols - 1) // cols
        sheet = Image.new("RGB", (cols * w * 2, rows * (h + 20)), (30, 30, 34))
        draw = ImageDraw.Draw(sheet)
        for n, (clip, front, side) in enumerate(tiles):
            x, y = (n % cols) * w * 2, (n // cols) * (h + 20)
            sheet.paste(front, (x, y + 20))
            sheet.paste(side, (x + w, y + 20))
            draw.text((x + 4, y + 4), clip, fill=(240, 240, 240))
        out = args[args.index("--overview") + 1]
        sheet.save(out)
        print(out)
    return 0


if __name__ == "__main__":
    sys.exit(main())
