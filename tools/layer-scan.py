"""Finds z-fighting in the layout world by reading the baked cell plans, no editor needed.

Everything laid on the fine ground (lanes, town ways, verges, junction patches, river beds) sits the same 4 cm above it
(LayoutEdges.LaidLift, LayoutRivers.LaidLift), so any two that overlap in plan are at the same height and fight, at any
distance. This lays out each cell's footprints as LayoutEdges does and reports the overlaps.

    python tools/layer-scan.py                       # every cell, a summary and the worst places
    python tools/layer-scan.py --min-area 4          # report overlaps of at least this many square metres (default 1)
    python tools/layer-scan.py --csv Temp/layers.csv # every overlap (default Temp/layer-scan.csv)
    python tools/layer-scan.py --lay-given-lanes     # also lay lanes a town's way took over, to prove it finds them

Read only. Stops itself at 4 minutes and says so, whatever it has done (the testing rule's limit is 5).

Sees: the 2D footprints in the plans. Doesn't see: meshes built at run time (walls, hedges, tiles, bridges, buildings), or
a way's short ease onto a socket. A way crossing a river is broken by a bridge, so with a river only overlaps running
along it (within 25 degrees) are reported. A way over a river's channel lies in the channel under the water, if laid.
"""
import argparse
import csv
import math
import os
import struct
import sys
import time

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
PACK = os.path.join(ROOT, "Assets", "Generated", "Layout", "Humble Abode Cells Plan.pack")
MAGIC, VERSION, ONE_SIDED = 0x4B435049, 18, 17
TIME_LIMIT = 240

# Enums as in the game
EDGE_LANE = 1
RIVER = 1
PATH_NAMES = {1: "Street", 2: "Edge path", 3: "Terrace path"}
LEVEL_CROSSING, OVER_BRIDGE, UNDER_BRIDGE, FORD, LANE_BRIDGE, REFUSED = range(6)
PAST_WATER, SKEWED_WAY = 1, 5  # WayCrossings
WATER_UP_THE_BANKS = 0.6  # LayoutRivers

VERGE = 1
PIECE = 30  # Strips are cut into pieces this long (m), for the grid
GRID = 64  # The grid's cell (m)
ALONG_RIVER = math.cos(math.radians(25))
COLOUR = {"Lane": "earth", "Junction": "earth", "Street": "paving", "Edge path": "paving", "Terrace path": "paving", "Paved junction": "paving", "Verge": "green", "River": "water"}


class Bytes:
    """Reads a cell's record as BinaryReader does"""

    def __init__(self, data, at):
        self.data, self.at = data, at

    def take(self, form):
        values = struct.unpack_from("<" + form, self.data, self.at)
        self.at += struct.calcsize("<" + form)
        return values

    def one(self, form):
        return self.take(form)[0]

    def skip(self, size):
        self.at += size


def read_plan(r, version):
    """The parts of CellPlan.Read this scan needs; the same order, the rest skipped"""
    p = {"cell": r.one("i"), "seed": r.take("3f")}
    count = r.one("B")
    p["corners"], p["neighbours"], p["edges"] = [], [], []
    for _ in range(count):
        p["corners"].append(r.take("2f"))
        p["neighbours"].append(r.one("i"))
        p["edges"].append(r.one("B"))
    r.skip(4 + 8 + 12 + 4 + 1)  # use, cover, shore, band; wetness, usable; region, settlement, ring; terrace step; station
    r.skip(r.one("i") * 8)  # outline
    p["rivers"] = []
    for _ in range(r.one("i")):
        kind, _margin, track = r.take("Bf?")
        r.skip(4)
        edit, bore = r.take("??")
        n = r.one("i")
        points, halves, sides = [], [], []
        for _ in range(n):
            points.append(r.take("2f"))
            width = r.one("f")
            r.skip(4 if track else 0)
            half, side = r.take("2f") if edit else (width / 2, 0)
            r.skip((8 if edit else 0) + (8 if edit and version >= VERSION else 0) + (1 if bore else 0))
            halves.append(half)
            sides.append(side)
        if kind == RIVER and n >= 2:
            p["rivers"].append((points, halves, sides))
    r.skip(r.one("i") * 17)  # spots
    r.skip(r.one("i") * 9)  # specials
    p["paths"] = [r.take("B2f2f3f2f2f") for _ in range(r.one("i"))]
    for _ in range(r.one("i")):  # plots
        r.skip(4)
        r.skip(r.one("i") * 8)
    for _ in range(r.one("i")):  # benches
        r.skip(4)
        r.skip(r.one("i") * 8)
    p["lane"] = r.one("f")
    r.skip(4)  # square sine
    r.skip(r.one("i") * 29)  # portals
    r.skip(r.one("i") * 28)  # turnouts
    for _ in range(count):  # sides
        r.skip(1)
        r.skip(r.one("B") * 8)
    r.skip(r.one("i") * 14)  # features
    p["lane_ends"] = [r.take("2f") for _ in range(count)]
    p["nodes"] = [r.take("2f") if r.one("?") else p["corners"][k] for k in range(count)]
    p["junctions"] = []
    for _ in range(r.one("i")):
        paved = r.one("?")
        p["junctions"].append((paved, [r.take("2f") for _ in range(r.one("i"))]))
    p["crossings"] = []
    for _ in range(r.one("i")):
        p["crossings"].append(r.take("BB2f2ff"))
    r.skip(r.one("i") * 34)  # tiles
    p["gaps"] = []
    for _ in range(r.one("i")):
        edge, start, end = r.take("Bff")
        r.skip(2 + 48)
        p["gaps"].append((edge, start, end))
    return p


