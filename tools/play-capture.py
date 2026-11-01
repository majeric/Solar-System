"""A short play-mode session in the shared Unity editor for screenshots: open a scene, enter play, wait for the world,
put the ship at a standard site, sit at a seat, run evals, capture the game view, stop, and put the scene back.

    python tools/play-capture.py --site humble-abode-orbit --seat 2 --shot nav-seat
    python tools/play-capture.py --site humble-abode-orbit --seat 2 --eval "return NavHologramChecks.Report();" \\
        --wait 2 --shot orbit --eval "return NavHologramChecks.Centre(\\"Sun\\");" --shot sun
    python tools/play-capture.py --site fair-weather-pad --steps my-steps.txt

Steps run in the order given: --eval CODE (C#, 5 s limit, prints the result), --shot NAME (ScreenCapture into
Temp/NAME.png: the real camera with bloom, the HUD and UI Toolkit overlays; waits until the file is written), --wait
SECONDS. --steps FILE adds lines from a file: "eval CODE", "shot NAME", "wait SECONDS", "# comment", or bare C# (an
eval). Code that returns a value needs "return ...;".

Options:
    --scene PATH     the scene to play (default Assets/Scenes/LargeSolarSystem.unity); opened only if the open scene
                     has no unsaved changes, and the scene that was open is put back afterwards
    --site NAME      TestSites.Place(NAME) first (fair-weather-pad, humble-abode-town, elevator-base, elevator-dock,
                     humble-abode-orbit, deep-space)
    --seat N         sit down after placing: 0 pilot, 1 telescope, 2 navigation, 3 engineering (Ship.MoveToSeat's
                     numbers). Taken in two steps, frames apart: PilotShip, then MoveToSeat (a seat can't change twice
                     in one frame; both in one eval silently does nothing)
    --ready EXPR     a C# bool expression that says the world is ready (default: the elevator and the pilot town
                     built, as tools/unity.py play waits for); --ready true skips the wait
    --no-compile     don't refresh and compile first (auto-refresh is off: without it the editor runs the old code)
    --who NAME       who holds the editor lock (shown to others waiting)

It holds the editor lock (tools/unity.py's EditorLock) for the whole session, refuses if anyone is already in play
mode, and always leaves play mode at the end, even after an error. Keep sessions short: others wait in line.
"""
import argparse
import os
import sys
import time

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import unity  # noqa: E402  (tools/unity.py: ev, playing, EditorLock, refresh)

GAME = "Assets/Scenes/LargeSolarSystem.unity"
READY = "SpaceElevator.Instance && SpaceElevator.Instance.Built && (!HumbleAbode.PilotTown.Enabled || HumbleAbode.PilotTown.Instance && HumbleAbode.PilotTown.Instance.Built)"


class Step(argparse.Action):
    """Keeps --eval, --shot and --wait in the order they were given"""

    def __call__(self, parser, namespace, values, option_string=None):
        namespace.steps.append((option_string.lstrip("-"), values))


def read_steps(path):
    steps = []
    with open(path, encoding="utf-8") as f:
        for line in f:
            line = line.strip()
            if not line or line.startswith("#"):
                continue
            kind, _, rest = line.partition(" ")
            steps.append((kind, rest.strip()) if kind in ("eval", "shot", "wait") else ("eval", line))
    return steps


def ev(code):
    r = unity.ev(code)
    if r is None:
        print("  (no answer, or the code failed)")
    return r


def shot(name):
    name = name if name.endswith(".png") else name + ".png"
    rel = "Temp/" + name
    path = os.path.join(unity.ROOT, "Temp", name)
    if os.path.exists(path):
        os.remove(path)
    ev(f'ScreenCapture.CaptureScreenshot("{rel}"); return "ok";')
    # Written a frame or two later; wait until its size stops changing
    last = -1
    for _ in range(40):
        time.sleep(0.5)
        size = os.path.getsize(path) if os.path.exists(path) else -1
        if size > 0 and size == last:
            print("  saved", path)
            return True
        last = size
    print("  no screenshot appeared (is the Game view open?)", path)
    return False


