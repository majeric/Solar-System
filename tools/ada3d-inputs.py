"""What the graphs the game places are given as it runs: the size of "bake each variant".

    python tools/ada3d-inputs.py [--list]

Reads each graph asset the graph library records as in use (no editor, no Ada3D) and sorts it by its own inputs:
none (one bake is the model), numbers and colours only (a bake for each set of values the world uses), or geometry
(a curve, a region or points handed in as the game builds a place: no fixed list of variants exists). Prints the
counts and, for each input name, how many graphs take it. --list names the graphs of each sort.
Plan: docs/geometry-nodes/ada3d-building-kits-plan.md.
"""
import collections
import importlib.util
import os
import re
import sys

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
KINDS = ["Float", "Int", "Bool", "Vector", "Color", "String", "Geometry", "Object"]


def inputs_of(path):
    """The (name, kind, live) of each of the top graph's inputs: the first MonoBehaviour named as the file is."""
    with open(path, encoding="utf-8", errors="replace") as f:
        text = f.read()
    name = os.path.splitext(os.path.basename(path))[0]
    for document in text.split("\n--- !u!")[1:]:
        if not re.search(r"^  m_Name: " + re.escape(name) + r"\s*$", document, re.M):
            continue
        block = re.search(r"^  inputs:(.*?)^  outputs:", document, re.M | re.S)
        if not block:
            return []
        found = []
        for entry in re.split(r"^  - name: ", block.group(1), flags=re.M)[1:]:
            kind = re.search(r"^    kind: (\d+)", entry, re.M)
            live = re.search(r"^    live: (\d+)", entry, re.M)
            found.append((entry.splitlines()[0].strip(), KINDS[int(kind.group(1))] if kind else "?", bool(live and live.group(1) == "1")))
        return found
    return None


def main():
    spec = importlib.util.spec_from_file_location("parity", os.path.join(ROOT, "tools", "ada3d-parity.py"))
    parity = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(parity)
    sorts = collections.defaultdict(list)
    names = collections.Counter()
    for graph in sorted(parity.in_use()):
        path = os.path.join(ROOT, "Assets", "GeometryNodes", graph)
        if not os.path.exists(path):
            sorts["not found"].append(graph)
            continue
        inputs = inputs_of(path)
        if inputs is None:
            sorts["not read"].append(graph)
            continue
        geometry = [n for n, k, _ in inputs if k == "Geometry"]
        values = [n for n, k, _ in inputs if k not in ("Geometry", "Object")]
        for n, k, _ in inputs:
            names[f"{n} ({k})"] += 1
        if geometry:
            sorts["given geometry as the game runs"].append(f"{graph}: {', '.join(geometry)}" + (f"; and {', '.join(values)}" if values else ""))
        elif values:
            sorts["given numbers or colours"].append(f"{graph}: {', '.join(values)}")
        else:
            sorts["no inputs: one bake"].append(graph)
    for sort, graphs in sorts.items():
        print(f"{len(graphs):4d}  {sort}")
    print("inputs, by how many graphs take them:")
    for name, count in names.most_common(40):
        print(f"  {count:4d}  {name}")
    if "--list" in sys.argv:
        for sort, graphs in sorts.items():
            print(f"\n{sort}:")
            for graph in graphs:
                print("  " + graph)


if __name__ == "__main__":
    main()