def cross(a, b):
    return (a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0])


def dot(a, b):
    return a[0] * b[0] + a[1] * b[1] + a[2] * b[2]


def unit(a):
    m = math.sqrt(dot(a, a))
    return (a[0] / m, a[1] / m, a[2] / m)


def frame(seed):
    """CellPlan.Frame"""
    up = unit(seed)
    east = unit(cross((0, 1, 0) if abs(up[1]) < 0.9 else (1, 0, 0), up))
    return east, cross(up, east)


def to_world(seed, axes, x, y):
    east, north = axes
    v = unit((seed[0] + east[0] * x + north[0] * y, seed[1] + east[1] * x + north[1] * y, seed[2] + east[2] * x + north[2] * y))
    m = math.sqrt(dot(seed, seed))
    return (v[0] * m, v[1] * m, v[2] * m)


def to_local(seed, axes, point):
    s = dot(seed, seed) / dot(point, seed)
    d = (point[0] * s - seed[0], point[1] * s - seed[1], point[2] * s - seed[2])
    return dot(d, axes[0]), dot(d, axes[1])


def river_meetings(p, a, b):
    """WayCrossings.Along for rivers: where a way's middle line crosses one, and how far along it the crossing reaches"""
    length = math.hypot(b[0] - a[0], b[1] - a[1])
    along = ((b[0] - a[0]) / length, (b[1] - a[1]) / length)
    found = []
    for points, halves, sides in p["rivers"]:
        for i in range(len(points) - 1):
            q0, q1 = points[i], points[i + 1]
            ex, ey = q1[0] - q0[0], q1[1] - q0[1]
            denominator = (b[0] - a[0]) * ey - (b[1] - a[1]) * ex
            if abs(denominator) < 1e-9:
                continue
            s = ((q0[0] - a[0]) * ey - (q0[1] - a[1]) * ex) / denominator
            t = ((q0[0] - a[0]) * (b[1] - a[1]) - (q0[1] - a[1]) * (b[0] - a[0])) / denominator
            if not (0 <= s <= 1 and 0 <= t <= 1):
                continue
            size = math.hypot(ex, ey)
            sine = max(abs(along[0] * ey / size - along[1] * ex / size), 1 / 3)
            half = halves[i] + (halves[i + 1] - halves[i]) * t
            side = sides[i] + (sides[i + 1] - sides[i]) * t
            skew = SKEWED_WAY * math.sqrt(1 - sine * sine) / sine
            found.append(((q0[0] + ex * t, q0[1] + ey * t), 2 * (half + side * WATER_UP_THE_BANKS + PAST_WATER) / sine + skew))
    return found


def broken(start, end, gaps):
    """A way's stretches between its gaps"""
    laid, stretches = start, []
    for g in sorted(gaps) + [(end, end)]:
        if g[0] - laid >= 1:
            stretches.append((laid, min(g[0], end)))
        laid = max(laid, g[1])
    return stretches


def gap(a, axes, along, centre, reach, start, end):
    """LayoutEdges.Gap: the stretch of a way a crossing takes, or None"""
    c = to_local(a, axes, centre)
    at = c[0] * along[0] + c[1] * along[1]
    gap_start, gap_end = max(start, at - reach), min(end, at + reach)
    if gap_start - start < 1:
        gap_start = start
    if end - gap_end < 1:
        gap_end = end
    return (gap_start, gap_end) if gap_end - gap_start >= 1 else None


