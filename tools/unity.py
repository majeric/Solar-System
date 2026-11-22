"""Drives the shared Unity editor for Heliopause from the command line, safely and briefly.

    python tools/unity.py playing                  # True/False: is anyone in play mode? (exit 0 only on False)
    python tools/unity.py eval "return 1 + 1;"     # run C# in the editor (5 s limit), print the result
    python tools/unity.py compile                  # refresh and compile; refuses while playing; prints errors
    python tools/unity.py play                     # refresh, compile, enter play mode and wait until the world is ready
    python tools/unity.py stop                     # leave play mode
    python tools/unity.py open-scene Assets/Scenes/LargeSolarSystem.unity   # open a scene (refuses unsaved changes; waits for it)
    python tools/unity.py open-scene Assets/Scenes/Foo.unity --discard      # ...dropping the open scene's changes (a test run's own)
    python tools/unity.py site elevator-base       # TestSites.Place: ship and astronaut to a standard site
    python tools/unity.py sun                      # the sun's height where the ship is, or the astronaut when the ship is away (-1 .. 1)
    python tools/unity.py wait-sun 0.35 0.85       # wait until the sun's height at the ship is in that range
    python tools/unity.py --mine wait-sun 0.35 0.85 [rate]   # ...in your own session, time sped up (20x) meanwhile
    python tools/unity.py shoot out.png 16 5 -18   # render from the ship's frame (right, up, forward metres), looking at it
                                                   # (the astronaut's instead when the ship is away, parked on the elevator's pad)
    python tools/unity.py sheet out.png a.png b.png --labels "A" "B"   # contact sheet (two columns)
    python tools/unity.py --mine cam over 80 0 30      # TestCamera: the game's camera off the astronaut, 80 m over it, heading 0 (north), 30 down
    python tools/unity.py --mine cam fly 90 1500 40 60 15   # ...fly heading 90 for 1500 m at 40 m/s, 60 m over the ground, 15 down
    python tools/unity.py --mine cam where | shot out.png | release   # where it is; a render from it; give it back
    python tools/unity.py --mine cam cell 9204 out.png  # CellCapture: the camera over cell 9204, in daylight once it's built, a picture from above (then cam release)
    python tools/unity.py sheet out.png a.png b.png c.png d.png --columns 4 --labels ...   # ...or as many as you like
    python tools/unity.py gn-examples              # refresh, compile, then Geometry Nodes: Create Examples, as a job
    python tools/unity.py locked "what" -- CMD...  # run any commands holding the editor lock (see below)
    python tools/unity.py lock-status              # who holds the editor lock, doing what, for how long
    python tools/unity.py players                  # Multiplayer Play Mode's players and their states
    python tools/unity.py players on 2             # launch virtual Player 2 (a second editor); "off 2 3" stops them

Every command that changes the editor checks play mode first and stops if someone else is playing (pass --mine
if you entered play mode yourself with play; --mine is refused unless the running session is the one an agent's play
started, and stop refuses Majeric's game unless it has been idle 5 minutes). A play session no agent started (Majeric's) that has had no input for 5 minutes
is stopped instead (Majeric, 2026-10-07: "assume I'm doing something else and stop the play"); `play` records the
agent that started a session (Temp/play-owner.json), so agents' own sessions are never stopped this way. Exit code 0 on success, 1 on failure, so it chains in shell scripts.

The editor lock: several agents share one editor. Waiters are served first come, first served (Temp/editor-queue), and
nobody is let in while another agent's play session runs (Temp/play-owner.json; your own, or --mine, is not held up).
`play` takes its turn in the line too, then lets go once play has begun. compile and gn-examples each hold a lock file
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
# The unity CLI falls back on any editor it can find, so from this checkout it reached the URP worktree's editor while
# ours was closed (to-do bug-unity-tools-reach-wrong-editor). This pins it, and every script run under `locked`, to ours
os.environ["UNITY_PROJECT_PATH"] = ROOT
LOCK = os.path.join(ROOT, "Temp", "editor.lock")
QUEUE = os.path.join(ROOT, "Temp", "editor-queue")
HELD = "EDITOR_LOCK_HELD"
_CHECKED = False   # this process has seen that the editor answering is ours (_ours)
MINE = False   # set by --mine: the caller's own play session, which must not wait for itself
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
        # com.unity.pipeline 1.0 answers a failed snippet in plain text ("error: COMPILATION_ERROR: ...") and a non-zero exit
        said = (res.stdout + res.stderr).strip()
        if not quiet:
            print("eval failed:" if said.startswith("error:") else "no answer from the editor:", said[:1200 if said.startswith("error:") else 300])
        return False, None
    if not isinstance(data, dict):
        # ... and a snippet that ran with its value alone, as JSON (0.7 wrapped it: success, data.result.result)
        return True, str(data)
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


def _ours():
    """Whether the editor answering is this checkout's: its data path must be our Assets. Asked once a process, and
    only a right answer is remembered; a wrong editor is refused out loud, however quiet the caller"""
    global _CHECKED
    if _CHECKED:
        return True
    ok, path = _eval_once("return UnityEngine.Application.dataPath;", True)
    if not ok:
        return False
    if os.path.normcase(os.path.normpath(path)) != os.path.normcase(os.path.normpath(os.path.join(ROOT, "Assets"))):
        print(f"refusing: the editor that answered is {path}, not this project's ({ROOT})")
        return False
    _CHECKED = True
    return True


def ev(code, quiet=False):
    """Runs C# in the editor; returns the result string, or None if the editor didn't answer, is another project's or
    the code failed.
    With several callers at once the editor's pipeline has been seen to hand one caller another's reply: a snippet
    that returns a value is wrapped to tag its reply with a token of this call's own, and asked again (up to three
    times) if the reply carries someone else's."""
    if not _ours():
        if not quiet:
            print("no answer from this project's editor")
        return None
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


