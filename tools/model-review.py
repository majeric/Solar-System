"""The agent's end of the Model Review window (Tools > Ada3D > Model Review, Assets/Scripts/Game/Editor/ModelReview.cs).

    python tools/model-review.py comments [--all]        # Majeric's open comments (--all: answered and closed too)
    python tools/model-review.py answer <id> "<reply>"   # mark a comment answered, with what was done
    python tools/model-review.py show "<model>"          # put a model on the bench ("Buildings/Civic/Civic Hall")
    python tools/model-review.py terrain on|off [key=value ...]
                                                         # shape=Flat|Slope|Hillside|Hollow|Ridge steepness=12 turn=0
                                                         # bumps=0.3 bumpSize=8 size=60 seed=1
                                                         # sit=Origin|Mean|Lowest|Highest lift=0
                                                         # and, for a model that follows a curve (a wall, a track):
                                                         # curve=true|false curveLength=20 curveBend=0 (degrees it
                                                         # turns end to end) curveWiggle=0 (m side to side). The
                                                         # curve lies on the terrain; the model is built along it
                                                         # and, for a model that takes a plot (a Region: a hero):
                                                         # plot=true plotWidth=40 plotDepth=24, pad=true to level
                                                         # the terrain under the plot as the world does for a hero.
                                                         # fit=false leaves the model's ground parts unfitted
                                                         # atX=0 atZ=0: where on the patch the model stands

Composed buildings: "Composed/<Province> house" (Dryfield, Saltmere, Thwaite, Carrowmoor, Appleforth, Wintermarch)
is a village house as the game's composer makes it from the kit's parts, with its barrels, beds and pergola; its
properties are Width, Depth, Seed, Warmth, Wetness. check says whether each piece standing by the house is on its ground.

Ground parts: a node of a model's graph labelled "Rooted: <name>" (stands on the ground as whole pieces: a bush, a
planter, a post) or "Draped: <name>" (lies on the ground: paving) marks what it and the nodes feeding it make. The bake
carries the marks (Ada3DGroundMarks.cs) and check fits them to the terrain, as the window does; check's first lines
say how many vertices a model marks.
    python tools/model-review.py input Name=value ...    # give the model's properties values ("Seed=3" "Width=7.5"
                                                         # "Colliders=true" "Colour=#aabbccff" "Offset=0,1,0");
                                                         # Name= alone gives one back its own, --reset all of them.
                                                         # check lists a model's properties, kinds and ranges
    python tools/model-review.py audit                   # every model's manifold check (a few minutes, a model a
                                                         # frame in the editor): the counts, and each model that is
                                                         # not closed and manifold with what is wrong. The rows are
                                                         # in Temp/model-review-audit/report.tsv
    python tools/model-review.py state                   # what the window shows now
    python tools/model-review.py check ["<model>"] [on|off] [key=value ...] [Name=value ...]
                                                         # build a model in the editor and check it: is it manifold,
                                                         # and is its base in the ground all round. With a model
                                                         # named it is built apart, on flat ground unless terrain
                                                         # settings are given (as for terrain) and with any property
                                                         # values given (as for input): the bench is NOT touched.
                                                         # With none, what the bench shows. About 2 s; needs the
                                                         # editor, not the window

Majeric uses the window too, and show, terrain and input change what he is looking at: use them only when he has asked
to be shown something. For your own modelling and checking, name the model to check.

Modelling with it: show the model, save a change to its document, run check, and look at the window (or ask Majeric
to). Check a building on flat ground and on a slope (terrain on shape=Slope steepness=12) before calling it done.

The window watches ModelReview/state.json and ModelReview/comments.json and the shown model's .ada3d file, and follows
a change to any of them within half a second: nothing here touches the editor, so it is safe while anyone works in it.
To change the model itself, save its document under Assets/Ada3D/Models; the window builds it again from the file.
Each comment's picture (ModelReview/pictures/<id>.jpg) shows Majeric's view with the spot ringed in red; "point" is
the spot in the model's own frame (metres, Unity's axes: y up). Each comment also keeps the terrain's settings it was
made on and a copy of the model's document as it then was (ModelReview/snapshots/<id>.ada3d): diff the copy against
the document to see what has changed since.
"""
import json
import csv
import os
import subprocess
import sys
import time

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
FOLDER = os.path.join(ROOT, "ModelReview")
STATE = os.path.join(FOLDER, "state.json")
COMMENTS = os.path.join(FOLDER, "comments.json")
DEFAULTS = dict(atX=0.0, atZ=0.0, fit=True, plot=False, plotWidth=40.0, plotDepth=24.0, pad=False, curve=True, curveLength=20.0, curveBend=0.0, curveWiggle=0.0, inputs=[], model="", terrain=False, shape="Slope", steepness=12.0, turn=0.0, bumps=0.3, bumpSize=8.0, size=60.0, seed=1, sit="Origin", lift=0.0)


