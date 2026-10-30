"""Compares two dumps mesh by mesh: counts, triangles, colours and cover exactly; positions and normals by the largest
difference. usage: python tools/perf-flight/compare.py old new"""
import os, struct, sys
from collections import defaultdict
import numpy as np
HERE = os.path.join(os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__)))), "Temp", "perf-flight")
def load(label):
    d = defaultdict(list)
    for line in open(os.path.join(HERE, label + "-dump.tsv"), encoding="utf-8"):
        p = line.rstrip("\n").split("\t")
        if len(p) == 7:
            d[(p[0], p[1], p[2], p[3], p[4], p[5])].append(int(p[6]))
    return d, open(os.path.join(HERE, label + "-dump.bin"), "rb").read()
def arrays(b, at, n):
    v = np.frombuffer(b, "<f4", n * 3, at).reshape(-1, 3)
    m = struct.unpack_from("<i", b, at + n * 12)[0]
    return v, np.frombuffer(b, "<f4", m * 3, at + n * 12 + 4).reshape(-1, 3)
(a, ba), (b, bb) = load(sys.argv[1]), load(sys.argv[2])
for who in ("ground", "edges", "rivers"):
    ka = {k for k in a if k[0] == who}; kb = {k for k in b if k[0] == who}
    cells_a = {k[1] for k in ka}; cells_b = {k[1] for k in kb}
    both = cells_a & cells_b
    ia = {k for k in ka if k[1] in both}; ib = {k for k in kb if k[1] in both}
    same = ia & ib
    verts = 0; worst = 0.0; worstn = 0.0; exact = 0
    for k in same:
        n = int(k[3])
        for x, y in zip(a[k], b[k]):
            (va, na), (vb, nb) = arrays(ba, x, n), arrays(bb, y, n)
            verts += n
            if n:
                worst = max(worst, float(np.abs(va - vb).max()))
                if len(na) and len(na) == len(nb):
                    worstn = max(worstn, float(np.abs(na - nb).max()))
            exact += int(va.tobytes() == vb.tobytes())
    print(f"{who}: {len(cells_a)}/{len(cells_b)} cells, {len(both)} in both; meshes old {len(ia)}, new {len(ib)}, matched on counts+triangles+colours {len(same)} ({exact} bit-exact); {verts} vertices, largest position difference {worst:.6f}, normal {worstn:.6f}")
    for k in sorted(ia ^ ib)[:10]:
        print("  unmatched", "old" if k in ia else "new", k[1:5])