def _me():
    """The name this process is known by in the lock and in Temp/play-owner.json"""
    return WHO or f"pid {os.getppid()}"


def _queue_ahead(ticket):
    """Live tickets older than ours (first come, first served: Temp/editor-queue). Tickets of dead processes are
    removed. Older callers of this tool that don't queue still race for the lock file, as before"""
    ahead = []
    try:
        names = sorted(os.listdir(QUEUE))
    except OSError:
        return ahead
    for name in names:
        try:
            pid = int(name.split("-")[1].split(".")[0])
        except (IndexError, ValueError):
            continue
        if not _alive(pid):
            try:
                os.remove(os.path.join(QUEUE, name))
            except OSError:
                pass
            continue
        if name < ticket:
            ahead.append(name)
    return ahead


def _queue_status():
    """(who, what) of each live waiter, oldest first"""
    waiting = []
    try:
        names = sorted(os.listdir(QUEUE))
    except OSError:
        return waiting
    for name in names:
        try:
            with open(os.path.join(QUEUE, name), encoding="utf-8") as f:
                info = json.load(f)
        except (OSError, ValueError):
            continue
        if _alive(info.get("pid")):
            waiting.append((info.get("who"), info.get("what")))
    return waiting


def _foreign_play():
    """Another agent's play session that is running now (a play session holds the editor between commands, when its
    owner holds no lock), or None. Majeric's own game is not counted here: the commands' play checks deal with it"""
    if MINE:
        return None
    owner = _agent_playing()
    if not owner or owner.get("who") == _me():
        return None
    if playing() != "True" or not _session_is_agents():
        return None
    return owner


