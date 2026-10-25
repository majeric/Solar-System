"""Draws Fair Weather's ring plan (Assets/Resources/World/FairWeatherPlan.json) as a long strip map, cut into rows,
plus settlement close-ups, so Majeric can judge the plan before anything is built.

    python tools/ring_map.py [out_folder]                         # ring.png (the whole ring in rows) and the legend
    python tools/ring_map.py out --rows 5                         # how many rows to cut the ring into
    python tools/ring_map.py out --settlements Linford,Sedgeley   # close-ups: paths, blocks, plots

Cells coloured by what they are for (the planet map's colours, tools/world_map.py), region borders and their
exhibits, the canal and its tram down the middle, tram stops and footbridges, settlements outlined and named.
"""
import json
import math
import os
import sys

from PIL import Image, ImageDraw

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from world_map import USE, GROUPS, font  # noqa: E402

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
PLAN = os.path.join(ROOT, "Assets", "Resources", "World", "FairWeatherPlan.json")
CANAL = (60, 130, 200)
QUAY = (215, 215, 205)
TRAM = (0, 215, 230)
KIND_COLOUR = {0: (200, 30, 40), 1: (230, 100, 40), 2: (240, 160, 60)}
BLOCK = {
    "Dwelling": (245, 245, 240), "Workshop": (200, 190, 170), "Civic": (170, 200, 240), "Hero": (255, 210, 80),
    "Plaza": (225, 215, 195), "Green": (140, 200, 110), "Garden": (175, 215, 130), "Station": (0, 215, 230),
    "Pad": (120, 120, 130), "Water": (90, 150, 210), "Verge": (190, 220, 160),
}
PATH = {"Walkway": ((250, 248, 235), None), "Cycle": ((230, 200, 120), None), "SkyTram": (TRAM, (6, 4))}


def cell_points(c, shift=0.0):
    p = c["pts"]
    return [(p[i] + shift, p[i + 1]) for i in range(0, len(p), 2)]