class Scan:
    def __init__(self):
        self.footprints = []  # (layer, cell, name)
        self.pieces = []  # (footprint, four or three points, direction)
        self.seen = set()

    def footprint(self, layer, cell, name):
        self.footprints.append((layer, cell, name))
        return len(self.footprints) - 1

    def fresh(self, kind, a, b):
        """Whether a way or a paved junction hasn't been laid yet: LayoutEdges keys them by their two ends on two grids
        half a metre apart, and a match on either is the same one"""
        keys = []
        for grid in (0, 0.5):
            ends = sorted(tuple(round(v + grid) for v in p) for p in (a, b))
            keys.append((kind, grid, ends[0], ends[1]))
        new = not any(k in self.seen for k in keys)
        self.seen.update(keys)
        return new

    def strip(self, f, a, axes, along, start, end, near, far):
        """A way's strip from start to end (m from a), between two offsets across it, in pieces"""
        length = end - start
        if length < 1:
            return
        side = (-along[1], along[0])
        count = max(1, math.ceil(length / PIECE))

        def at(t, across):
            return to_world(a, axes, along[0] * t + side[0] * across, along[1] * t + side[1] * across)

        for i in range(count):
            t0, t1 = start + length * i / count, start + length * (i + 1) / count
            points = [at(t0, near), at(t1, near), at(t1, far), at(t0, far)]
            self.pieces.append((f, points, unit(tuple(points[1][j] - points[0][j] for j in range(3)))))

    def lay(self, p, stretches, layer, cell, name, a, axes, along, near, far):
        f = self.footprint(layer, cell, name)
        for start, end in stretches:
            self.strip(f, a, axes, along, start, end, near, far)

    def plan(self, p, lay_given):
        seed, axes0, cell, count = p["seed"], frame(p["seed"]), p["cell"], len(p["corners"])

        def world(q):
            return to_world(seed, axes0, q[0], q[1])

        for k in range(count):
            next_k = (k + 1) % count
            given = math.isnan(p["lane_ends"][k][0])
            if p["edges"][k] != EDGE_LANE or cell >= p["neighbours"][k] or p["nodes"][k] == p["nodes"][next_k] or (given and not lay_given):
                continue
            a, b = world(p["nodes"][k]), world(p["nodes"][next_k])
            axes = frame(a)
            d = to_local(a, axes, b)
            total = math.hypot(d[0], d[1])
            along = (d[0] / total, d[1] / total)
            ends = (0, 0) if given else p["lane_ends"][k]
            start, end = ends[0], total - ends[1]
            gaps = []
            for kind, edge, cx, cy, _ax, _ay, span in p["crossings"]:
                if edge == k and kind != UNDER_BRIDGE:
                    g = gap(a, axes, along, world((cx, cy)), span / 2, start, end)
                    if g:
                        gaps.append(g)
            gaps += [(s, e) for edge, s, e in p["gaps"] if edge == k]
            half = p["lane"] / 2
            self.lay(p, broken(start, end, gaps), "Lane", cell, f"lane on edge {k}" + (" (given way)" if given else ""), a, axes, along, -half, half)

        for way in p["paths"]:
            kind, ax, ay, bx, by, width, trim_a, trim_b, verge_al, verge_ar, verge_bl, verge_br = way
            if math.hypot(bx - ax, by - ay) < 1:
                continue
            a, b = world((ax, ay)), world((bx, by))
            if not self.fresh("way", a, b):
                continue
            axes = frame(a)
            d = to_local(a, axes, b)
            total = math.hypot(d[0], d[1])
            along = (d[0] / total, d[1] / total)
            half = width / 2
            name = PATH_NAMES.get(kind, "Way")
            gaps = []
            dx, dy = (bx - ax) / math.hypot(bx - ax, by - ay), (by - ay) / math.hypot(bx - ax, by - ay)
            for centre, span in river_meetings(p, (ax + dx * trim_a, ay + dy * trim_a), (bx - dx * trim_b, by - dy * trim_b)):
                g = gap(a, axes, along, world(centre), span / 2, trim_a, total - trim_b)
                if g:
                    gaps.append(g)
            self.lay(p, broken(trim_a, total - trim_b, gaps), name, cell, name.lower(), a, axes, along, -half, half)
            self.lay(p, broken(verge_al, total - verge_bl, gaps), "Verge", cell, f"verge of {name.lower()}", a, axes, along, half, half + VERGE)
            self.lay(p, broken(verge_ar, total - verge_br, gaps), "Verge", cell, f"verge of {name.lower()}", a, axes, along, -half - VERGE, -half)

        for paved, points in p["junctions"]:
            node = world(points[0])
            if paved and not self.fresh("j", node, node):
                continue
            f = self.footprint("Paved junction" if paved else "Junction", cell, "junction patch")
            rim = points[1:]
            for i in range(len(rim)):
                triangle = [node, world(rim[i]), world(rim[(i + 1) % len(rim)])]
                self.pieces.append((f, triangle, None))

        for points, halves, _sides in p["rivers"]:
            f = self.footprint("River", cell, "river bed")
            for i in range(len(points) - 1):
                (x0, y0), (x1, y1) = points[i], points[i + 1]
                length = math.hypot(x1 - x0, y1 - y0)
                if length < 0.01:
                    continue
                sx, sy = (y0 - y1) / length, (x1 - x0) / length
                h0, h1 = halves[i], halves[i + 1]
                quad = [world((x0 + sx * h0, y0 + sy * h0)), world((x1 + sx * h1, y1 + sy * h1)), world((x1 - sx * h1, y1 - sy * h1)), world((x0 - sx * h0, y0 - sy * h0))]
                self.pieces.append((f, quad, unit(tuple(world((x1, y1))[j] - world((x0, y0))[j] for j in range(3)))))


