"""Drives the shared Unity editor for Heliopause from the command line, safely and briefly.

    python tools/unity.py playing                  # True/False: is anyone in play mode? (exit 0 only on False)
    python tools/unity.py eval "return 1 + 1;"     # run C# in the editor (5 s limit), print the result
    python tools/unity.py compile                  # refresh and compile; refuses while playing; prints errors
    python tools/unity.py play                     # refresh, compile, enter play mode and wait until the world is ready
    python tools/unity.py stop                     # leave play mode
    python tools/unity.py open-scene Assets/Scenes/LargeSolarSystem.unity   # open a scene (refuses unsaved changes; waits for it)
    python tools/unity.py open-scene Assets/Scenes/Foo.unity --discard      # ...dropping the open scene's changes (a test run's own)
    python tools/unity.py site humble-abode-town   # TestSites.Place: ship and astronaut to a standard site
    python tools/unity.py sun                      # the sun's height where the ship is (-1 midnight .. 1 noon)
    python tools/unity.py wait-sun 0.35 0.85       # wait until the sun's height at the ship is in that range
    python tools/unity.py shoot out.png 16 5 -18   # render from the ship's frame (right, up, forward metres), looking at it
    python tools/unity.py sheet out.png a.png b.png --labels "A" "B"   # contact sheet (two columns)
    python tools/unity.py sheet out.png a.png b.png c.png d.png --columns 4 --labels ...   # ...or as many as you like
    python tools/unity.py gn-examples              # refresh, compile, then Geometry Nodes: Create Examples, as a job
    python tools/unity.py locked "what" -- CMD...  # run any commands holding the editor lock (see below)
    python tools/unity.py lock-status              # who holds the editor lock, doing what, for how long
    python tools/unity.py players                  # Multiplayer Play Mode's players and their states
    python tools/unity.py players on 2             # launch virtual Player 2 (a second editor); "off 2 3" stops them

Every command that changes the editor checks play mode first and stops if someone else is playing (pass --mine
if you entered play mode yourself). A play session no agent started (Majeric's) that has had no input for 5 minutes
is stopped instead (Majeric, 2026-10-07: "assume I'm doing something else and stop the play"); `play` records the
agent that started a session (Temp/play-owner.json), so agents' own sessions are never stopped this way. Exit code 0 on success, 1 on failure, so it chains in shell scripts.

The editor lock: several agents share one editor. compile and gn-examples each hold a lock file
(Temp/editor.lock) only while they run; anyone else asking waits in line, printing who has it. To keep the editor
for a sequence (compile, then tests, then examples), wrap it:
    python tools/unity.py --who me locked "skid" -- bash -c "python tools/unity.py compile && bash tools/geonodes-tests.sh"
Commands inside see the lock as theirs. Name yourself with --who NAME (or EDITOR_LOCK_WHO). A lock whose process
has died, or older than 30 minutes, is taken over. The lock also keeps Majeric's view: it remembers every Scene
view's camera when taken and puts it back when released if anything moved it. compile type-checks outside Unity first (tools/typecheck.py)
and won't touch the editor if the code doesn't build, so one agent's half-written file never breaks the editor
for the others. Play-mode sessions (physics tests) go inside `locked` too.
"""
import json
import os
import subprocess
import sys
import time

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
LOCK = os.path.join(ROOT, "Temp", "editor.lock")
HELD = "EDITOR_LOCK_HELD"
STALE_SECONDS = 30 * 60
WHO = os.environ.get("EDITOR_LOCK_WHO", "")
LOG = os.path.join(os.environ.get("LOCALAPPDATA", ""), "Unity", "Editor", "Editor.log")


def _eval_once(code, quiet):
    """One eval round trip; returns (ok, result string or None)"""
    res = subprocess.run(["unity", "command", "eval", "--no-banner", "--format", "json", "--code", code],
                         capture_output=True, text=True, cwd=ROOT)
    try:
        data = json.loads(res.stdout)
    except ValueError:
        if not quiet:
            print("no answer from the editor:", (res.stdout + res.stderr).strip()[:300])
        return False, None
    if not data.get("success"):
        if not quiet:
            print("eval failed:", "; ".join(e.get("message", "") for e in data.get("errors", []))[:600])
        return False, None
    result = (data.get("data") or {}).get("result") or {}
    if not result.get("success", True):
        # The snippet didn't compile or threw: show its errors (warnings alone used to be all that showed, then None)
        if not quiet:
            for d in result.get("diagnostics") or []:
                text = d if isinstance(d, str) else f"{d.get('severity', '')} {d.get('message', d)}".strip()
                print("  " + str(text))
            if result.get("output"):
                print("  " + str(result["output"])[:600])
        return False, None
    return True, str(result.get("result"))