def ring_map(plan, rows, scale=0.8):
    length = plan["length"]
    half = plan["halfWidth"]
    span = length / rows
    w = int(span * scale) + 120
    row_h = int(2 * half * scale)
    gap = 54
    top = 70
    h = top + rows * (row_h + gap) + 300
    im = Image.new("RGB", (w, h), (250, 250, 247))
    d = ImageDraw.Draw(im)
    d.text((20, 14), f"Fair Weather: the ring plan ({len(plan['cells'])} biome cells in {len(plan['regions'])} exhibit regions, "
           f"{len(plan['settlements'])} settlements)", fill=(20, 20, 20), font=font(26, bold=True))
    d.text((20, 44), "Each row is a fifth of the ring, read left to right, top to bottom; across is the floor between the walls, "
           "the canal and its tram down the middle.", fill=(70, 70, 70), font=font(15, italic=True))
    use_names = plan["useNames"]
    regions = plan["regions"]
    exhibits = plan["exhibitNames"]

    for r in range(rows):
        s0 = r * span
        oy = top + r * (row_h + gap)
        ox = 60

        def xy(s, a):
            return ox + (s - s0) * scale, oy + (half - a) * scale

        layer = Image.new("RGB", (w, row_h + 2), (250, 250, 247))
        ld = ImageDraw.Draw(layer)

        def lxy(s, a):
            return (s - s0) * scale + ox, (half - a) * scale

        for c in plan["cells"]:
            for shift in (-length, 0, length):
                pts = cell_points(c, shift)
                xs = [p[0] for p in pts]
                if max(xs) < s0 - 10 or min(xs) > s0 + span + 10:
                    continue
                col = USE.get(use_names[c["use"]], (200, 200, 200))
                ld.polygon([lxy(*p) for p in pts], fill=col, outline=tuple(max(0, v - 35) for v in col))
        # Region borders: edges between cells of different regions, drawn thick
        ld.rectangle([lxy(s0, plan["spine"]["quayHalfWidth"]), lxy(s0 + span, -plan["spine"]["quayHalfWidth"])], fill=QUAY)
        ld.rectangle([lxy(s0, plan["spine"]["canalHalfWidth"]), lxy(s0 + span, -plan["spine"]["canalHalfWidth"])], fill=CANAL)
        ld.line([lxy(s0, 0), lxy(s0 + span, 0)], fill=TRAM, width=3)
        d = ld

        def xy(s, a):  # noqa: F811 - everything after the fill draws on the row too
            return lxy(s, a)
        for c in plan["cells"]:
            for n in c["neighbours"]:
                o = plan["cells"][n]
                if o["region"] == c["region"] or n < c["id"]:
                    continue
                for shift in (-length, 0, length):
                    shared = shared_edge(cell_points(c, shift), cell_points(o, shift + nearest_shift(c, o, length)))
                    if shared:
                        a, b = shared
                        if s0 <= (a[0] + b[0]) / 2 <= s0 + span:
                            d.line([xy(*a), xy(*b)], fill=(40, 40, 40), width=2)
        # Exhibit names at region centres
        for rg in regions:
            for shift in (-length, 0, length):
                s = rg["s"] + shift
                if s0 + 20 <= s <= s0 + span - 20:
                    x, y = xy(s, rg["a"])
                    label = exhibits[rg["exhibit"]]
                    d.text((x, y), label, fill=(30, 30, 30), font=font(11, italic=True), anchor="mm",
                           stroke_width=2, stroke_fill=(255, 255, 255))
        # Settlements: outline their cells, name them
        for st in plan["settlements"]:
            col = KIND_COLOUR.get(st["kind"], (0, 0, 0))
            for cid in st["cells"]:
                c = plan["cells"][cid]
                for shift in (-length, 0, length):
                    pts = cell_points(c, shift)
                    if max(p[0] for p in pts) < s0 or min(p[0] for p in pts) > s0 + span:
                        continue
                    d.line([xy(*p) for p in pts + pts[:1]], fill=col, width=3)
            for shift in (-length, 0, length):
                s = st["s"] + shift
                if s0 <= s <= s0 + span:
                    x, y = xy(s, st["a"])
                    size = {0: 18, 1: 15}.get(st["kind"], 12)
                    d.text((x, y), st["name"], fill=(15, 15, 15), font=font(size, bold=st["kind"] < 2), anchor="mm",
                           stroke_width=3, stroke_fill=(255, 255, 255))
        # Tram stops and footbridges
        for stn in plan["stations"]:
            s = stn["s"]
            if not (s0 <= s <= s0 + span):
                continue
            x, y = xy(s, 0)
            rad = 7 if stn["grade"] == "central" else 5 if stn["grade"] == "halt" else 3.5
            if stn["bridge"]:
                d.line([xy(s, -plan["spine"]["quayHalfWidth"]), xy(s, plan["spine"]["quayHalfWidth"])], fill=(250, 248, 235), width=5)
            d.ellipse([x - rad, y - rad, x + rad, y + rad], fill=(255, 255, 255), outline=(0, 120, 140), width=2)
        # Paths of each settlement, in ring metres
        for lay in plan["layouts"]:
            st = plan["settlements"][lay["settlement"]]
            for p in lay["paths"]:
                kind = plan["pathKindNames"][p["kind"]]
                col, dash = PATH.get(kind, ((250, 248, 235), None))
                pts = p["pts"]
                for shift in (-length, 0, length):
                    a = (st["s"] + pts[0] + shift, pts[1])
                    b = (st["s"] + pts[2] + shift, pts[3])
                    if max(a[0], b[0]) < s0 or min(a[0], b[0]) > s0 + span:
                        continue
                    d.line([xy(*a), xy(*b)], fill=col, width=max(1, int(p["width"] * scale * 0.6)))
        d = ImageDraw.Draw(im)
        im.paste(layer.crop((ox, 0, ox + int(span * scale), row_h + 1)), (ox, oy))
        d.rectangle([ox - 1, oy - 1, ox + span * scale + 1, oy + row_h + 1], outline=(60, 60, 60))
        d.text((ox, oy + row_h + 4), f"{s0:,.0f} m", fill=(60, 60, 60), font=font(12))
        d.text((ox + span * scale, oy + row_h + 4), f"{s0 + span:,.0f} m", fill=(60, 60, 60), font=font(12), anchor="ra")
        d.text((8, oy + 4), "wall", fill=(90, 90, 90), font=font(11))
        d.text((8, oy + row_h - 16), "wall", fill=(90, 90, 90), font=font(11))
    legend(d, plan, 20, top + rows * (row_h + gap) + 4, w)
    return im


def nearest_shift(c, o, length):
    ds = (o["s"] - c["s"]) % length
    if ds > length / 2:
        ds -= length
    return (c["s"] + ds) - o["s"]


