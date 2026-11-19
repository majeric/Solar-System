"""The agent's end of the Model Review window (Tools > Ada3D > Model Review, Assets/Scripts/Game/Editor/ModelReview.cs).

    python tools/model-review.py comments [--all]        # Majeric's open comments (--all: answered and closed too)
    python tools/model-review.py answer <id> "<reply>"   # mark a comment answered, with what was done
    python tools/model-review.py show "<model>"          # put a model on the bench ("Buildings/Civic/Civic Hall")
    python tools/model-review.py terrain on|off [key=value ...]
                                                         # shape=Flat|Slope|Hillside|Hollow|Ridge steepness=12 turn=0
                                                         # bumps=0.3 bumpSize=8 size=60 seed=1
                                                         # sit=Origin|Mean|Lowest|Highest lift=0
    python tools/model-review.py state                   # what the window shows now
    python tools/model-review.py check                   # build the shown model in the editor and check it: is it
                                                         # manifold, and is its base in the ground all round on the
                                                         # terrain as set (flat with the terrain off). About 2 s;
                                                         # needs the editor, not the window, and changes nothing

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
import os
import subprocess
import sys

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
FOLDER = os.path.join(ROOT, "ModelReview")
STATE = os.path.join(FOLDER, "state.json")
COMMENTS = os.path.join(FOLDER, "comments.json")
DEFAULTS = dict(model="", terrain=False, shape="Slope", steepness=12.0, turn=0.0, bumps=0.3, bumpSize=8.0, size=60.0, seed=1, sit="Origin", lift=0.0)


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


def show(model):
    model = model.replace("\\", "/")
    if model.startswith("Assets/Ada3D/Models/"):
        model = model[len("Assets/Ada3D/Models/"):]
    if model.endswith(".ada3d"):
        model = model[:-len(".ada3d")]
    if not os.path.exists(os.path.join(ROOT, "Assets", "Ada3D", "Models", model + ".ada3d")):
        sys.exit(f"no document Assets/Ada3D/Models/{model}.ada3d")
    s = state()
    s["model"] = model
    write(STATE, s)
    print(f"showing {model}")


def terrain(args):
    s = state()
    for arg in args:
        if arg in ("on", "off"):
            s["terrain"] = arg == "on"
            continue
        key, _, value = arg.partition("=")
        if key not in DEFAULTS or key in ("model", "terrain"):
            sys.exit(f"unknown setting '{key}'")
        kind = type(DEFAULTS[key])
        s[key] = value.capitalize() if kind is str else kind(float(value))
    write(STATE, s)
    print(json.dumps(s, indent=4))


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
    elif command == "check":
        sys.exit(subprocess.run([sys.executable, "tools/unity.py", "eval", "return ModelReviewChecks.Run();"], cwd=ROOT).returncode)
    elif command == "state":
        print(json.dumps(state(), indent=4))
    else:
        sys.exit(__doc__)


if __name__ == "__main__":
    main()
