"""How far the game's models are from converting to Ada3D: the measure of done for the conversion.

    python tools/ada3d-parity.py [--all] [--list]

Runs Ada3D's converter over every graph under Assets/GeometryNodes (no editor: about 15 s, or a few minutes with the
graphs also run), and sets its report beside the graph library's record of which graphs the game places
(docs/journal/graph-library.json, status "in use"). Prints how many of those convert clean, how many of the clean ones
ran, and each node kind Ada3D still lacks with the number of in-use graphs needing it. Done is every in-use graph
clean and run. --all counts every graph, not only those in use. --list names each graph that is not clean.
--run also runs the clean graphs in Ada3D (slower). Plan: docs/geometry-nodes/ada3d-building-kits-plan.md.
"""
import collections
import json
import os
import re
import shutil
import subprocess
import sys
import tempfile

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
GRAPHS = os.path.join(ROOT, "Assets", "GeometryNodes")
# Folders of graphs the game places that are not under Assets/GeometryNodes
EXTRA_ROOTS = ["Assets/Resources/HumbleAbode/Ruins"]


def ada3d_folder():
    with open(os.path.join(ROOT, "Packages", "manifest.json"), encoding="utf-8") as f:
        package = json.load(f)["dependencies"]["com.ada3d.graph"]
    return os.path.normpath(os.path.join(package[len("file:"):], "..", ".."))


def in_use():
    with open(os.path.join(ROOT, "docs", "journal", "graph-library.json"), encoding="utf-8") as f:
        library = json.load(f)
    entries = library if isinstance(library, list) else library.get("entries") or library.get("graphs") or library.get("items") or []
    used = set()
    for entry in entries:
        if entry.get("status") != "in use":
            continue
        paths = [entry.get("path")] + [v.get("path") if isinstance(v, dict) else v for v in entry.get("variants") or []]
        for path in paths:
            if path:
                used.add(path.replace("\\", "/").replace("Assets/GeometryNodes/", ""))
    # ...and every graph the worlds' plans place (Ada3DVariants' list), which is surer than the library's record: the
    # wild's tufts, bushes, flowers, rocks and reeds are filed under Landscape, as references, and placed by the million
    listed = os.path.join(ROOT, "Assets", "Ada3D", "Models", "variants.json")
    if os.path.exists(listed):
        with open(listed, encoding="utf-8") as f:
            for graph in json.load(f)["graphs"]:
                if not graph.startswith("Resources/"):
                    used.add(graph + ".asset")
    return used


def main():
    everything = "--all" in sys.argv
    out = tempfile.mkdtemp(prefix="ada3d-parity-")
    args = ["dotnet", "run", "--project", "Ada3D.Harness", "--", "unity-convert", GRAPHS, out]
    if "--run" not in sys.argv:
        args.append("--no-run")
    converted = subprocess.run(args, cwd=ada3d_folder(), capture_output=True, text=True)
    report = os.path.join(out, "conversion-report.md")
    if not os.path.exists(report):
        sys.exit("the converter wrote no report:\n" + converted.stdout[-2000:] + converted.stderr[-2000:])
    rows = {}
    with open(report, encoding="utf-8") as f:
        for line in f:
            match = re.match(r"\| (.+?\.asset) \| (\d+) \| (\d+) \| (.+) \|$", line.rstrip())
            if match:
                rows[match.group(1).replace("\\", "/")] = match.group(4)
    shutil.rmtree(out, ignore_errors=True)

    # The graphs the game places from outside Assets/GeometryNodes (the ruins): all of them count as placed
    outside = set()
    for folder in EXTRA_ROOTS:
        there = tempfile.mkdtemp(prefix="ada3d-parity-")
        more = ["dotnet", "run", "--no-build", "--project", "Ada3D.Harness", "--", "unity-convert", os.path.join(ROOT, *folder.split("/")), there]
        if "--run" not in sys.argv:
            more.append("--no-run")
        subprocess.run(more, cwd=ada3d_folder(), capture_output=True, text=True)
        report = os.path.join(there, "conversion-report.md")
        if os.path.exists(report):
            with open(report, encoding="utf-8") as f:
                for line in f:
                    match = re.match(r"\| (.+?\.asset) \| (\d+) \| (\d+) \| (.+) \|$", line.rstrip())
                    if match:
                        path = folder + "/" + match.group(1).replace("\\", "/")
                        rows[path] = match.group(4)
                        outside.add(path)
        shutil.rmtree(there, ignore_errors=True)

    used = in_use() | outside
    wanted = sorted(rows) if everything else sorted(p for p in rows if p in used)
    kinds = collections.Counter()
    clean, ran, failed, lacking = 0, 0, [], []
    for path in wanted:
        status = rows[path]
        if status.startswith("clean"):
            clean += 1
            if "ran:" in status:
                ran += 1
            elif "--run" in sys.argv:
                failed.append((path, status))
        else:
            lacking.append((path, status))
            for kind in re.findall(r"`([^`]+)`", status):
                kinds[kind] += 1
    what = "graphs" if everything else "graphs the game places"
    print(f"{len(wanted)} {what} ({len(rows)} graphs in all, {len(used)} in use by the library's record, {len(used - set(rows))} of those not found by the converter)")
    print(f"convert clean: {clean}" + (f", of which ran without a problem: {ran}" if "--run" in sys.argv else ""))
    print(f"not clean: {len(lacking)}, lacking {len(kinds)} node kinds:")
    for kind, count in kinds.most_common():
        print(f"  {count:4d}  {kind}")
    for path, status in failed:
        print(f"  CLEAN BUT DID NOT RUN  {path}: {status}")
    if "--list" in sys.argv:
        for path, status in lacking:
            print(f"  {path}: {status}")


if __name__ == "__main__":
    main()
