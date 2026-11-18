"""Tallies a bake report: how many baked models match the graphs they came from, and names every one that does not.

    python tools/ada3d-bake-tally.py [report]     # default: Temp/ada3d-bake/report.txt, the last bake job's

A model matches when its bake has the original graph's size, triangle count and area of every colour (Ada3DBake's
comparison, both built with the same values). Prints the counts for plain bakes and for variants, then each model
that was not baked, differs, or has open edges, with the bake's own words. --quiet prints the counts only.
"""
import os
import re
import sys

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))


def main():
    args = [a for a in sys.argv[1:] if not a.startswith("--")]
    path = args[0] if args else os.path.join(ROOT, "Temp", "ada3d-bake", "report.txt")
    with open(path, encoding="utf-8") as f:
        lines = f.read().splitlines()
    document = None
    counts = dict(documents=0, baked=0, same=0, differs=0, uncompared=0, unbaked=0, open=0, variants=0, vsame=0, vdiffers=0, vuncompared=0, vunbaked=0, vopen=0)
    trouble = []
    for i, line in enumerate(lines):
        match = re.match(r"Ada3D bake: Assets/Ada3D/Models/(.+)\.ada3d(.*)", line)
        if match:
            document = match.group(1)
            counts["documents"] += 1
            if "FAILED" in match.group(2) or "no object" in match.group(2):
                counts["unbaked"] += 1
                trouble.append((document, "NOT BAKED", match.group(2).strip(": ")))
            continue
        text = line.strip()
        if text.startswith("variant "):
            counts["variants"] += 1
            if "not baked" in text:
                counts["vunbaked"] += 1
                trouble.append((document, "VARIANT NOT BAKED", text))
            elif "original " not in text:
                counts["vuncompared"] += 1
            elif "the same size and triangles" in text and "painted the same" in text:
                counts["vsame"] += 1
            else:
                counts["vdiffers"] += 1
                trouble.append((document, "VARIANT DIFFERS", text[:300]))
            if "open edges: 0" not in text and "not baked" not in text:
                counts["vopen"] += 1
            continue
        if ": not baked" in text:
            counts["unbaked"] += 1
            trouble.append((document, "NOT BAKED", text))
        elif " -> Assets/Ada3D/Baked" in text:
            counts["baked"] += 1
            following = lines[i + 1:i + 4]
            described = following[0] if following else ""
            compared = next((l.strip() for l in following if l.strip().startswith("original ")), None)
            if "open edges: 0" not in described:
                counts["open"] += 1
                trouble.append((document, "OPEN EDGES", described.strip()[-60:]))
            if compared is None:
                counts["uncompared"] += 1
                trouble.append((document, "NOT COMPARED", "no graph of its name beside it"))
            elif "the same size and triangles" in compared and "painted the same" in compared:
                counts["same"] += 1
            else:
                counts["differs"] += 1
                trouble.append((document, "DIFFERS", compared.split(";", 1)[1].strip()[:300] if ";" in compared else compared[:300]))
    print(f"documents {counts['documents']}: baked {counts['baked']}, not baked {counts['unbaked']}")
    print(f"  the same as the original: {counts['same']}, differ: {counts['differs']}, not compared: {counts['uncompared']}, with open edges: {counts['open']}")
    print(f"variants {counts['variants']}: the same {counts['vsame']}, differ {counts['vdiffers']}, not compared (given a plot or a curve) {counts['vuncompared']}, "
          f"not baked {counts['vunbaked']}, with open edges {counts['vopen']}")
    if "--quiet" not in sys.argv:
        for document, what, why in trouble:
            print(f"  {what}  {document}: {why}")


if __name__ == "__main__":
    main()