class EditorLock:
    """Holds Temp/editor.lock while a command uses the editor; waits in line if someone else holds it. The line is
    first come, first served (Temp/editor-queue), so a long play session isn't starved by shorter jobs, and nobody
    is let in while another agent's play session runs. Commands run under `locked` (EDITOR_LOCK_HELD set) already
    hold it, so they don't wait on themselves."""

    def __init__(self, what, timeout=45 * 60):
        self.what, self.timeout, self.mine = what, timeout, False

    def __enter__(self):
        if os.environ.get(HELD):
            return self
        os.makedirs(os.path.dirname(LOCK), exist_ok=True)
        os.makedirs(QUEUE, exist_ok=True)
        ticket = f"{time.time_ns():020d}-{os.getpid()}.json"
        ticket_path = os.path.join(QUEUE, ticket)
        with open(ticket_path, "w", encoding="utf-8") as f:
            json.dump({"who": _me(), "what": self.what, "pid": os.getpid(), "since": time.time()}, f)
        try:
            return self._wait(ticket)
        finally:
            try:
                os.remove(ticket_path)
            except OSError:
                pass

    def _wait(self, ticket):
        start, told = time.time(), None
        while True:
            note = None
            if os.path.exists(LOCK):
                held = _read_lock()
                if held is None or not _alive(held.get("pid")) or time.time() - held.get("since", 0) > STALE_SECONDS:
                    try:
                        os.remove(LOCK)
                    except OSError:
                        pass
                    time.sleep(0.2)
                    continue
                note = f"{held.get('who')}: {held.get('what')}, {time.time() - held.get('since', 0):.0f} s so far"
            if note is None:
                ahead = _queue_ahead(ticket)
                if ahead:
                    note = f"{len(ahead)} ahead in the queue"
            if note is None:
                play = _foreign_play()
                if play:
                    note = f"{play.get('who')}'s play session is running"
            if note is None:
                try:
                    fd = os.open(LOCK, os.O_CREAT | os.O_EXCL | os.O_WRONLY)
                except FileExistsError:
                    time.sleep(0.2)
                    continue
                with os.fdopen(fd, "w", encoding="utf-8") as f:
                    json.dump({"who": _me(), "what": self.what, "pid": os.getpid(), "since": time.time()}, f)
                self.mine = True
                # Majeric's view of the scene, to put back when done
                self.views = ev(SAVE_VIEWS, quiet=True)
                return self
            if note.split(",")[0] != (told or "").split(",")[0]:
                print(f"waiting for the editor ({note})", flush=True)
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


def _session_is_agents():
    """True when the play session running now is the one an agent started with play: Temp/play-owner.json names a
    live agent and the game's own clock says it began then. A game started from the editor's button after an agent
    stopped with that button (the owner file left behind) doesn't match, since its start time differs"""
    owner = _agent_playing()
    if not owner:
        return False
    since = ev("return UnityEngine.Time.unscaledTimeAsDouble.ToString(\"F0\");", quiet=True)
    try:
        started = time.time() - float(since)
    except (TypeError, ValueError):
        return False
    return abs(started - owner.get("since", 0)) < 120


def require_mine():
    """--mine skips the play check, so it must really be an agent's session (Majeric, 2026-10-26: an agent's --mine
    moved his ship, sped up his clock and stopped his game). Not playing: nothing to disturb"""
    state = playing()
    if state is None:
        sys.exit("the editor didn't answer: not touching it")
    if state == "True" and not _session_is_agents():
        sys.exit("--mine, but this play session wasn't started by an agent's play (Majeric's game?): not touching it")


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
    if not confirm_refresh():
        print("not compiled: the editor never confirmed the refresh, so the new code may not be in it")
        return False
    time.sleep(3)
    ok = wait_compiled()
    if not ok:
        for line in compile_errors():
            print("  " + line)
    return ok