def ev(code, quiet=False):
    """Runs C# in the editor; returns the result string, or None if the editor didn't answer or the code failed.
    With several callers at once the editor's pipeline has been seen to hand one caller another's reply: a snippet
    that returns a value is wrapped to tag its reply with a token of this call's own, and asked again (up to three
    times) if the reply carries someone else's."""
    if "return" not in code:
        return _eval_once(code, quiet)[1]
    token = f"{os.getpid()}-{time.time_ns()}"
    nl = "\n"
    wrapped = f"var __reply = ((System.Func<object>)(() => {{{nl}{code}{nl}}}))();{nl}return \"{token}|\" + __reply;"
    for _ in range(3):
        ok, reply = _eval_once(wrapped, quiet)
        if not ok:
            return None
        if reply.startswith(token + "|"):
            return reply[len(token) + 1:]
        if not quiet:
            print("(the editor answered another caller; asking again)")
    return None


def _alive(pid):
    """Whether a process is still running (Windows and POSIX)"""
    try:
        pid = int(pid)
    except (TypeError, ValueError):
        return False
    if os.name == "nt":
        import ctypes
        k = ctypes.windll.kernel32
        handle = k.OpenProcess(0x1000, False, pid)
        if not handle:
            return False
        code = ctypes.c_ulong()
        k.GetExitCodeProcess(handle, ctypes.byref(code))
        k.CloseHandle(handle)
        return code.value == 259
    try:
        os.kill(pid, 0)
        return True
    except OSError:
        return False


def _bash():
    """Git's bash on Windows (the one in System32 is WSL's, which can't see this project's tools)"""
    if os.name != "nt":
        return "bash"
    for folder in os.environ.get("PATH", "").split(os.pathsep):
        low = folder.lower()
        if "system32" in low or "windowsapps" in low:
            continue
        path = os.path.join(folder, "bash.exe")
        if os.path.exists(path):
            return path
    for path in ("C:/Program Files/Git/bin/bash.exe", "C:/Program Files/Git/usr/bin/bash.exe"):
        if os.path.exists(path):
            return path
    return "bash"


def _read_lock():
    try:
        with open(LOCK, encoding="utf-8") as f:
            return json.load(f)
    except (OSError, ValueError):
        return None


SAVE_VIEWS = ('var list = new System.Collections.Generic.List<string>(); '
              'foreach (UnityEditor.SceneView v in UnityEditor.SceneView.sceneViews) { var p = v.pivot; var r = v.rotation; '
              'list.Add(string.Join(",", new[] { p.x, p.y, p.z, r.x, r.y, r.z, r.w, v.size, v.orthographic ? 1f : 0f }'
              '.Select(f => f.ToString("R", System.Globalization.CultureInfo.InvariantCulture)))); } '
              'return string.Join("|", list);')


def _restore_views_code(saved):
    return ('var saved = "' + saved + '".Split(new[] { \'|\' }, System.StringSplitOptions.RemoveEmptyEntries); var i = 0; var moved = 0; '
            'foreach (UnityEditor.SceneView v in UnityEditor.SceneView.sceneViews) { if (i >= saved.Length) break; '
            'var f = saved[i++].Split(\',\').Select(t => float.Parse(t, System.Globalization.CultureInfo.InvariantCulture)).ToArray(); '
            'var pivot = new Vector3(f[0], f[1], f[2]); var rot = new Quaternion(f[3], f[4], f[5], f[6]); '
            'if ((v.pivot - pivot).sqrMagnitude < 1e-8f && Quaternion.Angle(v.rotation, rot) < 0.01f && Mathf.Abs(v.size - f[7]) < 1e-4f) continue; '
            'v.orthographic = f[8] > 0.5f; v.LookAtDirect(pivot, rot, f[7]); v.Repaint(); moved++; } '
            'return moved.ToString();')


