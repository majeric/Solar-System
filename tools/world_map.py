"""Draws the world plan (Assets/Resources/World/HumbleAbodePlan.json and its raster) as one named map, plus zoomed
crops, so Majeric can judge the plan before anything is built.

    python3 tools/world_map.py [out_folder]            # world.png, legend included, and crop_*.png
    python3 tools/world_map.py out --crop 10,-139,4    # an extra crop: latitude, longitude, width in degrees
    python3 tools/world_map.py out --settlements Teakside,Osierport   # close-ups: paths, blocks, plots, pieces

Biome cells coloured by what they are now (settlement, farm, industry, forest, wild), rivers and lakes, province
borders, settlements outlined by size with names, railways (surface solid, bridges brown, mountain tunnels dashed,
undersea glass tunnels cyan dashed), stations and the elevator city. Needs numpy and PIL (python3 has them).
"""
import json
import math
import os
import struct
import sys

import numpy as np
from PIL import Image, ImageDraw, ImageFont

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
PLAN = os.path.join(ROOT, "Assets", "Resources", "World", "HumbleAbodePlan.json")
RASTER = os.path.join(ROOT, "Assets", "Resources", "World", "HumbleAbodePlanRaster.bytes")

# Colours per Use (names as in World.Use)
USE = {
    "Sea": (38, 78, 132), "Lake": (78, 140, 200),
    "City": (200, 40, 50), "Town": (232, 110, 60), "Village": (236, 160, 70), "ResearchStation": (230, 90, 160),
    "Gardens": (170, 210, 110), "Arable": (226, 206, 120), "Paddies": (120, 200, 170), "TeaTerraces": (80, 160, 90),
    "Orchard": (150, 196, 80), "Vineyard": (150, 100, 150), "OliveGrove": (150, 160, 100), "DatePalms": (200, 170, 90),
    "Coppice": (100, 140, 70), "Bamboo": (120, 190, 60), "Sheepfold": (200, 200, 160), "Dairy": (190, 220, 150),
    "FishPonds": (110, 170, 200), "Kelp": (40, 120, 110), "Glasshouses": (150, 220, 230), "SolarFlowers": (250, 220, 60),
    "WindFarm": (240, 240, 250), "SmallHydro": (40, 90, 220), "Quarry": (150, 140, 130), "SaltPans": (245, 245, 235),
    "TimberYard": (140, 100, 60), "BrickWorks": (180, 90, 60), "RailDepot": (60, 60, 70), "ResearchCampus": (250, 120, 220),
    "Observatory": (255, 255, 255), "Monastery": (140, 60, 140), "SeedBank": (90, 230, 200), "FestivalGround": (255, 150, 200),
    "RoughPasture": (196, 190, 130),
    "Rainforest": (24, 100, 50), "Mangrove": (50, 110, 90), "BambooGrove": (90, 150, 40), "BeechHanger": (70, 120, 50),
    "OakWood": (60, 110, 55), "PineWood": (40, 85, 60), "EvergreenWood": (90, 120, 70), "BirchWood": (110, 140, 100),
    "WildHeath": (150, 120, 130), "WildMeadow": (190, 205, 120), "WildScrub": (190, 170, 120), "WildSavanna": (200, 190, 110),
    "WildTundra": (170, 175, 160), "WildBog": (120, 120, 90), "Ice": (236, 241, 246), "Fell": (135, 125, 115), "AncientSite": (120, 80, 50),
}
GROUPS = [
    ("Settlements", ["City", "Town", "Village", "ResearchStation"]),
    ("Gardens and fields", ["Gardens", "Arable", "Paddies", "TeaTerraces", "Orchard", "Vineyard", "OliveGrove", "DatePalms", "Glasshouses"]),
    ("Pasture and coppice", ["Sheepfold", "Dairy", "RoughPasture", "Coppice", "Bamboo", "FishPonds", "Kelp"]),
    ("Energy and making", ["SolarFlowers", "WindFarm", "SmallHydro", "Quarry", "SaltPans", "TimberYard", "BrickWorks", "RailDepot"]),
    ("Other", ["ResearchCampus", "Observatory", "Monastery", "SeedBank", "FestivalGround", "AncientSite"]),
    ("Forests", ["Rainforest", "Mangrove", "BambooGrove", "BeechHanger", "OakWood", "PineWood", "EvergreenWood", "BirchWood"]),
    ("Wild", ["WildHeath", "WildMeadow", "WildScrub", "WildSavanna", "WildTundra", "WildBog", "Fell", "Ice"]),
]
RAIL = {"S": ((30, 30, 34), None), "B": ((150, 80, 30), None), "T": ((70, 70, 70), (4, 4)), "U": ((0, 220, 235), (5, 3))}
KIND_LABEL = {0: "city", 1: "town", 2: "village", 3: "station"}


