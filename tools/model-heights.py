"""Writes the height table the cell loading reads (Layout.HeightTable) from the Ada3D bakes on disk, without the editor.

    python tools/model-heights.py            # writes Assets/Generated/Layout/Model Heights.json
    python tools/model-heights.py --check    # exit 1 if the file on disk differs from the bakes

Each baked mesh under Assets/Ada3D/Baked keeps its measured bounds (m_LocalAABB); how far it stands above its root is the
centre's y plus the extent's. The editor writes the same file after a bake (Ada3DVariants.WriteHeights): this is for
when no bake may be run. Read only but for the one file it writes.
"""
import os
import re
import sys

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
BAKED = os.path.join(ROOT, "Assets", "Ada3D", "Baked")
TABLE = os.path.join(ROOT, "Assets", "Generated", "Layout", "Model Heights.json")
BOUNDS = re.compile(r"^  m_LocalAABB:\s*\n\s*m_Center: \{x: [^,]+, y: ([^,]+), z: [^}]+\}\s*\n\s*m_Extent: \{x: [^,]+, y: ([^,]+), z: [^}]+\}", re.M)


def tops():
    found = {}
    for folder, _, files in os.walk(BAKED):
        for name in files:
            if not name.endswith(".asset"):
                continue
            path = os.path.join(folder, name)
            with open(path, encoding="utf-8", errors="replace") as f:
                match = BOUNDS.search(f.read())
            if match:
                key = os.path.relpath(path, BAKED).replace(os.sep, "/")[:-len(".asset")]
                found[key] = float(match.group(1)) + float(match.group(2))
    return found


def text(found):
    lines = ['{"models":[']
    keys = sorted(found, key=lambda k: k.encode("utf-16-be"))
    for i, key in enumerate(keys):
        escaped = key.replace("\\", "\\\\").replace('"', '\\"')
        lines.append(f'{{"path":"{escaped}","top":{found[key]:.3f}}}' + ("," if i < len(keys) - 1 else ""))
    lines.append("]}")
    return "\n".join(lines) + "\n"


def main():
    made = text(tops())
    if "--check" in sys.argv:
        with open(TABLE, encoding="utf-8", newline="") as f:
            same = f.read() == made
        print("the table matches the bakes" if same else "the table differs from the bakes")
        return 0 if same else 1
    with open(TABLE, "w", encoding="utf-8", newline="") as f:
        f.write(made)
    print(f"{made.count('path')} models' heights written to {os.path.relpath(TABLE, ROOT)}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