class EditorLock:
    """Holds Temp/editor.lock while a command uses the editor; waits in line if someone else holds it. Commands run
    under `locked` (EDITOR_LOCK_HELD set) already hold it, so they don't wait on themselves."""

    def __init__(self, what, timeout=45 * 60):
        self.what, self.timeout, self.mine = what, timeout, False

    def __enter__(self):
        if os.environ.get(HELD):
            return self
        os.makedirs(os.path.dirname(LOCK), exist_ok=True)
        start, told = time.time(), None
        while True:
            try:
                fd = os.open(LOCK, os.O_CREAT | os.O_EXCL | os.O_WRONLY)
                with os.fdopen(fd, "w", encoding="utf-8") as f:
                    json.dump({"who": WHO or f"pid {os.getppid()}", "what": self.what, "pid": os.getpid(), "since": time.time()}, f)
                self.mine = True
                # Majeric's view of the scene, to put back when done
                self.views = ev(SAVE_VIEWS, quiet=True)
                return self
            except FileExistsError:
                held = _read_lock()
                if held is None or not _alive(held.get("pid")) or time.time() - held.get("since", 0) > STALE_SECONDS:
                    try:
                        os.remove(LOCK)
                    except OSError:
                        pass
                    time.sleep(0.2)
                    continue
                note = f"{held.get('who')}: {held.get('what')}"
                if note != told:
                    print(f"waiting for the editor ({note}, {time.time() - held.get('since', 0):.0f} s so far)", flush=True)
                    told = note
                if time.time() - start > self.timeout:
                    sys.exit("gave up waiting for the editor lock")
                time.sleep(2)

    def __exit__(self, *exc):
        if self.mine and getattr(self, "views", None):
            # The editor may still be reloading after a compile: give it a little while to answer
            for _ in range(20):
                moved = ev(_restore_views_code(self.views), quiet=True)
                if moved is not None:
                    if moved != "0":
                        print(f"put the Scene view camera back ({moved} view(s) had moved)", flush=True)
                    break
                time.sleep(3)
        if self.mine:
            held = _read_lock()
            if held and held.get("pid") == os.getpid():
                try:
                    os.remove(LOCK)
                except OSError:
                    pass
        return False


def playing():
    return ev("return UnityEditor.EditorApplication.isPlaying.ToString();", quiet=True)


OWNER = os.path.join(ROOT, "Temp", "play-owner.json")
IDLE_LIMIT = 5 * 60


def _agent_playing():
    """The agent that started the play session in progress (play writes it, stop clears it), or None"""
    try:
        with open(OWNER, encoding="utf-8") as f:
            owner = json.load(f)
    except (OSError, ValueError):
        return None
    # A session left over from an agent that's gone (or hours old) no longer counts as theirs
    if not _alive(owner.get("pid")) and time.time() - owner.get("since", 0) > STALE_SECONDS:
        return None
    return owner


def stop_if_idle(state):
    """Majeric's rule: a play session no agent started that's had no input for IDLE_LIMIT seconds is stopped. Returns
    the play state after (False once stopped)"""
    if state != "True" or _agent_playing():
        return state
    idle = ev("return InputIdle.Seconds.ToString(\"F0\");", quiet=True)
    try:
        seconds = float(idle)
    except (TypeError, ValueError):
        return state
    if seconds < IDLE_LIMIT:
        return state
    print(f"Majeric's game has had no input for {seconds / 60:.0f} minutes: stopping it", flush=True)
    ev("UnityEditor.EditorApplication.isPlaying = false; return \"stop\";", quiet=True)
    for _ in range(15):
        time.sleep(2)
        state = playing()
        if state == "False":
            break
    return state


def require_not_playing(mine):
    state = stop_if_idle(playing()) if not mine else playing()
    if state is None:
        sys.exit("the editor didn't answer: not touching it")
    if state == "True" and not mine:
        sys.exit("the editor is in play mode (Majeric or another agent): not touching it")