def font(size, bold=False, italic=False):
    for name in (("georgiai.ttf" if italic else "arialbd.ttf" if bold else "arial.ttf"), "DejaVuSans.ttf"):
        try:
            return ImageFont.truetype(name, size)
        except OSError:
            pass
    return ImageFont.load_default()


def load():
    plan = json.load(open(PLAN, encoding="utf-8"))
    raw = open(RASTER, "rb").read()
    magic, w, h = struct.unpack_from("<iii", raw, 0)
    n = w * h
    off = 12
    cell = np.frombuffer(raw, dtype="<u2", count=n, offset=off).reshape(h, w)
    off += 2 * n
    water = np.frombuffer(raw, dtype=np.uint8, count=n, offset=off).reshape(h, w)
    off += n
    height = np.frombuffer(raw, dtype="<i2", count=n, offset=off).reshape(h, w).astype(np.float32) / 10
    return plan, cell, water, height


def latlon(x, y, z):
    return math.degrees(math.asin(max(-1, min(1, y)))), math.degrees(math.atan2(z, x))


def hillshade(height, px_metres):
    gy, gx = np.gradient(height, px_metres)
    light = np.array([-0.6, 0.6, 0.55])
    light /= np.linalg.norm(light)
    nz = 1 / np.sqrt(gx * gx + gy * gy + 1)
    shade = (-gx * light[0] * nz + gy * light[1] * nz + light[2] * nz)
    return np.clip(0.55 + 0.6 * shade, 0.45, 1.25)


class View:
    """A projection: lat/lon to pixels, equirectangular (whole world) or local (a crop, longitude scaled by cos lat)"""

    def __init__(self, width, height, lat0, lon0, span_lon, span_lat):
        self.w, self.h = width, height
        self.lat0, self.lon0, self.span_lon, self.span_lat = lat0, lon0, span_lon, span_lat

    def px(self, lat, lon):
        dlon = (lon - self.lon0 + 540) % 360 - 180
        return ((dlon / self.span_lon + 0.5) * self.w, (0.5 - (lat - self.lat0) / self.span_lat) * self.h)

    def grid(self):
        xs = (np.arange(self.w) + 0.5) / self.w - 0.5
        ys = 0.5 - (np.arange(self.h) + 0.5) / self.h
        lon = self.lon0 + xs * self.span_lon
        lat = self.lat0 + ys * self.span_lat
        return np.meshgrid(lat, (lon + 540) % 360 - 180, indexing="ij")


def sample_nearest(arr, lat, lon):
    h, w = arr.shape
    j = np.clip(((90 - lat) / 180 * h).astype(int), 0, h - 1)
    i = (((lon + 180) / 360 * w).astype(int)) % w
    return arr[j, i]


def sample_bilinear(arr, lat, lon):
    h, w = arr.shape
    fy = np.clip((90 - lat) / 180 * h - 0.5, 0, h - 1.001)
    fx = (lon + 180) / 360 * w - 0.5
    j0 = fy.astype(int)
    i0 = np.floor(fx).astype(int)
    ty, tx = fy - j0, fx - i0
    i0w, i1w = i0 % w, (i0 + 1) % w
    a = arr[j0, i0w] * (1 - tx) + arr[j0, i1w] * tx
    b = arr[j0 + 1, i0w] * (1 - tx) + arr[j0 + 1, i1w] * tx
    return a * (1 - ty) + b * ty


def cell_lookup(plan, lat, lon, cell_raster, exact):
    """Each pixel's cell: the raster's (whole world) or the true nearest site (crops)"""
    if not exact:
        return sample_nearest(cell_raster, lat, lon).astype(np.int32)
    approx = sample_nearest(cell_raster, lat, lon).astype(np.int32)
    cells = plan["cells"]
    ids = np.unique(approx)
    cand = set(ids.tolist())
    for c in ids.tolist():
        cand.update(cells[c]["neighbours"])
    cand = np.array(sorted(cand))
    sites = np.array([[cells[c]["x"], cells[c]["y"], cells[c]["z"]] for c in cand])
    la, lo = np.radians(lat), np.radians(lon)
    d = np.stack([np.cos(la) * np.cos(lo), np.sin(la), np.cos(la) * np.sin(lo)], -1).reshape(-1, 3)
    out = np.empty(len(d), dtype=np.int32)
    for s in range(0, len(d), 20000):
        out[s:s + 20000] = cand[np.argmax(d[s:s + 20000] @ sites.T, axis=1)]
    return out.reshape(lat.shape)