def shared_edge(a, b):
    on = []
    for pts, poly in ((a, b), (b, a)):
        for v in pts:
            for i in range(len(poly)):
                p, q = poly[i], poly[(i + 1) % len(poly)]
                if seg_dist(v, p, q) < 0.05:
                    on.append(v)
                    break
    best = None
    for i in range(len(on)):
        for j in range(i + 1, len(on)):
            dd = math.dist(on[i], on[j])
            if dd > 1 and (best is None or dd > best[0]):
                best = (dd, on[i], on[j])
    return (best[1], best[2]) if best else None


def seg_dist(v, p, q):
    dx, dy = q[0] - p[0], q[1] - p[1]
    l2 = dx * dx + dy * dy
    t = 0 if l2 == 0 else max(0, min(1, ((v[0] - p[0]) * dx + (v[1] - p[1]) * dy) / l2))
    return math.dist(v, (p[0] + dx * t, p[1] + dy * t))


def legend(d, plan, x, y, w):
    used = {plan["useNames"][c["use"]] for c in plan["cells"]}
    f = font(13)
    col_w = 230
    cx, cy = x, y
    for title, names in GROUPS:
        names = [n for n in names if n in used]
        if not names:
            continue
        d.text((cx, cy), title, fill=(20, 20, 20), font=font(14, bold=True))
        yy = cy + 20
        for n in names:
            d.rectangle([cx, yy + 2, cx + 14, yy + 14], fill=USE[n], outline=(80, 80, 80))
            d.text((cx + 20, yy), n, fill=(30, 30, 30), font=f)
            yy += 17
        cx += col_w
        if cx + col_w > w:
            cx = x
            cy = yy + 10
    d.text((cx, cy), "Lines", fill=(20, 20, 20), font=font(14, bold=True))
    items = [("canal (the river)", CANAL), ("tram over the canal", TRAM), ("city", KIND_COLOUR[0]), ("town", KIND_COLOUR[1]),
             ("village", KIND_COLOUR[2])]
    yy = cy + 20
    for name, col in items:
        d.rectangle([cx, yy + 5, cx + 14, yy + 10], fill=col)
        d.text((cx + 20, yy), name, fill=(30, 30, 30), font=f)
        yy += 17
    d.text((cx, yy + 4), "Thick lines: region borders (each region an exhibit).", fill=(30, 30, 30), font=f)
    d.text((cx, yy + 21), "White: walkways and footbridges; cyan dashed: sky trams.", fill=(30, 30, 30), font=f)