def read(path, fallback):
    if not os.path.exists(path):
        return fallback
    with open(path, encoding="utf-8") as f:
        return json.load(f)


def write(path, data):
    os.makedirs(FOLDER, exist_ok=True)
    scratch = path + ".tmp"
    with open(scratch, "w", encoding="utf-8", newline="\n") as f:
        json.dump(data, f, indent=4)
    os.replace(scratch, path)


def typed(key, value):
    """A setting's words as the kind its default is."""
    kind = type(DEFAULTS[key])
    if kind is bool:
        return value.lower() in ("1", "true", "on", "yes")
    return value.capitalize() if kind is str else kind(float(value))


def comments(everything):
    notes = read(COMMENTS, {"comments": []})["comments"]
    shown = [n for n in notes if everything or n.get("status") == "open"]
    if not shown:
        print("no open comments" if not everything else "no comments")
    for n in shown:
        p = n.get("point", {})
        where = f"on the {n.get('on')} at ({p.get('x', 0):.2f}, {p.get('y', 0):.2f}, {p.get('z', 0):.2f})" if n.get("pinned") else "on the whole model"
        print(f"#{n['id']} [{n.get('status')}] {n.get('model')} - {where} - {n.get('created')}")
        print(f"    {n.get('text')}")
        if n.get("picture"):
            print(f"    picture: {os.path.join(ROOT, n['picture'])}")
        if n.get("kept"):
            t = n.get("state", {})
            ground = f"{t.get('shape')} {t.get('steepness'):g} degrees towards {t.get('turn'):g}, bumps {t.get('bumps'):g} m every {t.get('bumpSize'):g} m, seed {t.get('seed')}, sits on {t.get('sit')}" if t.get("terrain") else "flat ground"
            print(f"    made on: {ground}, raised {t.get('lift', 0):g} m")
            if t.get("inputs"):
                print("    with: " + ", ".join(f"{g['name']}={g['value']}" for g in t["inputs"]))
        if n.get("snapshot"):
            print(f"    the model as it was: {os.path.join(ROOT, n['snapshot'])}")
        if n.get("reply"):
            print(f"    reply: {n['reply']}")


def answer(number, reply):
    data = read(COMMENTS, {"comments": []})
    for n in data["comments"]:
        if n["id"] == number:
            n["status"] = "answered"
            n["reply"] = reply
            write(COMMENTS, data)
            print(f"#{number} answered")
            return
    sys.exit(f"no comment #{number}")


def state():
    return {**DEFAULTS, **read(STATE, {})}


def named(model):
    model = model.replace("\\", "/")
    if model.startswith("Assets/Ada3D/Models/"):
        model = model[len("Assets/Ada3D/Models/"):]
    if model.endswith(".ada3d"):
        model = model[:-len(".ada3d")]
    if model.startswith("Composed/"):
        return model
    if not os.path.exists(os.path.join(ROOT, "Assets", "Ada3D", "Models", model + ".ada3d")):
        sys.exit(f"no document Assets/Ada3D/Models/{model}.ada3d")
    return model