def draw(plan, cell_raster, water, height, view, exact, metres_per_px, labels=True, scale=1.0):
    cells = plan["cells"]
    uses = plan["useNames"]
    lat, lon = view.grid()
    cid = cell_lookup(plan, lat, lon, cell_raster, exact)
    use_colour = np.array([USE.get(uses[c["use"]], (255, 0, 255)) for c in cells], dtype=np.float32)
    prov = np.array([c["province"] for c in cells])
    img = use_colour[cid]

    h = sample_bilinear(height, lat, lon) if exact else sample_nearest(height, lat, lon)
    wat = sample_nearest(water, lat, lon)
    sea = (h <= 0) & (wat != 2) if exact else wat == 1
    lake = wat == 2
    land = ~sea
    shade = hillshade(np.where(land, h, 0), metres_per_px)
    img = img * shade[..., None]
    depth = np.clip(-h / 120, 0, 1)
    img[sea] = (np.array([60, 110, 170]) * (1 - depth[sea, None]) + np.array([24, 52, 100]) * depth[sea, None])
    img[lake & land] = USE["Lake"]

    # Cell borders (subtle) and province borders (strong), on land
    edge_c = np.zeros(cid.shape, bool)
    edge_p = np.zeros(cid.shape, bool)
    for dy, dx in ((0, 1), (1, 0)):
        a = cid[: cid.shape[0] - dy, : cid.shape[1] - dx]
        b = cid[dy:, dx:]
        diff = a != b
        edge_c[: cid.shape[0] - dy, : cid.shape[1] - dx] |= diff
        pd = (prov[a] != prov[b]) & (prov[a] >= 0) & (prov[b] >= 0)
        edge_p[: cid.shape[0] - dy, : cid.shape[1] - dx] |= pd
    if metres_per_px < 20:
        img[edge_c & land] *= 0.82
    img[edge_p] = (25, 20, 30)

    # Settlement outlines: a ring of the settlement's colour at its cells' edge, darker
    owner_settle = np.full(len(cells), -1)
    for s in plan["settlements"]:
        for c in s["cells"]:
            owner_settle[c] = s["id"]
    so = owner_settle[cid]
    edge_s = np.zeros(cid.shape, bool)
    for dy, dx in ((0, 1), (1, 0), (0, -1), (-1, 0)):
        rolled = np.roll(so, (dy, dx), axis=(0, 1))
        edge_s |= (so >= 0) & (rolled != so)
    img[edge_s] = (60, 10, 20)

    im = Image.fromarray(np.clip(img, 0, 255).astype(np.uint8))
    d = ImageDraw.Draw(im)

    def line(points, colour, width, dash=None):
        segs = [[]]
        last = None
        for p in points:
            x, y = view.px(*p)
            if last is not None and abs(x - last[0]) > view.w / 2:
                segs.append([])
            segs[-1].append((x, y))
            last = (x, y)
        for seg in segs:
            if len(seg) < 2:
                continue
            if not dash:
                d.line(seg, fill=colour, width=width, joint="curve")
                continue
            on, off = dash[0] * width, dash[1] * width
            acc, drawing = 0.0, True
            for (x0, y0), (x1, y1) in zip(seg, seg[1:]):
                L = math.hypot(x1 - x0, y1 - y0)
                t = 0.0
                while t < L:
                    step = min((on if drawing else off) - acc, L - t)
                    if drawing:
                        f0, f1 = t / L, (t + step) / L
                        d.line([(x0 + (x1 - x0) * f0, y0 + (y1 - y0) * f0), (x0 + (x1 - x0) * f1, y0 + (y1 - y0) * f1)], fill=colour, width=width)
                    t += step
                    acc += step
                    if acc >= (on if drawing else off) - 1e-9:
                        acc, drawing = 0.0, not drawing

    # Rivers
    for r in plan["rivers"]:
        p = r["points"]
        pts = [latlon(p[i], p[i + 1], p[i + 2]) for i in range(0, len(p), 3)]
        width = max(1, int(round((0.8 + min(3.0, r["flow"] * 2.5)) * scale)))
        line(pts, (70, 150, 230), width)

    # Railways, smoothed through the cell sites (Chaikin), each run in its own style
    def chaikin(pts, n=2):
        for _ in range(n):
            out = [pts[0]]
            for a, b in zip(pts, pts[1:]):
                out += [(a[0] * 0.75 + b[0] * 0.25, a[1] * 0.75 + b[1] * 0.25), (a[0] * 0.25 + b[0] * 0.75, a[1] * 0.25 + b[1] * 0.75)]
            out.append(pts[-1])
            pts = out
        return pts

    rw = max(2, int(round(2 * scale)))
    for r in plan["rails"]:
        if r.get("points"):
            # The plan's own smooth line (RailCorridorBuilder): a point every ~10 m, a kind per step
            f = r["points"]
            pts = [latlon(f[i], f[i + 1], f[i + 2]) for i in range(0, len(f), 3)]
            kinds = r["segs"]
            smooth = False
        else:
            cs = r["cells"]
            pts = [latlon(cells[c]["x"], cells[c]["y"], cells[c]["z"]) for c in cs]
            kinds = r["kinds"]
            smooth = True
        i = 0
        while i < len(kinds):
            j = i
            while j < len(kinds) and kinds[j] == kinds[i]:
                j += 1
            run = pts[i:j + 1]
            if len(run) >= 2:
                run = chaikin(run, 2) if smooth and len(run) > 2 else run
                colour, dash = RAIL[kinds[i]]
                width = rw + (1 if r["grade"] == "main" else 0)
                if kinds[i] == "S":
                    line(run, (250, 250, 250), width + 2)
                line(run, colour, width, dash)
            i = j

    # Stations, settlements, the elevator
    f_city, f_town, f_vil = font(int(15 * scale), True), font(int(12 * scale), True), font(int(10 * scale))
    placed = []
    for s in sorted(plan["settlements"], key=lambda s: s["kind"]):
        lat_s, lon_s = latlon(s["x"], s["y"], s["z"])
        x, y = view.px(lat_s, lon_s)
        if not (0 <= x < view.w and 0 <= y < view.h):
            continue
        if s["station"] >= 0:
            c = cells[s["station"]]
            sx, sy = view.px(*latlon(c["x"], c["y"], c["z"]))
            rr = 3 * scale + (1 if s["kind"] == 0 else 0)
            d.ellipse([sx - rr, sy - rr, sx + rr, sy + rr], fill=(255, 255, 255), outline=(20, 20, 20), width=max(1, int(scale)))
        px_, py_ = view.px(*latlon(s["padX"], s["padY"], s["padZ"]))
        if scale > 1.2:
            d.rectangle([px_ - 3 * scale, py_ - 3 * scale, px_ + 3 * scale, py_ + 3 * scale], outline=(0, 230, 240), width=2)
        if s.get("elevator"):
            r_ = 9 * scale
            star = [(x + r_ * math.cos(math.radians(90 + k * 36)) * (1 if k % 2 == 0 else 0.45),
                     y - r_ * math.sin(math.radians(90 + k * 36)) * (1 if k % 2 == 0 else 0.45)) for k in range(10)]
            d.polygon(star, fill=(0, 230, 240), outline=(0, 0, 0))
        if not labels:
            continue
        f = f_city if s["kind"] == 0 else f_town if s["kind"] == 1 else f_vil
        text = s["name"] + (" (elevator)" if s.get("elevator") else "")
        tx, ty = x + 6 * scale, y - 8 * scale
        bb = d.textbbox((tx, ty), text, font=f)
        for _ in range(4):
            if any(not (bb[2] < o[0] or bb[0] > o[2] or bb[3] < o[1] or bb[1] > o[3]) for o in placed):
                ty += 9 * scale
                bb = d.textbbox((tx, ty), text, font=f)
        placed.append(bb)
        colour = (255, 255, 255) if s["kind"] <= 1 else (255, 240, 220)
        d.text((tx, ty), text, font=f, fill=colour, stroke_width=max(2, int(2 * scale)), stroke_fill=(20, 15, 20))

    # Ancient sites: a brown triangle and the name in italics
    f_old = font(int(11 * scale), italic=True)
    for a in plan.get("ancients", []):
        x, y = view.px(*latlon(a["x"], a["y"], a["z"]))
        if not (0 <= x < view.w and 0 <= y < view.h):
            continue
        r_ = 5 * scale
        d.polygon([(x, y - r_), (x - r_, y + r_ * 0.8), (x + r_, y + r_ * 0.8)], fill=(150, 95, 50), outline=(30, 15, 5))
        if labels:
            d.text((x + 6 * scale, y - 2 * scale), a["name"], font=f_old, fill=(255, 225, 180), stroke_width=max(2, int(2 * scale)), stroke_fill=(50, 25, 10))
    return im