def refresh():
    """Picks up changed files (the editor's auto-refresh is off, Majeric 2026-10-01) and compiles; code that doesn't
    build (tools/typecheck.py, outside Unity) never reaches the shared editor. True when the editor compiled clean."""
    check = subprocess.run([sys.executable, os.path.join(ROOT, "tools", "typecheck.py")], cwd=ROOT, capture_output=True, text=True)
    if check.returncode != 0:
        print("not compiling: the code doesn't build (tools/typecheck.py):")
        print(check.stdout.strip())
        return False
    ev("UnityEditor.AssetDatabase.Refresh(); return \"ok\";")
    time.sleep(3)
    ok = wait_compiled()
    if not ok:
        for line in compile_errors():
            print("  " + line)
    return ok


def wait_compiled(timeout=300):
    for _ in range(timeout // 3):
        r = ev("return (UnityEditor.EditorApplication.isCompiling || UnityEditor.EditorApplication.isUpdating) + \" \" + UnityEditor.EditorUtility.scriptCompilationFailed;", quiet=True)
        if r in ("False False", "False True"):
            return r == "False False"
        time.sleep(3)
    return False


def compile_errors():
    try:
        lines = open(LOG, encoding="utf-8", errors="replace").read().splitlines()[-4000:]
    except OSError:
        return []
    return sorted(set(l for l in lines if "error CS" in l))[-20:]


def main():
    global WHO
    args = sys.argv[1:]
    mine = "--mine" in args
    args = [a for a in args if a != "--mine"]
    if "--who" in args:
        i = args.index("--who")
        WHO = args[i + 1]
        os.environ["EDITOR_LOCK_WHO"] = WHO
        del args[i:i + 2]
    if not args:
        print(__doc__)
        return 1
    cmd, rest = args[0], args[1:]

    if cmd == "playing":
        # Exits 0 only when nobody is playing, so "playing && <touch the editor>" stops on True or no answer
        state = playing()
        for _ in range(3):   # a busy editor (importing, compiling) can miss one question; ask again before giving up
            if state is not None:
                break
            time.sleep(2)
            state = playing()
        state = stop_if_idle(state)
        print(state)
        return 0 if state == "False" else 1

    if cmd == "eval":
        r = ev(rest[0])
        print(r)
        return 0 if r is not None else 1

    if cmd == "lock-status":
        held = _read_lock()
        if not held:
            print("free")
        else:
            state = "" if _alive(held.get("pid")) else " (its process has ended: stale)"
            print(f"{held.get('who')}: {held.get('what')}, {time.time() - held.get('since', 0):.0f} s{state}")
        return 0

    if cmd == "locked":
        what = rest[0] if rest and rest[0] != "--" else "commands"
        command = rest[rest.index("--") + 1:] if "--" in rest else rest[1:]
        if not command:
            sys.exit('usage: python tools/unity.py locked "what" -- CMD...')
        if command[0] in ("bash", "sh"):
            command = [_bash()] + command[1:]
        with EditorLock(what):
            env = dict(os.environ, **{HELD: "1"})
            return subprocess.run(command, cwd=ROOT, env=env).returncode

    if cmd == "compile":
        with EditorLock("compile"):
            require_not_playing(mine)
            ok = refresh()
            print("compile clean" if ok else "compile FAILED")
            return 0 if ok else 1

    if cmd == "gn-examples":
        with EditorLock("Geometry Nodes examples"):
            require_not_playing(mine)
            # Auto-refresh is off: pick up changed files first
            if not refresh():
                return 1
            done = os.path.join(ROOT, "Temp", "gn-examples.txt")
            if os.path.exists(done):
                os.remove(done)
            job = ('UnityEditor.EditorApplication.CallbackFunction f = null; f = () => { UnityEditor.EditorApplication.update -= f; '
                   'string r; try { GeometryNodes.Editor.GeometryNodesExamples.Create(); r = "ok"; } catch (System.Exception e) { r = "error " + e; } '
                   'System.IO.File.WriteAllText("Temp/gn-examples.txt", r); }; UnityEditor.EditorApplication.update += f; '
                   'UnityEditor.EditorApplication.QueuePlayerLoopUpdate(); return "queued";')
            if ev(job) is None:
                return 1
            for _ in range(150):
                if os.path.exists(done):
                    break
                time.sleep(2)
            result = open(done, encoding="utf-8").read() if os.path.exists(done) else "no result after 300 s"
            print("examples " + result)
            return 0 if result == "ok" else 1

    if cmd == "play":
        require_not_playing(mine)
        # Auto-refresh is off: pick up changed files first
        if not refresh():
            return 1
        with open(OWNER, "w", encoding="utf-8") as f:
            json.dump({"who": WHO or f"pid {os.getppid()}", "pid": os.getppid(), "since": time.time()}, f)
        ev("UnityEditor.EditorApplication.isPlaying = true; return \"play\";", quiet=True)
        time.sleep(25)
        for _ in range(40):
            r = ev("return (Time.time > 3) + \" \" + (SpaceElevator.Instance && SpaceElevator.Instance.Built) + \" \" + (!HumbleAbode.PilotTown.Enabled || HumbleAbode.PilotTown.Instance && HumbleAbode.PilotTown.Instance.Built);".replace("Time.time", "UnityEngine.Time.time"), quiet=True)
            if r == "True True True":
                print("playing, world ready")
                return 0
            time.sleep(3)
        print("playing, but the world didn't report ready:", r)
        return 1

    if cmd == "stop":
        try:
            os.remove(OWNER)
        except OSError:
            pass
        ev("UnityEditor.EditorApplication.isPlaying = false; return \"stop\";", quiet=True)
        for _ in range(10):
            time.sleep(2)
            if playing() == "False":
                print("stopped")
                return 0
        print("still playing")
        return 1

    if cmd == "open-scene":
        # The unsaved check in one eval, the opening in a queued job: a big scene takes longer to open than an eval's
        # 5 s, and a timed-out eval once read as "unsaved changes" and stopped the tests (2026-10-05)
        target = rest[0]
        discard = "--discard" in rest
        here = ev("return UnityEngine.SceneManagement.SceneManager.GetActiveScene().path;", quiet=True)
        if here == target:
            print("open: " + target)
            return 0
        check = "" if discard else "if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().isDirty) return \"unsaved\"; "
        r = ev(check +
               "UnityEditor.EditorApplication.CallbackFunction f = null; f = () => { UnityEditor.EditorApplication.update -= f; "
               f"UnityEditor.SceneManagement.EditorSceneManager.OpenScene(\"{target}\"); }}; "
               "UnityEditor.EditorApplication.update += f; UnityEditor.EditorApplication.QueuePlayerLoopUpdate(); return \"queued\";", quiet=True)
        if r == "unsaved":
            print(f"the open scene ({here}) has unsaved changes: not switching to {target}")
            return 1
        for _ in range(60):
            time.sleep(2)
            if ev("return UnityEngine.SceneManagement.SceneManager.GetActiveScene().path;", quiet=True) == target:
                print("opened " + target)
                return 0
        print(f"{target} didn't open in 2 minutes (the editor answered {r})")
        return 1

    if cmd == "site":
        r = ev(f"return TestSites.Place(\"{rest[0]}\") + \" \" + TestSites.Report;")
        print(r)
        return 0 if r and r.startswith("True") else 1

    if cmd == "players":
        # Multiplayer Play Mode has no public switch for its virtual players: its own window's (internal) one, by
        # reflection. Players are numbered as in its window (1 is this editor)
        find = ('var a = System.Array.Find(System.AppDomain.CurrentDomain.GetAssemblies(), x => x.GetName().Name == "UnityEditor.MultiplayerModule"); '
                'var all = System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic; '
                'var players = (System.Array)a.GetType("Unity.Multiplayer.PlayMode.Editor.MultiplayerPlaymode").GetProperty("Players", all).GetValue(null); ')
        listing = find + ('var sb = new System.Text.StringBuilder(); for (var i = 0; i < players.Length; i++) { var p = players.GetValue(i); '
                          'sb.Append((i + 1) + " " + p.GetType().GetProperty("Name").GetValue(p) + ": " + p.GetType().GetProperty("PlayerState").GetValue(p) + "; "); } '
                          'return sb.ToString();')
        if not rest:
            print(ev(listing))
            return 0
        if rest[0] not in ("on", "off") or len(rest) < 2:
            sys.exit("usage: python tools/unity.py players [on|off N...]")
        # Starting or stopping a player while someone plays would change their game under them
        require_not_playing(mine)
        on = rest[0] == "on"
        for n in rest[1:]:
            method = "Activate" if on else "Deactivate"
            arguments = "new object[] { null, new System.Collections.Generic.List<string>() }" if on else "new object[] { null }"
            r = ev(find + f'var p = players.GetValue({int(n) - 1}); var args = {arguments}; '
                   f'var ok = (bool)p.GetType().GetMethod("{method}", all).Invoke(p, args); '
                   'return ok ? "ok" : "refused: " + args[0];')
            print(f"player {n} {rest[0]}: {r}")
            if r != "ok":
                return 1
        # Launching takes a while (a second editor opening): wait for it, then show where everyone is
        want = "Launched" if on else "NotLaunched"
        for _ in range(60):
            r = ev(listing, quiet=True) or ""
            states = dict(e.split(" ", 1)[0:1] + [e.rsplit(": ", 1)[-1]] for e in r.rstrip("; ").split("; ") if ": " in e)
            if all(states.get(n) == want for n in rest[1:]):
                break
            time.sleep(3)
        print(r)
        return 0

    sun_at_ship = """
var ship = Ship.Main; var p = ship.transform.position;
CelestialBody near = null; float best = float.MaxValue;
foreach (var b in UnityEngine.Object.FindObjectsByType<CelestialBody>(UnityEngine.FindObjectsSortMode.None))
{ if (b.bodyType == CelestialBody.BodyType.Sun) continue; var d = (b.Position - p).magnitude - b.radius; if (d < best) { best = d; near = b; } }
var sun = System.Linq.Enumerable.First(UnityEngine.Object.FindObjectsByType<CelestialBody>(UnityEngine.FindObjectsSortMode.None), b => b.bodyType == CelestialBody.BodyType.Sun);
var up = (p - near.Position).normalized;
return UnityEngine.Vector3.Dot(up, (sun.Position - p).normalized).ToString("F2");"""

    if cmd == "sun":
        print(ev(sun_at_ship))
        return 0

    if cmd == "wait-sun":
        lo, hi = float(rest[0]), float(rest[1])
        for _ in range(120):
            r = ev(sun_at_ship, quiet=True)
            try:
                h = float(r)
            except (TypeError, ValueError):
                h = None
            if h is not None and lo <= h <= hi:
                print("sun height", h)
                return 0
            print(r, end=" ", flush=True)
            time.sleep(8)
        print("\nthe sun didn't reach", lo, "to", hi)
        return 1

    if cmd == "shoot":
        path = os.path.abspath(rest[0]).replace("\\", "/")
        right, up, forward = (float(x) for x in (rest[1:4] if len(rest) >= 4 else ("16", "5", "-18")))
        fov = rest[4] if len(rest) >= 5 else "60"
        r = ev(f"""
var ship = Ship.Main; var t = ship.transform; var p = t.position;
var eye = p + t.right * {right}f + t.up * {up}f + t.forward * {forward}f;
return SceneCapture.CaptureFrom(eye, UnityEngine.Quaternion.LookRotation((p - eye).normalized, t.up), "{path}", {fov});""")
        print(r)
        return 0 if r and r.startswith("Saved") else 1

    if cmd == "sheet":
        from PIL import Image, ImageDraw
        out = rest[0]
        labels = []
        files = rest[1:]
        if "--labels" in files:
            i = files.index("--labels")
            files, labels = files[:i], files[i + 1:]
        columns = 2
        if "--columns" in files:
            i = files.index("--columns")
            columns = max(1, int(files[i + 1]))
            files = files[:i] + files[i + 2:]
        w, h = 800, 450
        rows = (len(files) + columns - 1) // columns
        sheet = Image.new("RGB", (w * columns, h * rows), "black")
        draw = ImageDraw.Draw(sheet)
        for i, f in enumerate(files):
            im = Image.open(f).convert("RGB").resize((w, h))
            x, y = (i % columns) * w, (i // columns) * h
            sheet.paste(im, (x, y))
            if i < len(labels):
                draw.rectangle([x, y, x + 8 + 7 * len(labels[i]), y + 22], fill="black")
                draw.text((x + 6, y + 5), labels[i], fill="white")
        sheet.save(out)
        print("saved", out)
        return 0

    print("unknown command:", cmd)
    return 1


if __name__ == "__main__":
    sys.exit(main())