def confirm_refresh(timeout=300):
    """Refreshes until the editor says it did. A refresh that outlasts eval's 5 s comes back as a failure, and it may not
    have happened: the polls after it then find nothing compiling and it reads as clean (2026-10-31). Asking again is
    safe, as a second refresh with nothing new does nothing, so only a reply that came back counts."""
    told = False
    end = time.time() + timeout
    while time.time() < end:
        if ev("UnityEditor.AssetDatabase.Refresh(); return \"ok\";", quiet=True) == "ok":
            return True
        if not told:
            print("the editor didn't confirm the refresh (busy?); asking again")
            told = True
        time.sleep(3)
    return False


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


def _sheet_elsewhere():
    """sheet needs Pillow, which the default python on PATH may lack: run again under another interpreter that has it
    (python3, the py launcher), or say plainly what is missing. Nothing is installed here"""
    if os.environ.get("UNITY_SHEET_RETRY"):
        print("sheet needs Pillow (pip install pillow), which none of the python interpreters found has")
        return 1
    for exe in (["python3"], ["py", "-3"], ["py"]):
        try:
            if subprocess.run(exe + ["-c", "import PIL"], capture_output=True).returncode == 0:
                return subprocess.run(exe + [os.path.abspath(__file__)] + sys.argv[1:], env=dict(os.environ, UNITY_SHEET_RETRY="1")).returncode
        except OSError:
            continue
    print(f"sheet needs Pillow, and {sys.executable} has none (nor python3 or py). Install it: pip install pillow")
    return 1


