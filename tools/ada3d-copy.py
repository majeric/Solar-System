"""Copy graphs to Ada3D documents and bake them: the whole round in one command.

    python tools/ada3d-copy.py [--only "Kit Parts/Town Kit"] [--force] [--no-create]

1. Tools > Ada3D > Create Copy Graphs (Ada3DCopyGraphs.CreateAll) in the editor, under the editor lock.
2. Ada3D's converter (unity-convert) on Assets/Ada3D/Sources, into a temporary folder.
3. Each .ada3d into Assets/Ada3D/Models in the same folders. A document that was changed since it was last
   converted has been edited in Ada3D, and is Majeric's: it is left alone unless --force.
4. Tools > Ada3D > Bake all models (Ada3DBake), and the report.

Plan: docs/geometry-nodes/ada3d-building-kits-plan.md. Never run while the game is playing: unity.py checks.
"""
import argparse
import hashlib
import json
import os
import shutil
import subprocess
import sys
import tempfile

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
SOURCES = os.path.join(ROOT, "Assets", "Ada3D", "Sources")
MODELS = os.path.join(ROOT, "Assets", "Ada3D", "Models")
LEDGER = os.path.join(MODELS, "converted.json")


def ada3d_folder():
    """Ada3D's repository, found from where the package is referenced in Packages/manifest.json."""
    with open(os.path.join(ROOT, "Packages", "manifest.json"), encoding="utf-8") as f:
        package = json.load(f)["dependencies"]["com.ada3d.graph"]
    path = package[len("file:"):]
    return os.path.normpath(os.path.join(path, "..", ".."))


def unity(*args):
    result = subprocess.run([sys.executable, os.path.join(ROOT, "tools", "unity.py"), "--who", "ada3d-copy", *args], cwd=ROOT, capture_output=True, text=True)
    out = (result.stdout + result.stderr).strip()
    if result.returncode != 0:
        sys.exit(f"unity.py {args[0]} failed:\n{out}")
    return out


def digest(path):
    with open(path, "rb") as f:
        return hashlib.sha256(f.read()).hexdigest()


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--only", default="", help="a folder under Assets/Ada3D/Sources to convert, such as \"Kit Parts/Town Kit\"")
    parser.add_argument("--force", action="store_true", help="convert over documents changed since their last conversion")
    parser.add_argument("--no-create", action="store_true", help="skip Create Copy Graphs")
    args = parser.parse_args()

    if not args.no_create:
        print(unity("eval", "var all = Heliopause.GeometryNodes.Editor.Ada3DCopyGraphs.CreateAll(); UnityEditor.AssetDatabase.SaveAssets(); return \"copy graphs: \" + all.Count;").splitlines()[-1])

    source = os.path.join(SOURCES, *args.only.split("/")) if args.only else SOURCES
    out = tempfile.mkdtemp(prefix="ada3d-copy-")
    converted = subprocess.run(["dotnet", "run", "--project", "Ada3D.Harness", "--", "unity-convert", source, out], cwd=ada3d_folder(), capture_output=True, text=True)
    lines = [line for line in converted.stdout.splitlines() if line.startswith(("Converted", "Of the"))]
    print("\n".join(lines) if lines else converted.stdout[-2000:] + converted.stderr[-2000:])
    report = os.path.join(out, "conversion-report.md")
    if os.path.exists(report):
        with open(report, encoding="utf-8") as f:
            for line in f:
                if line.startswith("|") and ".asset" in line and "clean; ran" not in line:
                    print("  NOT CLEAN " + line.strip())

    ledger = {}
    if os.path.exists(LEDGER):
        with open(LEDGER, encoding="utf-8") as f:
            ledger = json.load(f)
    base = os.path.join(MODELS, *args.only.split("/")) if args.only else MODELS
    kept = []
    for folder, _, files in os.walk(out):
        for name in files:
            if not name.endswith(".ada3d"):
                continue
            made = os.path.join(folder, name)
            target = os.path.join(base, os.path.relpath(made, out))
            key = os.path.relpath(target, MODELS).replace("\\", "/")
            if os.path.exists(target) and not args.force and ledger.get(key) != digest(target):
                kept.append(key)
                continue
            os.makedirs(os.path.dirname(target), exist_ok=True)
            shutil.copyfile(made, target)
            ledger[key] = digest(target)
    with open(LEDGER, "w", encoding="utf-8", newline="\n") as f:
        json.dump(ledger, f, indent=1, sort_keys=True)
    shutil.rmtree(out, ignore_errors=True)
    for key in kept:
        print(f"  kept as it is (changed since its last conversion, so edited in Ada3D): {key}")

    print(unity("eval", "UnityEditor.AssetDatabase.Refresh(); return Ada3DBake.BakeAll();"))


if __name__ == "__main__":
    main()