def sit(seat):
    for _ in range(10):
        r = ev("var ship = UnityEngine.Object.FindFirstObjectByType<Ship>(); if (!ship) return \"no ship\"; "
               f"var want = {seat}; "
               "if (want == 0 ? ship.IsPiloted : ship.SeatedAt && CrewSync.SeatOf(ship.SeatedAt) == want) return \"seated\"; "
               "if (!ship.IsPiloted && !ship.SeatedAt) { ship.PilotShip(); return \"piloting\"; } "
               "ship.MoveToSeat(want); return \"moving\";")
        if r in ("seated", "no ship", None):
            print("  seat", seat, r)
            return r == "seated"
        # A seat can't change twice in one frame: let a frame or more pass
        time.sleep(0.5)
    print("  couldn't sit at seat", seat)
    return False


def main():
    p = argparse.ArgumentParser(description="A short play-mode session for screenshots (see the docstring)")
    p.set_defaults(steps=[])
    p.add_argument("--scene", default=GAME)
    p.add_argument("--site")
    p.add_argument("--seat", type=int)
    p.add_argument("--ready", default=READY)
    p.add_argument("--no-compile", action="store_true")
    p.add_argument("--who", default=os.environ.get("EDITOR_LOCK_WHO", "capture"))
    p.add_argument("--steps-file", "--steps", dest="steps_file")
    p.add_argument("--eval", action=Step)
    p.add_argument("--shot", action=Step)
    p.add_argument("--wait", action=Step)
    args = p.parse_args()
    steps = list(args.steps) + (read_steps(args.steps_file) if args.steps_file else [])

    unity.WHO = args.who
    os.environ["EDITOR_LOCK_WHO"] = args.who
    with unity.EditorLock("play capture"):
        unity.require_not_playing(False)
        if not args.no_compile and not unity.refresh():
            return 1
        was = ev("return UnityEngine.SceneManagement.SceneManager.GetActiveScene().path;")
        if was != args.scene:
            if ev("return UnityEngine.SceneManagement.SceneManager.GetActiveScene().isDirty.ToString();") != "False":
                print(f"the open scene ({was}) has unsaved changes: not playing")
                return 1
            # A big scene takes longer to open than an eval may run (5 s): the eval can time out with the scene still
            # opening, so wait until it's the active one rather than trusting the answer
            unity.ev(f"UnityEditor.SceneManagement.EditorSceneManager.OpenScene(\"{args.scene}\"); return \"opened\";", quiet=True)
            for _ in range(30):
                if unity.ev("return UnityEngine.SceneManagement.SceneManager.GetActiveScene().path;", quiet=True) == args.scene:
                    break
                time.sleep(2)
            else:
                print(f"{args.scene} didn't open: not playing")
                return 1
        ok = True
        try:
            # Entering play reloads the scripts on the main thread, so this eval often times out: that's expected
            unity.ev("UnityEditor.PlayModeWindow.SetPlayModeFocused(false); UnityEditor.EditorApplication.isPlaying = true; return \"play\";", quiet=True)
            if args.ready.strip().lower() != "true":
                time.sleep(20)
                ready = False
                for _ in range(40):
                    if ev(f"return ((UnityEngine.Time.time > 3) && ({args.ready})).ToString();") == "True":
                        ready = True
                        break
                    time.sleep(3)
                print("playing, world ready" if ready else "playing, but the world didn't report ready: carrying on")
            else:
                time.sleep(5)
            if args.site:
                r = ev(f"return TestSites.Place(\"{args.site}\") + \" \" + TestSites.Report;")
                print("site:", r)
                time.sleep(2)
            if args.seat is not None:
                ok = sit(args.seat) and ok
                time.sleep(1)
            for kind, value in steps:
                if kind == "wait":
                    time.sleep(float(value))
                elif kind == "shot":
                    ok = shot(value) and ok
                else:
                    print(">>", value[:120])
                    print(" ", ev(value))
        finally:
            ev("UnityEditor.EditorApplication.isPlaying = false; return \"stop\";")
            for _ in range(15):
                time.sleep(2)
                if unity.playing() == "False":
                    break
            print("stopped" if unity.playing() == "False" else "still playing!")
            if was and was != args.scene:
                print("scene:", ev(f"UnityEditor.SceneManagement.EditorSceneManager.OpenScene(\"{was}\"); return \"back to {was}\";"))
    return 0 if ok else 1


if __name__ == "__main__":
    sys.exit(main())