def clip_area(a, b):
    """The area two convex outlines share (Sutherland-Hodgman)"""
    sign = 0
    area = 0
    for i in range(len(b)):
        area += b[i - 1][0] * b[i][1] - b[i][0] * b[i - 1][1]
    sign = 1 if area > 0 else -1
    out = a
    for i in range(len(b)):
        if not out:
            return 0, None
        p, q = b[i - 1], b[i]
        ex, ey = q[0] - p[0], q[1] - p[1]
        kept = []
        for j in range(len(out)):
            s, e = out[j - 1], out[j]
            ds = (ex * (s[1] - p[1]) - ey * (s[0] - p[0])) * sign
            de = (ex * (e[1] - p[1]) - ey * (e[0] - p[0])) * sign
            if (ds >= 0) != (de >= 0):
                t = ds / (ds - de)
                kept.append((s[0] + (e[0] - s[0]) * t, s[1] + (e[1] - s[1]) * t))
            if de >= 0:
                kept.append(e)
        out = kept
    if len(out) < 3:
        return 0, None
    area = 0
    cx, cy = 0, 0
    for i in range(len(out)):
        area += out[i - 1][0] * out[i][1] - out[i][0] * out[i - 1][1]
        cx += out[i][0]
        cy += out[i][1]
    return abs(area) / 2, (cx / len(out), cy / len(out))