def settlement_view(plan, sid, scale=3.0):
    st = plan["settlements"][sid]
    lay = next(l for l in plan["layouts"] if l["settlement"] == sid)
    length = plan["length"]
    cells = [plan["cells"][c] for c in st["cells"]]
    ring = set()
    for c in cells:
        ring.update(c["neighbours"])
    shown = [plan["cells"][c] for c in ring | set(st["cells"])]

    def local(c):
        shift = nearest_shift({"s": st["s"]}, c, length) - st["s"]
        return [(p[0] + shift, p[1]) for p in cell_points(c)]

    xs = [p[0] for c in shown for p in local(c)]
    x0, x1 = min(xs) - 10, max(xs) + 10
    # The settlement's side of the floor, and the canal and the far quay
    y0, y1 = (-60, plan["halfWidth"]) if st["side"] > 0 else (-plan["halfWidth"], 60)
    w = int((x1 - x0) * scale)
    h = int((y1 - y0) * scale) + 120
    im = Image.new("RGB", (w, h), (250, 250, 247))
    d = ImageDraw.Draw(im)

    def xy(x, y):
        return (x - x0) * scale, 90 + (y1 - y) * scale

    use_names = plan["useNames"]
    for c in shown:
        col = USE.get(use_names[c["use"]], (200, 200, 200))
        if c["owner"] == sid and c["claim"] == 2:
            col = (235, 225, 215)
        d.polygon([xy(*p) for p in local(c)], fill=col, outline=(90, 90, 90))
        cx = sum(p[0] for p in local(c)) / len(c["pts"]) * 2
        if c["owner"] != sid or c["claim"] != 2:
            d.text(xy(cx, c["ca"]), use_names[c["use"]], fill=(30, 30, 30), font=font(13), anchor="mm",
                   stroke_width=2, stroke_fill=(255, 255, 255))
    q = plan["spine"]["quayHalfWidth"]
    cw = plan["spine"]["canalHalfWidth"]
    d.rectangle([xy(x0, q), xy(x1, -q)], fill=QUAY)
    d.rectangle([xy(x0, cw), xy(x1, -cw)], fill=CANAL)
    d.line([xy(x0, 0), xy(x1, 0)], fill=TRAM, width=4)
    block_names = plan["blockClassNames"]
    for b in lay["blocks"]:
        pts = [(b["pts"][i], b["pts"][i + 1]) for i in range(0, len(b["pts"]), 2)]
        d.polygon([xy(*p) for p in pts], fill=BLOCK.get(block_names[b["cls"]], (200, 200, 200)), outline=(120, 120, 120))
    for p in lay["plots"]:
        pts = [(p["pts"][i], p["pts"][i + 1]) for i in range(0, len(p["pts"]), 2)]
        d.polygon([xy(*v) for v in pts], outline=(90, 110, 160))
        d.text(xy(p["x"], p["y"]), str(p["storeys"]), fill=(60, 60, 90), font=font(11), anchor="mm")
    for p in lay["paths"]:
        kind = plan["pathKindNames"][p["kind"]]
        col, dash = PATH.get(kind, ((250, 248, 235), None))
        a, b = (p["pts"][0], p["pts"][1]), (p["pts"][2], p["pts"][3])
        if dash:
            dashed(d, xy(*a), xy(*b), col, max(2, int(p["width"] * scale)), dash)
        else:
            d.line([xy(*a), xy(*b)], fill=(150, 150, 140), width=int(p["width"] * scale) + 2)
            d.line([xy(*a), xy(*b)], fill=col, width=int(p["width"] * scale))
    for stn in plan["stations"]:
        x = ((stn["s"] - st["s"] + length / 2) % length) - length / 2
        if x0 <= x <= x1:
            cx, cy = xy(x, 0)
            d.ellipse([cx - 9, cy - 9, cx + 9, cy + 9], fill=(255, 255, 255), outline=(0, 120, 140), width=3)
            d.text((cx, cy - 16), stn["name"], fill=(0, 80, 100), font=font(14, bold=True), anchor="mb",
                   stroke_width=2, stroke_fill=(255, 255, 255))
    kind = plan["kindNames"][st["kind"]].lower()
    d.text((14, 10), f"{st['name']}, a {kind} of {len(st['cells'])} cell{'s' if len(st['cells']) > 1 else ''} on Fair Weather",
           fill=(20, 20, 20), font=font(24, bold=True))
    d.text((14, 42), f"Farms: {use_names[st['farm']]}; industry: {use_names[st['industry']]}; hero: {st['hero']}. "
           f"{len(lay['blocks'])} blocks, {len(lay['plots'])} plots (storeys shown).", fill=(60, 60, 60), font=font(14, italic=True))
    x = 14
    for name, col in BLOCK.items():
        if any(block_names[b["cls"]] == name for b in lay["blocks"]):
            d.rectangle([x, 66, x + 14, 80], fill=col, outline=(80, 80, 80))
            d.text((x + 18, 65), name, fill=(30, 30, 30), font=font(13))
            x += 30 + len(name) * 8
    return im


def dashed(d, a, b, col, width, dash):
    length = math.dist(a, b)
    if length == 0:
        return
    ux, uy = (b[0] - a[0]) / length, (b[1] - a[1]) / length
    t = 0
    while t < length:
        t1 = min(length, t + dash[0])
        d.line([(a[0] + ux * t, a[1] + uy * t), (a[0] + ux * t1, a[1] + uy * t1)], fill=col, width=width)
        t = t1 + dash[1]


def main():
    out = sys.argv[1] if len(sys.argv) > 1 and not sys.argv[1].startswith("--") else os.path.join(ROOT, "Temp", "ring-map")
    os.makedirs(out, exist_ok=True)
    plan = json.load(open(PLAN, encoding="utf-8"))
    rows = int(sys.argv[sys.argv.index("--rows") + 1]) if "--rows" in sys.argv else 5
    if "--settlements" in sys.argv:
        by_name = {s["name"].lower(): s["id"] for s in plan["settlements"]}
        for name in sys.argv[sys.argv.index("--settlements") + 1].split(","):
            sid = by_name[name.lower()]
            path = os.path.join(out, f"ring_settlement_{plan['settlements'][sid]['name'].lower()}.png")
            settlement_view(plan, sid).save(path)
            print("wrote", path)
        return
    path = os.path.join(out, "ring_plan.png")
    ring_map(plan, rows).save(path)
    print("wrote", path)


if __name__ == "__main__":
    main()
