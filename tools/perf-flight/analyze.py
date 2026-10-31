"""Summarises a flight's .tsv: frames over 30 and 50 ms of PlayerLoop, the worst frame per builder, GC in the slow
frames, allocation, and the slow builder frames' biggest markers. usage: python tools/perf-flight/analyze.py before [after]"""
import os
import sys
from collections import Counter

HERE = os.path.join(os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__)))), "Temp", "perf-flight")


def load(label):
    rows = []
    with open(os.path.join(HERE, label + ".tsv"), encoding="utf-8") as f:
        next(f)
        for line in f:
            if line.startswith("#"):
                continue
            p = line.rstrip("\n").split("\t")
            if len(p) < 9:
                continue
            rows.append(dict(frame=int(p[0]), total=float(p[1]), loop=float(p[2]), edges=float(p[3]), ground=float(p[4]),
                             rivers=float(p[5]), gc=float(p[6]), gcb=float(p[7]), kb=int(p[8]), detail=p[9] if len(p) > 9 else ""))
    return rows


def summary(label):
    rows = load(label)
    n = len(rows)
    out = [f"== {label}: {n} frames"]
    loops = sorted(r["loop"] for r in rows)
    out.append(f"PlayerLoop median {loops[n // 2]:.1f} ms, p99 {loops[int(n * 0.99)]:.1f}, max {loops[-1]:.1f}")
    out.append(f"frames over 30 ms (PlayerLoop): {sum(r['loop'] > 30 for r in rows)}, over 50 ms: {sum(r['loop'] > 50 for r in rows)}")
    for b in ("edges", "ground", "rivers"):
        v = sorted(r[b] for r in rows)
        out.append(f"{b}: worst {v[-1]:.1f} ms, frames over 4 ms {sum(x > 4 for x in v)}, over 8 ms {sum(x > 8 for x in v)}, mean {sum(v) / n:.2f}")
    builders = sorted(r["edges"] + r["ground"] + r["rivers"] for r in rows)
    out.append(f"all builders a frame: worst {builders[-1]:.1f}, p99 {builders[int(n * 0.99)]:.1f}, mean {sum(builders) / n:.2f}")
    slow = [r for r in rows if r["loop"] > 30]
    out.append(f"GC.Collect: {sum(r['gc'] > 0 for r in rows)} frames, total {sum(r['gc'] for r in rows):.0f} ms, worst {max(r['gc'] for r in rows):.1f};"
               f" in the slow frames {sum(r['gc'] for r in slow):.0f} ms over {sum(r['gc'] > 0 for r in slow)} of them; inside builders {sum(r['gcb'] for r in rows):.0f} ms")
    kb = sorted(r["kb"] for r in rows)
    out.append(f"allocation a frame: mean {sum(kb) / n:.0f} KB, p90 {kb[int(n * 0.9)]} KB, max {kb[-1]} KB")
    c = Counter()
    for r in rows:
        for part in r["detail"].split(" || ")[0].split(" | ")[1:]:
            who, _, rest = part.partition(":")
            for item in rest.split():
                name, _, ms = item.rpartition("=")
                c[(who, name)] = max(c[(who, name)], float(ms))
    names = {"0": "edges", "1": "ground", "2": "rivers"}
    out.append("biggest markers inside slow builder frames:")
    for (who, name), ms in sorted(c.items(), key=lambda x: -x[1])[:25]:
        out.append(f"  {names.get(who, who)}: {name} {ms:.1f}")
    return "\n".join(out)


if __name__ == "__main__":
    for label in sys.argv[1:]:
        print(summary(label))