def overlaps(scan, deadline):
    """Every pair of footprints sharing ground: {(a, b): [area, place, cell]}"""
    grid = {}
    boxes = []
    for i, (_f, points, _d) in enumerate(scan.pieces):
        low = tuple(min(p[j] for p in points) for j in range(3))
        high = tuple(max(p[j] for p in points) for j in range(3))
        boxes.append((low, high))
        for x in range(math.floor(low[0] / GRID), math.floor(high[0] / GRID) + 1):
            for y in range(math.floor(low[1] / GRID), math.floor(high[1] / GRID) + 1):
                for z in range(math.floor(low[2] / GRID), math.floor(high[2] / GRID) + 1):
                    grid.setdefault((x, y, z), []).append(i)

    found = {}
    tested = set()
    for number, members in enumerate(grid.values()):
        if number % 2000 == 0 and time.time() > deadline:
            return found, False
        for m, i in enumerate(members):
            fa, pa, da = scan.pieces[i]
            la, ha = boxes[i]
            for j in members[m + 1:]:
                fb, pb, db = scan.pieces[j]
                if fa == fb:
                    continue
                lb, hb = boxes[j]
                if ha[0] < lb[0] or hb[0] < la[0] or ha[1] < lb[1] or hb[1] < la[1] or ha[2] < lb[2] or hb[2] < la[2]:
                    continue
                layers = scan.footprints[fa][0], scan.footprints[fb][0]
                if layers == ("River", "River"):
                    continue
                if "River" in layers and (da is None or db is None or abs(dot(da, db)) < ALONG_RIVER):
                    continue
                if (i, j) in tested:
                    continue
                tested.add((i, j))
                origin = pa[0]
                east, north = frame(origin)

                def flat(point):
                    d = (point[0] - origin[0], point[1] - origin[1], point[2] - origin[2])
                    return dot(d, east), dot(d, north)

                area, place = clip_area([flat(q) for q in pa], [flat(q) for q in pb])
                if area <= 0:
                    continue
                pair = (fa, fb) if fa < fb else (fb, fa)
                entry = found.setdefault(pair, [0, place, origin, east, north])
                entry[0] += area
    return found, True


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--pack", default=PACK)
    parser.add_argument("--min-area", type=float, default=1)
    parser.add_argument("--csv", default=os.path.join(ROOT, "Temp", "layer-scan.csv"))
    parser.add_argument("--lay-given-lanes", action="store_true")
    args = parser.parse_args()
    begun = time.time()
    deadline = begun + TIME_LIMIT

    with open(args.pack, "rb") as f:
        data = f.read()
    magic, version, count = struct.unpack_from("<iii", data, 0)
    if magic != MAGIC or version not in (VERSION, ONE_SIDED):
        sys.exit(f"cell pack version {version}, this reads {VERSION}: update read_plan from CellPlan.Read")
    offsets = struct.unpack_from(f"<{count}q", data, 12)

    scan = Scan()
    given = 0
    for c in range(count):
        if c % 500 == 0 and time.time() > deadline:
            print(f"CUT SHORT at {TIME_LIMIT} s reading cell {c} of {count}")
            break
        plan = read_plan(Bytes(data, offsets[c]), version)
        given += sum(1 for k, e in enumerate(plan["lane_ends"]) if math.isnan(e[0]) and plan["edges"][k] == EDGE_LANE and plan["cell"] < plan["neighbours"][k])
        scan.plan(plan, args.lay_given_lanes)
    print(f"{count} cells, {len(scan.footprints)} footprints, {len(scan.pieces)} pieces, {given} lanes given way to a town, read in {time.time() - begun:.0f} s")

    found, finished = overlaps(scan, deadline)
    if not finished:
        print(f"CUT SHORT at {TIME_LIMIT} s: what follows is only what it reached")

    rows = []
    for (fa, fb), (area, place, origin, east, north) in found.items():
        if area < args.min_area:
            continue
        la, ca, na = scan.footprints[fa]
        lb, cb, nb = scan.footprints[fb]
        at = tuple(origin[j] + east[j] * place[0] + north[j] * place[1] for j in range(3))
        pair = " / ".join(sorted((la, lb)))
        rows.append((pair, area, COLOUR[la] != COLOUR[lb], ca, na, cb, nb, at))
    rows.sort(key=lambda r: -r[1])
    # A river is in the plan of every cell it reaches, so one overlap can come up from each
    once, kept = set(), []
    for r in rows:
        key = (r[0], round(r[7][0] / 5), round(r[7][1] / 5), round(r[7][2] / 5))
        if key not in once:
            once.add(key)
            kept.append(r)
    rows = kept

    summary = {}
    for r in rows:
        entry = summary.setdefault(r[0], [0, 0, r[2]])
        entry[0] += 1
        entry[1] += r[1]
    print(f"\n{len(rows)} overlaps of {args.min_area} m2 or more ({len(found)} of any size), {time.time() - begun:.0f} s")
    print(f"{'Layers':<32}{'Overlaps':>9}{'Area m2':>10}  Colours")
    for pair, (n, area, differ) in sorted(summary.items(), key=lambda kv: -kv[1][1]):
        print(f"{pair:<32}{n:>9}{area:>10.0f}  {'differ: shows' if differ else 'same: hidden'}")
    print("\nWorst that show (different colours):")
    for r in [r for r in rows if r[2]][:12]:
        print(f"  {r[1]:7.1f} m2  {r[0]:<30} cell {r[3]} (site layout-cell-{r[3]}), at {r[7][0]:.0f} {r[7][1]:.0f} {r[7][2]:.0f}")

    os.makedirs(os.path.dirname(args.csv), exist_ok=True)
    with open(args.csv, "w", newline="", encoding="utf-8") as f:
        w = csv.writer(f)
        w.writerow(["layers", "area_m2", "colours_differ", "cell_a", "what_a", "cell_b", "what_b", "x", "y", "z"])
        for r in rows:
            w.writerow([r[0], f"{r[1]:.2f}", r[2], r[3], r[4], r[5], r[6], f"{r[7][0]:.1f}", f"{r[7][1]:.1f}", f"{r[7][2]:.1f}"])
    print(f"\nAll of them: {args.csv}")


if __name__ == "__main__":
    main()