def main():
    global WHO, MINE
    args = sys.argv[1:]
    mine = "--mine" in args
    MINE = mine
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
    if mine and cmd not in ("playing", "lock-status", "sheet"):
        require_mine()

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
        owner = _agent_playing()
        if owner:
            print(f"play session: {owner.get('who')}, {time.time() - owner.get('since', 0):.0f} s (Temp/play-owner.json)")
        for who, what in _queue_status():
            print(f"waiting: {who}: {what}")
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
        # Takes its turn in the line like compile (it used to take no lock). The lock is let go once play has begun;
        # the play-owner file then keeps the others out while the session runs
        with EditorLock("play"):
            require_not_playing(mine)
            # Auto-refresh is off: pick up changed files first
            if not refresh():
                return 1
            with open(OWNER, "w", encoding="utf-8") as f:
                json.dump({"who": _me(), "pid": os.getppid(), "since": time.time()}, f)
            ev("UnityEditor.PlayModeWindow.SetPlayModeFocused(false); UnityEditor.EditorApplication.isPlaying = true; return \"play\";", quiet=True)
        time.sleep(25)
        for _ in range(40):
            r = ev("return (Time.time > 3) + \" \" + (SpaceElevator.Instance && SpaceElevator.Instance.Built);".replace("Time.time", "UnityEngine.Time.time"), quiet=True)
            if r == "True True":
                print("playing, world ready")
                return 0
            time.sleep(3)
        print("playing, but the world didn't report ready:", r)
        return 1

    if cmd == "stop":
        # Only an agent's own session, or Majeric's after 5 minutes without input (stop_if_idle stops that itself)
        if not mine:
            state = stop_if_idle(playing())
            if state == "False":
                print("stopped")
                return 0
            if state is None or not _session_is_agents():
                sys.exit("this play session wasn't started by an agent (Majeric's game?): not stopping it")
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
var astronaut = UnityEngine.Object.FindFirstObjectByType<PlayerController>();
if (astronaut && astronaut.gameObject.activeInHierarchy && (astronaut.transform.position - p).magnitude > 100) p = astronaut.transform.position;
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
        # In your own session (--mine) the clock runs 20x while waiting, so a day passes in 30 s, and is put back
        # after. The game's TimeWarp runs on rails and refuses near a surface; Time.timeScale steps the same physics
        # more often per frame, so a parked ship and the planet's spin stay as they are. Never in Majeric's game.
        rate = float(rest[2]) if len(rest) >= 3 else 20.0
        fast = mine and rate > 1
        if fast:
            ev(f"Time.timeScale = {rate}f; return Time.timeScale.ToString();", quiet=True)
        try:
            for _ in range(600 if fast else 120):
                r = ev(sun_at_ship, quiet=True)
                try:
                    h = float(r)
                except (TypeError, ValueError):
                    h = None
                if h is not None and lo <= h <= hi:
                    print("sun height", h)
                    return 0
                print(r, end=" ", flush=True)
                time.sleep(0.5 if fast else 8)
            print("\nthe sun didn't reach", lo, "to", hi)
            return 1
        finally:
            if fast:
                ev("Time.timeScale = 1f; return Time.timeScale.ToString();", quiet=True)

    if cmd == "shoot":
        path = os.path.abspath(rest[0]).replace("\\", "/")
        right, up, forward = (float(x) for x in (rest[1:4] if len(rest) >= 4 else ("16", "5", "-18")))
        fov = rest[4] if len(rest) >= 5 else "60"
        r = ev(f"""
var ship = Ship.Main; var t = ship.transform; var p = t.position;
var astronaut = UnityEngine.Object.FindFirstObjectByType<PlayerController>();
if (astronaut && astronaut.gameObject.activeInHierarchy && (astronaut.transform.position - p).magnitude > 100) {{ t = astronaut.transform; p = t.position; }}
var eye = p + t.right * {right}f + t.up * {up}f + t.forward * {forward}f;
return SceneCapture.CaptureFrom(eye, UnityEngine.Quaternion.LookRotation((p - eye).normalized, t.up), "{path}", {fov});""")
        print(r)
        return 0 if r and r.startswith("Saved") else 1

    if cmd == "cam":
        # TestCamera: a camera free of physics, held in the body's frame (only in your own session: --mine)
        if not mine:
            print("cam takes the game's camera: only in your own play session (--mine)")
            return 1
        sub, a = rest[0], rest[1:]
        if sub == "over":
            h, heading, pitch = (a + ["80", "0", "30"][len(a):])[:3]
            r = ev(f"return TestCamera.AboveAstronaut({h}f, {heading}f, {pitch}f);")
        elif sub == "fly":
            heading, dist, speed, h, pitch = (a + ["0", "1000", "30", "60", "15"][len(a):])[:5]
            r = ev(f"return TestCamera.Fly({heading}f, {dist}f, {speed}f, {h}f, {pitch}f);")
        elif sub == "wait":
            r = None
            for _ in range(600):
                r = ev("return TestCamera.Flying.ToString();", quiet=True)
                if r != "True":
                    break
                time.sleep(2)
            r = ev("return TestCamera.Where();")
        elif sub == "where":
            r = ev("return TestCamera.Where();")
        elif sub == "shot":
            path = os.path.abspath(a[0]).replace("\\", "/")
            fov = a[1] if len(a) > 1 else "60"
            r = ev(f"var c = UnityEngine.Camera.main; return SceneCapture.CaptureFrom(c.transform.position, c.transform.rotation, \"{path}\", {fov});")
        elif sub == "cell":
            path = os.path.abspath(a[1]).replace("\\", "/")
            done = os.path.join(ROOT, "Temp", "cell-capture.txt")
            r = ev(f"return CellCapture.Start({int(a[0])}, \"{path}\", true);")
            for _ in range(150):
                if not r or not r.startswith("started") or os.path.exists(done):
                    break
                time.sleep(1)
            if r and r.startswith("started"):
                r = open(done, encoding="utf-8").read() if os.path.exists(done) else "not captured: no result after 150 s"
        elif sub == "release":
            r = ev("return TestCamera.Release();")
        else:
            print("cam over|fly|wait|where|shot|cell|release")
            return 1
        print(r)
        return 0 if r and not r.startswith(("no ", "not ", "take ")) else 1

    if cmd == "sheet":
        try:
            from PIL import Image, ImageDraw
        except ImportError:
            return _sheet_elsewhere()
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