def legend(plan, width):
    counts = {}
    for c in plan["cells"]:
        u = plan["useNames"][c["use"]]
        counts[u] = counts.get(u, 0) + 1
    f, fb = font(13), font(14, True)
    cols = len(GROUPS)
    colw = width // (cols + 1)
    rows = max(len(g[1]) for g in GROUPS)
    im = Image.new("RGB", (width, 40 + rows * 19 + 90), (245, 243, 238))
    d = ImageDraw.Draw(im)
    for gi, (title, names) in enumerate(GROUPS):
        x = 12 + gi * colw
        d.text((x, 8), title, font=fb, fill=(20, 20, 20))
        for k, n in enumerate(names):
            y = 32 + k * 19
            d.rectangle([x, y, x + 14, y + 14], fill=USE[n], outline=(80, 80, 80))
            d.text((x + 20, y), f"{n} ({counts.get(n, 0)})", font=f, fill=(30, 30, 30))
    x = 12 + cols * colw
    d.text((x, 8), "Lines", font=fb, fill=(20, 20, 20))
    y = 32
    for k, (name, label) in enumerate([("S", "railway"), ("B", "bridge / viaduct"), ("T", "mountain tunnel"), ("U", "undersea glass tunnel")]):
        colour, dash = RAIL[name]
        if dash:
            for s in range(0, 34, dash[0] * 2 + dash[1] * 2):
                d.line([(x + s, y + 7), (x + s + dash[0] * 2, y + 7)], fill=colour, width=3)
        else:
            d.line([(x, y + 7), (x + 34, y + 7)], fill=colour, width=3)
        d.text((x + 40, y), label, font=f, fill=(30, 30, 30))
        y += 19
    d.line([(x, y + 7), (x + 34, y + 7)], fill=(70, 150, 230), width=3)
    d.text((x + 40, y), "river", font=f, fill=(30, 30, 30))
    y += 19
    d.ellipse([x + 12, y + 2, x + 22, y + 12], fill=(255, 255, 255), outline=(0, 0, 0))
    d.text((x + 40, y), "station", font=f, fill=(30, 30, 30))
    y += 19
    d.line([(x, y + 7), (x + 34, y + 7)], fill=(25, 20, 30), width=3)
    d.text((x + 40, y), "province border", font=f, fill=(30, 30, 30))
    y += 19
    d.polygon([(x + 17, y + 1), (x + 11, y + 13), (x + 23, y + 13)], fill=(150, 95, 50), outline=(30, 15, 5))
    d.text((x + 40, y), "ancient site (italic)", font=f, fill=(30, 30, 30))
    # Province summary line
    y0 = 40 + rows * 19 + 8
    parts = [f"{p['name']}: {p['cities']} cities, {p['towns']} towns, {p['villages'] + p['stations']} {'stations' if p['stations'] else 'villages'}, {p['area']:.0f} km²" for p in plan["provinces"]]
    d.text((12, y0), "   ".join(parts[:3]), font=f, fill=(20, 20, 20))
    d.text((12, y0 + 18), "   ".join(parts[3:]), font=f, fill=(20, 20, 20))
    rail_km = sum(r["length"] for r in plan["rails"]) / 1000
    d.text((12, y0 + 40), f"Humble Abode world plan, seed {plan['seed']}: {len(plan['cells'])} cells of ~{plan['cellSpacing']:.0f} m, "
           f"{len(plan['rivers'])} rivers, {len(plan['lakes'])} lakes, {len(plan['settlements'])} settlements, {rail_km:.0f} km of railway. "
           f"Cities bold, towns medium, villages small; the elevator's city has the star.", font=f, fill=(20, 20, 20))
    return im


