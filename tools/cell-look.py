"""A closer look at what stands in the middle of a cell, in play, for checking a building (a settlement's hero).

NOT TO BE RUN for now: it plays the solar system's scene, which Majeric put off limits to agents on 2026-11-17 ("You are
not allowed to use the LargeSolarSystem Scene"). Models are looked at on the bench instead (ModelBench, Tools > Ada3D >
Model Bench). It refuses unless LargeSolarSystem is the open scene and --majeric-said-so is given.

    python tools/unity.py --who <name> locked "cell look" -- python tools/cell-look.py <out folder> <cell> [<cell> ...]

Plays the game (unity.py play, unfocused), and for each cell: CellCapture takes the camera over it and waits for it to
be built and in daylight (the picture from above, <cell>-above.png), then two pictures are rendered from 40 m up and
70 m to either side, looking at the cell's middle (<cell>-a.png, <cell>-b.png). Prints how many baked models were drawn
in place of their graphs (Ada3DBaked.Names). Stops play at the end, and gives up at 285 s whatever state it is in
(the testing rule's 5 minutes): about 70 s to load, then 40 to 90 s a cell, so two or three cells a run.
"""
import os
import subprocess
import sys
import time

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT = os.path.abspath(sys.argv[1]).replace("\\", "/")
CELLS = [int(c) for c in sys.argv[2:] if not c.startswith("--")]
BEGUN = time.time()
LIMIT = 285
UNITY = [sys.executable, os.path.join(ROOT, "tools", "unity.py"), "--who", "cell-look"]


def left():
    return LIMIT - (time.time() - BEGUN)


def run(args, timeout):
    try:
        r = subprocess.run(UNITY + args, capture_output=True, text=True, timeout=max(5, timeout), cwd=ROOT)
        out = (r.stdout + r.stderr).strip()
        return out.splitlines()[-1] if out else ""
    except subprocess.TimeoutExpired:
        return "(gave up)"


def note(text):
    print("[%3.0f s] %s" % (time.time() - BEGUN, text), flush=True)


LOOK = (
    "var c = UnityEngine.Camera.main.transform; var ground = c.position + c.forward * {height}f; var up = -c.forward;"
    " var eye = ground + up * 40f + c.right * {side}f + c.up * -30f;"
    " return SceneCapture.CaptureFrom(eye, UnityEngine.Quaternion.LookRotation(ground + up * 4f - eye, up), \"{path}\", 50);"
)

if "--majeric-said-so" not in sys.argv:
    sys.exit("not run: the solar system's scene is off limits to agents (Majeric, 2026-11-17). Use the model bench.")
CELLS = [c for c in CELLS]
os.makedirs(OUT, exist_ok=True)
note(run(["play"], left() - 60))
try:
    for cell in CELLS:
        if left() < 60:
            note(f"cell {cell}: not looked at, out of time")
            continue
        above = run(["--mine", "cam", "cell", str(cell), f"{OUT}/{cell}-above.png"], min(150, left() - 25))
        note(f"cell {cell}: {above}")
        height = "320"
        if " m up" in above:
            height = above.split(" m up")[0].split()[-1]
        for name, side in (("a", 70), ("b", -70)):
            note(run(["--mine", "eval", LOOK.format(height=height, side=side, path=f"{OUT}/{cell}-{name}.png")], 20))
    note(run(["--mine", "eval", "return \"baked models drawn in place of graphs (in use: \" + Ada3DBaked.Use + \"): \" + string.Join(\"; \", Ada3DBaked.Names);"], 15))
finally:
    run(["--mine", "cam", "release"], 15)
    note(run(["--mine", "stop"], 30))
