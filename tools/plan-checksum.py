"""Checks that the streamers' planning for Humble Abode hasn't changed (PlanChecksum.cs; docs/shared-builder-plan.md).

    python tools/plan-checksum.py run baseline     # every cell, in the editor but not in play, under 2 minutes; waits its turn
    python tools/plan-checksum.py run step-3       # the same, then compared with the baseline
    python tools/plan-checksum.py compare a b      # two runs: how many cells differ, in which planner, and the first few
    python tools/plan-checksum.py control          # proves it catches a change: one cell's corner moved in a copy of the pack.
                                                   # A run of its own, so it needs Majeric's OK. Nothing baked is touched

Runs are kept in Snapshots/plan-checksum/ (<label>.tsv, one line a cell). Exit code 0 only if everything compared is the same.
Stops waiting at 150 s and says so. Approved by Majeric for steps 3 to 7 of the plan, each run under 2 minutes.
"""
import os
import struct
import subprocess
import sys
import time

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
FOLDER = os.path.join(ROOT, "Snapshots", "plan-checksum")
RESULT = os.path.join(ROOT, "Temp", "plan-checksum.txt")
UNITY = os.path.join(ROOT, "tools", "unity.py")
PACK = os.path.join(ROOT, "Assets", "Generated", "Layout", "Humble Abode Cells Plan.pack")
CONTROL_PACK = "Temp/plan-checksum-control.pack"
LONGEST = 150


def read(label):
    with open(os.path.join(FOLDER, label + ".tsv"), encoding="utf-8") as f:
        rows = [line.rstrip("\n").split("\t") for line in f]
    return rows[0], {r[0]: r[1:] for r in rows[1:]}


def compare(a, b):
    head, first = read(a)
    _, second = read(b)
    if first.keys() != second.keys():
        print(f"{a} has {len(first)} cells, {b} has {len(second)}")
        return 1
    differ = {name: [] for name in head[1:]}
    for cell, values in first.items():
        for name, x, y in zip(head[1:], values, second[cell]):
            if x != y:
                differ[name].append(cell)
    total = sum(len(v) for v in differ.values())
    for name, found in differ.items():
        print(f"{name}: {len(found)} cells differ" + (f", first {', '.join(found[:12])}" if found else ""))
    print(f"SAME: {a} and {b}, {len(first)} cells" if total == 0 else f"DIFFERENT: {a} and {b}")
    return 0 if total == 0 else 1


def job(label, pack=None):
    """Under the editor lock"""
    if os.path.exists(RESULT):
        os.remove(RESULT)
    extra = f', "{pack}"' if pack else ""
    answer = subprocess.run([sys.executable, UNITY, "eval", f'return PlanChecksum.Start("{label}"{extra});'], cwd=ROOT, capture_output=True, text=True).stdout.strip()
    print(answer)
    if "started" not in answer or "not started" in answer:
        return 1
    start = time.time()
    while time.time() - start < LONGEST:
        if os.path.exists(RESULT):
            with open(RESULT, encoding="utf-8") as f:
                text = f.read()
            print(text[:1500])
            return 0 if text.startswith("done") else 1
        time.sleep(1)
    print(f"cut short: no result after {LONGEST} s")
    return 1


def control():
    """A cell with ways, a river and a wood has its first corner moved 0.5 m east in a copy of the pack: the run must name it"""
    head, rows = read("baseline")
    edges, rivers, woods = head.index("edges") - 1, head.index("rivers") - 1, head.index("woods") - 1
    empty = "0" * 16
    common = max(set(r[edges] for r in rows.values()), key=[r[edges] for r in rows.values()].count)
    cell = next(int(c) for c, r in rows.items() if r[rivers] != empty and r[woods] != empty and r[edges] != common)
    with open(PACK, "rb") as f:
        data = bytearray(f.read())
    _, _, count = struct.unpack_from("<iii", data, 0)
    record = struct.unpack_from("<q", data, 12 + 8 * cell)[0]
    corner = record + 4 + 12 + 1  # after the cell's number, its seed and its count of corners
    struct.pack_into("<f", data, corner, struct.unpack_from("<f", data, corner)[0] + 0.5)
    path = os.path.join(ROOT, CONTROL_PACK)
    with open(path, "wb") as f:
        f.write(data)
    print(f"cell {cell} of {count} moved in {CONTROL_PACK}")
    try:
        code = subprocess.run([sys.executable, UNITY, "--who", "plan-checksum", "locked", "plan checksum control", "--", sys.executable, os.path.abspath(__file__), "job", "control", CONTROL_PACK], cwd=ROOT).returncode
    finally:
        os.remove(path)
    if code != 0:
        return code
    # (a difference is the point here)
    found = compare("baseline", "control")
    print(f"control: the run {'caught' if found else 'MISSED'} the change to cell {cell}")
    os.remove(os.path.join(FOLDER, "control.tsv"))
    return 0 if found else 1


def main():
    if len(sys.argv) == 2 and sys.argv[1] == "control":
        return control()
    if len(sys.argv) < 3:
        print(__doc__)
        return 1
    cmd = sys.argv[1]
    if cmd == "compare":
        return compare(sys.argv[2], sys.argv[3])
    if cmd == "job":
        return job(sys.argv[2], sys.argv[3] if len(sys.argv) > 3 else None)
    if cmd == "run":
        label = sys.argv[2]
        code = subprocess.run([sys.executable, UNITY, "--who", "plan-checksum", "locked", "plan checksum", "--", sys.executable, os.path.abspath(__file__), "job", label], cwd=ROOT).returncode
        if code == 0 and label != "baseline" and os.path.exists(os.path.join(FOLDER, "baseline.tsv")):
            return compare("baseline", label)
        return code
    print(__doc__)
    return 1


if __name__ == "__main__":
    sys.exit(main())