def crop(plan, cell, water, height, lat0, lon0, span, size=(1400, 1000)):
    span_lat = span * size[1] / size[0]
    span_lon = span / max(0.2, math.cos(math.radians(lat0)))
    view = View(size[0], size[1], lat0, lon0, span_lon, span_lat)
    mpp = math.radians(span) * plan["radius"] / size[0]
    return draw(plan, cell, water, height, view, True, mpp, labels=True, scale=1.6)


def main():
    out = sys.argv[1] if len(sys.argv) > 1 and not sys.argv[1].startswith("--") else os.path.join(ROOT, "Temp", "world")
    os.makedirs(out, exist_ok=True)
    plan, cell, water, height = load()
    W = 2400
    view = View(W, W // 2, 0, 0, 360, 180)
    world = draw(plan, cell, water, height, view, False, plan["radius"] * 2 * math.pi / W)
    leg = legend(plan, W)
    sheet = Image.new("RGB", (W, world.height + leg.height), (255, 255, 255))
    sheet.paste(world, (0, 0))
    sheet.paste(leg, (0, world.height))
    sheet.save(os.path.join(out, "world.png"))
    print("wrote", os.path.join(out, "world.png"))

    crops = []
    if "--crop" in sys.argv:
        a = sys.argv[sys.argv.index("--crop") + 1].split(",")
        crops.append(("custom", float(a[0]), float(a[1]), float(a[2])))
    else:
        e = latlon(plan["elevatorX"], plan["elevatorY"], plan["elevatorZ"])
        crops.append(("elevator", e[0], e[1], 30))
        # The biggest cities of two other provinces, as samples of other country
        seen = set()
        for s in plan["settlements"]:
            pname = plan["provinces"][s["province"]]["name"]
            if s["kind"] == 0 and not s.get("elevator") and pname not in seen and len(crops) < 3 and pname in ("Thwaite", "Wintermarch", "Dryfield", "Carrowmoor"):
                seen.add(pname)
                la, lo = latlon(s["x"], s["y"], s["z"])
                crops.append((pname.lower(), la, lo, 30))
    for name, la, lo, span in crops:
        im = crop(plan, cell, water, height, la, lo, span)
        path = os.path.join(out, f"crop_{name}.png")
        im.save(path)
        print("wrote", path)


# ---- Settlement close-ups (layers 7 and 8: paths, blocks, plots and kit pieces) ----

PATH_STYLE = {  # kind: (colour, outline)
    "Walkway": ((252, 251, 246), (140, 130, 112)), "EdgeLane": ((214, 200, 160), (130, 115, 80)),
    "Cycle": ((120, 190, 120), (60, 110, 60)), "Road": ((110, 110, 118), (40, 40, 46)),
    "Track": ((176, 140, 90), (110, 80, 40)), "Canal": ((70, 140, 215), (30, 80, 150)),
    "Rail": ((70, 66, 70), (20, 20, 20)), "River": ((208, 202, 190), (40, 90, 170)), "SkyTram": ((0, 225, 240), None),
}
BLOCK_STYLE = {
    "Dwelling": (226, 208, 172), "Workshop": (205, 180, 150), "Civic": (190, 170, 230), "Hero": (255, 190, 60),
    "Plaza": (245, 235, 205), "Green": (150, 205, 120), "Garden": (185, 215, 140), "Station": (120, 120, 140),
    "Pad": (170, 230, 240), "Water": (120, 170, 220), "Verge": (175, 200, 150),
}
PATH_ORDER = ["Track", "EdgeLane", "Walkway", "Cycle", "Canal", "Road", "River", "Rail", "SkyTram"]


def frame_of(s):
    """A settlement's local frame (World.LocalFrame): origin, east and north as unit vectors"""
    o = np.array([s["x"], s["y"], s["z"]], dtype=np.float64)
    o /= np.linalg.norm(o)
    e = np.array([-o[2], 0.0, o[0]])
    e /= np.linalg.norm(e)
    n = np.cross(e, o)
    return o, e, n


def code(name):
    """A short label for a piece: the first word's first three letters and the other words' initials"""
    words = name.replace("(", "").split()
    return words[0][:3] + "".join(w[0] for w in words[1:3])


def settlement_view(plan, cell, water, height, sid, size=1300):
    """One settlement drawn in its own local frame: ground and cells faded behind, blocks by class, plot outlines,
    buildings with a piece code and a white front, paths by kind at their real width, bridges and steps marked"""
    s = plan["settlements"][sid]
    lay = next(l for l in plan["layouts"] if l["settlement"] == sid)
    kinds, classes, pieces = plan["pathKindNames"], plan["blockClassNames"], plan["pieceNames"]
    xs, ys = [], []
    for b in lay["blocks"]:
        xs += b["pts"][0::2]
        ys += b["pts"][1::2]
    x0, x1, y0, y1 = min(xs) - 45, max(xs) + 45, min(ys) - 45, max(ys) + 45
    span = max(x1 - x0, y1 - y0)
    ppm = size / span
    W = H = size
    cxm, cym = (x0 + x1) / 2, (y0 + y1) / 2

    def px(u, v):
        return ((u - cxm) * ppm + W / 2, H / 2 - (v - cym) * ppm)

    o, e, n = frame_of(s)
    R = plan["radius"]
    us = (np.arange(W) + 0.5 - W / 2) / ppm + cxm
    vs = (H / 2 - np.arange(H) - 0.5) / ppm + cym
    U, V = np.meshgrid(us, vs)
    q = o[None, None, :] + e[None, None, :] * (U / R)[..., None] + n[None, None, :] * (V / R)[..., None]
    q /= np.linalg.norm(q, axis=-1, keepdims=True)
    lat = np.degrees(np.arcsin(np.clip(q[..., 1], -1, 1)))
    lon = np.degrees(np.arctan2(q[..., 2], q[..., 0]))
    cid = cell_lookup(plan, lat, lon, cell, True)
    cells = plan["cells"]
    uses = plan["useNames"]
    use_colour = np.array([USE.get(uses[c["use"]], (255, 0, 255)) for c in cells], dtype=np.float32)
    img = use_colour[cid]
    h = sample_bilinear(height, lat, lon)
    wat = sample_nearest(water, lat, lon)
    sea = (h <= 0.3) & (wat != 2)
    lake = wat == 2
    img = img * hillshade(np.where(sea, 0, h), 1 / ppm)[..., None]
    img = img * 0.55 + 255 * 0.45
    img[sea] = (90, 140, 200)
    img[lake & ~sea] = USE["Lake"]
    im = Image.fromarray(np.clip(img, 0, 255).astype(np.uint8)).convert("RGBA")
    d = ImageDraw.Draw(im, "RGBA")

    # Blocks, plots, buildings
    f_code = font(max(9, int(min(14, 4.2 * ppm))), True)
    for b in lay["blocks"]:
        pts = [px(b["pts"][i], b["pts"][i + 1]) for i in range(0, len(b["pts"]), 2)]
        d.polygon(pts, fill=BLOCK_STYLE[classes[b["cls"]]] + (235,), outline=(90, 80, 70, 255))
    for p in lay["plots"]:
        pts = [px(p["pts"][i], p["pts"][i + 1]) for i in range(0, len(p["pts"]), 2)]
        d.polygon(pts, outline=(120, 105, 90, 255))
    for p in lay["plots"]:
        if p["piece"] < 0:
            continue
        a = math.radians(p["yaw"])
        f = np.array([math.cos(a), math.sin(a)])  # the front's direction
        t = np.array([-f[1], f[0]])
        c = np.array([p["x"], p["y"]])
        hw, hd = p["w"] / 2, p["d"] / 2
        corners = [c + t * hw + f * hd, c - t * hw + f * hd, c - t * hw - f * hd, c + t * hw - f * hd]
        cls = classes[lay["blocks"][p["block"]]["cls"]]
        fill = tuple(int(v * 0.55) for v in BLOCK_STYLE[cls]) + (255,)
        d.polygon([px(*k) for k in corners], fill=fill, outline=(20, 20, 20, 255))
        d.line([px(*(c + t * hw + f * hd)), px(*(c - t * hw + f * hd))], fill=(255, 255, 255, 255), width=max(1, int(ppm * 0.8)))
        if p["w"] * ppm > 14 and p["d"] * ppm > 10:
            cx, cy = px(*c)
            d.text((cx, cy), code(pieces[p["piece"]]), font=f_code, fill=(255, 255, 255, 255), anchor="mm", stroke_width=1, stroke_fill=(0, 0, 0, 255))

    # River corridors: stone quays either side of the bed, the river drawn over them
    for p in lay["paths"]:
        if kinds[p["kind"]] == "River":
            d.line([px(p["pts"][0], p["pts"][1]), px(p["pts"][2], p["pts"][3])], fill=(208, 202, 190, 255), width=max(2, int(round(p["width"] * ppm))))
    # Rivers in their beds (the same half width the planner uses: 2 + min(10, 3 flow))
    for r in plan["rivers"]:
        p = r["points"]
        pts = []
        for i in range(0, len(p), 3):
            dv = np.array(p[i:i + 3])
            k = dv @ o
            if k < 0.99:
                continue
            pts.append(px(R * (dv @ e) / k, R * (dv @ n) / k))
        if len(pts) > 1:
            d.line(pts, fill=(70, 140, 220, 255), width=max(2, int((4 + min(20, r["flow"] * 6)) * ppm)), joint="curve")

    # Paths by kind at their width; bridges outlined brown, steps dotted; the sky tram dashed on top
    for kind in PATH_ORDER:
        for p in lay["paths"]:
            if kinds[p["kind"]] != kind or kind == "River":
                continue
            a, b = px(p["pts"][0], p["pts"][1]), px(p["pts"][2], p["pts"][3])
            colour, edge = PATH_STYLE[kind]
            wpx = max(2, int(round(p["width"] * ppm)))
            L = math.hypot(b[0] - a[0], b[1] - a[1])
            if kind == "SkyTram":
                steps = max(1, int(L / 10))
                for k in range(0, steps, 2):
                    t0, t1 = k / steps, min(1, (k + 1) / steps)
                    d.line([(a[0] + (b[0] - a[0]) * t0, a[1] + (b[1] - a[1]) * t0), (a[0] + (b[0] - a[0]) * t1, a[1] + (b[1] - a[1]) * t1)],
                           fill=(0, 200, 230, 255), width=max(2, int(ppm * 1.6)))
                continue
            if p["flags"] & 1:
                d.line([a, b], fill=(140, 80, 30, 255), width=wpx + 4)
            elif edge:
                d.line([a, b], fill=edge + (255,), width=wpx + 2)
            d.line([a, b], fill=colour + (255,), width=wpx)
            if kind == "Rail":
                d.line([a, b], fill=(230, 230, 230, 255), width=max(1, wpx // 6))
            if p["flags"] & 2:
                for k in range(0, int(L), 6):
                    t = k / max(1, L)
                    x, y = a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t
                    d.ellipse([x - 1, y - 1, x + 1, y + 1], fill=(90, 70, 50, 255))

    # Title, counts, scale bar
    pname = plan["provinces"][s["province"]]["name"]
    title = f"{s['name']}: {KIND_LABEL[s['kind']]} in {pname} ({lay['style']})"
    built = sum(1 for p in lay["plots"] if p["piece"] >= 0)
    km = {}
    for p in lay["paths"]:
        k = kinds[p["kind"]]
        km[k] = km.get(k, 0) + math.hypot(p["pts"][2] - p["pts"][0], p["pts"][3] - p["pts"][1])
    sub = f"hero: {s['hero']}.  {len(lay['blocks'])} blocks, {len(lay['plots'])} plots, {built} buildings.  " + \
          ", ".join(f"{k} {v:.0f} m" for k, v in sorted(km.items(), key=lambda kv: -kv[1]))
    d.rectangle([0, 0, W, 54], fill=(250, 248, 242, 235))
    d.text((10, 6), title, font=font(20, True), fill=(20, 20, 20, 255))
    d.text((10, 32), sub, font=font(13), fill=(40, 40, 40, 255))
    bar = 50 * ppm
    d.rectangle([W - 20 - bar, H - 26, W - 20, H - 20], fill=(20, 20, 20, 255))
    d.text((W - 20 - bar, H - 44), "50 m", font=font(13, True), fill=(20, 20, 20, 255))

    # Key: classes, kinds, piece codes used here
    used = sorted({pieces[p["piece"]] for p in lay["plots"] if p["piece"] >= 0})
    key = Image.new("RGB", (W, 130), (250, 248, 242))
    k = ImageDraw.Draw(key)
    f = font(12)
    for i, (name, colour) in enumerate(BLOCK_STYLE.items()):
        xx, yy = 10 + (i % 6) * 120, 8 + (i // 6) * 18
        k.rectangle([xx, yy, xx + 12, yy + 12], fill=colour, outline=(80, 80, 80))
        k.text((xx + 16, yy - 1), name, font=f, fill=(20, 20, 20))
    for i, kind in enumerate(PATH_ORDER):
        xx, yy = 10 + (i % 6) * 120, 50 + (i // 6) * 18
        k.line([(xx, yy + 6), (xx + 22, yy + 6)], fill=PATH_STYLE[kind][0], width=6)
        k.text((xx + 28, yy - 1), kind, font=f, fill=(20, 20, 20))
    legend_text = "Pieces: " + ", ".join(f"{code(u)} {u}" for u in used)
    k.text((10, 90), legend_text, font=f, fill=(20, 20, 20))
    k.text((10, 108), "Brown edge: bridge; dots: steps; white bar: a building's front; cyan dashes: sky tram.", font=f, fill=(20, 20, 20))
    out = Image.new("RGB", (W, H + key.height), (255, 255, 255))
    out.paste(im.convert("RGB"), (0, 0))
    out.paste(key, (0, H))
    return out


def settlements_main(out, names):
    os.makedirs(out, exist_ok=True)
    plan, cell, water, height = load()
    by_name = {s["name"].lower(): s["id"] for s in plan["settlements"]}
    for name in names:
        sid = by_name[name.lower()]
        im = settlement_view(plan, cell, water, height, sid)
        path = os.path.join(out, f"settlement_{plan['settlements'][sid]['name'].lower().replace(' ', '_')}.png")
        im.save(path)
        print("wrote", path)


if __name__ == "__main__":
    if "--settlements" in sys.argv:
        settlements_main(sys.argv[1], sys.argv[sys.argv.index("--settlements") + 1].split(","))
    else:
        main()