def check(args):
    """The bench's own state, or one made here for the model named and kept apart from it (Temp/model-review-check.json)."""
    code = "return ModelReviewChecks.Run();"
    if args:
        s = dict(DEFAULTS, model=named(args[0]), inputs=[])
        for arg in args[1:]:
            key, _, value = arg.partition("=")
            if arg in ("on", "off"):
                s["terrain"] = arg == "on"
            elif key in DEFAULTS and key not in ("model", "terrain", "inputs"):
                s[key] = typed(key, value)
            else:
                s["inputs"].append({"name": key, "value": value})
        os.makedirs(os.path.join(ROOT, "Temp"), exist_ok=True)
        with open(os.path.join(ROOT, "Temp", "model-review-check.json"), "w", encoding="utf-8") as f:
            json.dump(s, f)
        code = 'return ModelReviewChecks.Run("Temp/model-review-check.json");'
    sys.exit(subprocess.run([sys.executable, "tools/unity.py", "eval", code], cwd=ROOT).returncode)


def show(model):
    model = named(model)
    s = state()
    s["model"] = model
    s["inputs"] = []
    write(STATE, s)
    print(f"showing {model}")


def terrain(args):
    s = state()
    for arg in args:
        if arg in ("on", "off"):
            s["terrain"] = arg == "on"
            continue
        key, _, value = arg.partition("=")
        if key not in DEFAULTS or key in ("model", "terrain", "inputs"):
            sys.exit(f"unknown setting '{key}'")
        s[key] = typed(key, value)
    write(STATE, s)
    print(json.dumps(s, indent=4))


def set_inputs(args):
    s = state()
    given = [] if "--reset" in args else list(s.get("inputs") or [])
    for arg in args:
        if arg == "--reset":
            continue
        name, equals, value = arg.partition("=")
        if not equals:
            sys.exit(f"'{arg}' is not Name=value")
        given = [g for g in given if g["name"] != name]
        if value:
            given.append({"name": name, "value": value})
    s["inputs"] = given
    write(STATE, s)
    print(", ".join(f"{g['name']}={g['value']}" for g in given) or "every property has its own value")


PLANTS = ("Trees/", "Bushes/", "Wild Plants and Crops/")


def audit():
    """Starts the audit in the editor, waits for it and sums up its rows."""
    folder = os.path.join(ROOT, "Temp", "model-review-audit")
    if subprocess.run([sys.executable, "tools/unity.py", "eval", "return ModelReviewChecks.StartAudit();"], cwd=ROOT, capture_output=True).returncode != 0:
        sys.exit("the editor did not start the audit")
    progress = ""
    for _ in range(280):
        time.sleep(2)
        try:
            with open(os.path.join(folder, "progress.txt"), encoding="utf-8") as f:
                progress = f.read().strip()
        except OSError:
            continue
        if progress.startswith(("done", "stopped")):
            break
    print(progress)
    with open(os.path.join(folder, "report.tsv"), encoding="utf-8") as f:
        rows = list(csv.DictReader(f, delimiter="\t"))
    good = [r for r in rows if r["manifold"] == "yes"]
    bad = [r for r in rows if r["manifold"] != "yes"]
    plants = [r for r in bad if r["model"].startswith(PLANTS)]
    print(f"{len(rows)} objects in {len({r['model'] for r in rows})} models: {len(good)} closed and manifold, {len(bad)} not ({len(plants)} of those are plants)")
    for r in sorted(bad, key=lambda r: (r["model"].startswith(PLANTS), r["model"])):
        if r["manifold"] in ("empty", "failed"):
            print(f"  {r['model']}: {r['manifold'].upper()}, {r['problem']}")
            continue
        faults = [f"{r[k]} {k}" for k in ("open", "non-manifold", "flipped", "zero-area", "stray", "inside-out") if r[k] != "0"]
        print(f"  {r['model']}: {', '.join(faults)} ({r['triangles']} triangles, {r['shells']} shells)")


def main():
    args = sys.argv[1:]
    command = args[0] if args else ""
    if command == "comments":
        comments("--all" in args)
    elif command == "answer" and len(args) == 3:
        answer(int(args[1].lstrip("#")), args[2])
    elif command == "show" and len(args) == 2:
        show(args[1])
    elif command == "terrain":
        terrain(args[1:])
    elif command == "input" and len(args) > 1:
        set_inputs(args[1:])
    elif command == "check":
        check(args[1:])
    elif command == "audit":
        audit()
    elif command == "state":
        print(json.dumps(state(), indent=4))
    else:
        sys.exit(__doc__)


if __name__ == "__main__":
    main()
