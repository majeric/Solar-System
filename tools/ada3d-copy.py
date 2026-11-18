"""Copy graphs to Ada3D documents and bake them: the whole round in one command.

    python tools/ada3d-copy.py --game                 # every graph the game places that converts as it is
    python tools/ada3d-copy.py [--only "Kit Parts/Town Kit"] [--force] [--no-create]   # the hand-made copy graphs

--game is the way the conversion is done (Majeric, 2026-11-17: all the models the game uses, to completion): Ada3D's
converter over Assets/GeometryNodes, and every graph the graph library records as in use that converted clean and ran
is filed under Assets/Ada3D/Models in its own folders and baked. As Ada3D gains the node kinds it lacks
(tools/ada3d-parity.py), running it again brings the rest. Without --game, the older hand-made copies:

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
# Folders of graphs the game places that are not under Assets/GeometryNodes
EXTRA_ROOTS = ["Assets/Resources/HumbleAbode/Ruins"]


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


def bake(under=""):
    """Bakes every document (or those under a folder) as an editor job, a document a frame, and prints its report."""
    import time
    folder = os.path.join(ROOT, "Temp", "ada3d-bake")
    for name in ("progress.txt", "report.txt"):
        if os.path.exists(os.path.join(folder, name)):
            os.remove(os.path.join(folder, name))
    print(unity("eval", "UnityEditor.AssetDatabase.Refresh(); return \"refreshed\";").splitlines()[-1])
    print(unity("eval", f"return Ada3DBake.StartAll(\"{under}\");").splitlines()[-1])
    progress = ""
    for _ in range(600):
        time.sleep(1)
        try:
            with open(os.path.join(folder, "progress.txt"), encoding="utf-8") as f:
                progress = f.read().strip()
        except OSError:
            continue
        if progress.startswith(("done", "stopped")):
            break
    print("bake: " + progress)
    report = os.path.join(folder, "report.txt")
    if os.path.exists(report):
        with open(report, encoding="utf-8") as f:
            print(f.read().rstrip())


def digest(path):
    with open(path, "rb") as f:
        return hashlib.sha256(f.read()).hexdigest()


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--only", default="", help="a folder under Assets/Ada3D/Sources to convert, such as \"Kit Parts/Town Kit\"")
    parser.add_argument("--force", action="store_true", help="convert over documents changed since their last conversion")
    parser.add_argument("--no-create", action="store_true", help="skip Create Copy Graphs")
    parser.add_argument("--game", action="store_true", help="convert the game's own graphs (those in use that convert clean), not the hand-made copies")
    parser.add_argument("--no-bake", action="store_true", help="file the documents and stop before baking")
    parser.add_argument("--bake-only", action="store_true", help="bake what is filed already, converting nothing")
    args = parser.parse_args()
    if args.game:
        args.no_create = True
    if args.bake_only:
        bake(args.only)
        return

    if not args.no_create:
        print(unity("eval", "var all = Heliopause.GeometryNodes.Editor.Ada3DCopyGraphs.CreateAll(); UnityEditor.AssetDatabase.SaveAssets(); return \"copy graphs: \" + all.Count;").splitlines()[-1])

    source = os.path.join(SOURCES, *args.only.split("/")) if args.only else SOURCES
    if args.game:
        source = os.path.join(ROOT, "Assets", "GeometryNodes")
    out = tempfile.mkdtemp(prefix="ada3d-copy-")
    converted = subprocess.run(["dotnet", "run", "--project", "Ada3D.Harness", "--", "unity-convert", source, out], cwd=ada3d_folder(), capture_output=True, text=True)
    lines = [line for line in converted.stdout.splitlines() if line.startswith(("Converted", "Of the"))]
    print("\n".join(lines) if lines else converted.stdout[-2000:] + converted.stderr[-2000:])
    report = os.path.join(out, "conversion-report.md")
    ready = None
    if os.path.exists(report):
        ran = set()
        with open(report, encoding="utf-8") as f:
            for line in f:
                if line.startswith("|") and ".asset" in line:
                    if "clean; ran" in line:
                        ran.add(line.split("|")[1].strip().replace("\\", "/")[:-len(".asset")])
                    elif not args.game:
                        print("  NOT CLEAN " + line.strip())
        if args.game:
            import importlib.util
            spec = importlib.util.spec_from_file_location("parity", os.path.join(ROOT, "tools", "ada3d-parity.py"))
            parity = importlib.util.module_from_spec(spec)
            spec.loader.exec_module(parity)
            used = {p[:-len(".asset")] for p in parity.in_use()}
            ready = ran & used
            print(f"graphs the game places that converted clean and ran: {len(ready)} of {len(used)}")

    # The graphs the game places from outside Assets/GeometryNodes (the ruins, kept under Assets/Resources): every one
    # that converts clean and runs is filed under Models/Resources in its own folders
    extra = []
    if args.game:
        for folder in EXTRA_ROOTS:
            there = tempfile.mkdtemp(prefix="ada3d-copy-")
            run = subprocess.run(["dotnet", "run", "--no-build", "--project", "Ada3D.Harness", "--", "unity-convert", os.path.join(ROOT, *folder.split("/")), there],
                                 cwd=ada3d_folder(), capture_output=True, text=True)
            clean = set()
            report = os.path.join(there, "conversion-report.md")
            if os.path.exists(report):
                with open(report, encoding="utf-8") as f:
                    for line in f:
                        if line.startswith("|") and ".asset" in line and "clean; ran" in line:
                            clean.add(line.split("|")[1].strip().replace("\\", "/")[:-len(".asset")])
            print(f"{folder}: {len(clean)} converted clean and ran" + ("" if run.returncode == 0 else " (the converter failed)"))
            extra.append((there, os.path.join(MODELS, *folder.split("/")[1:]), clean))

    ledger = {}
    if os.path.exists(LEDGER):
        with open(LEDGER, encoding="utf-8") as f:
            ledger = json.load(f)
    base = os.path.join(MODELS, *args.only.split("/")) if args.only else MODELS
    kept = []
    for out, base, ready in [(out, base, ready)] + extra:
      for folder, _, files in os.walk(out):
        for name in files:
            if not name.endswith(".ada3d"):
                continue
            made = os.path.join(folder, name)
            if ready is not None and os.path.relpath(made, out).replace("\\", "/")[:-len(".ada3d")] not in ready:
                continue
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
    for there, _, _ in extra:
        shutil.rmtree(there, ignore_errors=True)
    for key in kept:
        print(f"  kept as it is (changed since its last conversion, so edited in Ada3D): {key}")

    if not args.no_bake:
        bake(args.only)


if __name__ == "__main__":
    main()
