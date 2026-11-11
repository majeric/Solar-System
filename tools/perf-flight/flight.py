"""The builders' frame-budget fly-over: play, put the ship at a standard site, time how long the area takes to fill,
then fly 60 m/s 150 m up for SECONDS (teleported each second) with the Profiler on, and record every frame's
PlayerLoop, each builder's Update, GC.Collect and GC.Alloc. Writes <label>.tsv (a row a frame), <label>.txt (summary).

usage: python tools/perf-flight/flight.py <label> [seconds] [site]   (run inside: python tools/unity.py --who perf-flight locked "flight" -- ...)
Results land in Temp/perf-flight/. Never leave it running: stopping the shell does not stop this script (see unity-editor-ops).
"""
import os
import subprocess
import sys
import time

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
sys.path.insert(0, os.path.join(ROOT, "tools"))
os.chdir(ROOT)
import unity  # noqa: E402

HERE = os.path.join(ROOT, "Temp", "perf-flight")
os.makedirs(HERE, exist_ok=True)
LABEL = sys.argv[1] if len(sys.argv) > 1 else "run"
SECONDS = int(sys.argv[2]) if len(sys.argv) > 2 else 150
SPEED = 60.0
SITE = sys.argv[3] if len(sys.argv) > 3 else "pad-space-elevator"


def ev(code):
    return unity.ev(code) or ""


SCAN = r'''
int from = System.Math.Max(UnityEditorInternal.ProfilerDriver.firstFrameIndex, FROM);
int last = UnityEditorInternal.ProfilerDriver.lastFrameIndex;
var sb = new System.Text.StringBuilder();
string[] names = { "LayoutEdges.Update", "LayoutCellGround.Update", "LayoutRivers.Update" };
var clock = System.Diagnostics.Stopwatch.StartNew();
int f = from;
for (; f <= last && clock.ElapsedMilliseconds < 600; f++)
{
	using (var v = UnityEditorInternal.ProfilerDriver.GetRawFrameDataView(f, 0))
	{
		if (v == null || !v.valid) continue;
		int idLoop = v.GetMarkerId("PlayerLoop"), idGc = v.GetMarkerId("GC.Collect"), idAlloc = v.GetMarkerId("GC.Alloc");
		var kinds = new System.Collections.Generic.Dictionary<int, int>();
		double loop = 0, gc = 0; long alloc = 0;
		double[] b = new double[3]; double[] bgc = new double[3];
		var detail = new System.Text.StringBuilder();
		int n = v.sampleCount;
		for (int i = 0; i < n; i++)
		{
			int id = v.GetSampleMarkerId(i);
			if (id == idLoop) { loop += v.GetSampleTimeMs(i); continue; }
			if (id == idGc) { gc += v.GetSampleTimeMs(i); continue; }
			if (id == idAlloc) { if (v.GetSampleMetadataCount(i) > 0) alloc += v.GetSampleMetadataAsLong(i, 0); continue; }
			if (!kinds.TryGetValue(id, out int k))
			{
				k = -1;
				string nm = v.GetMarkerName(id);
				for (int q = 0; q < 3; q++) { if (nm.Contains(names[q])) k = q; }
				kinds[id] = k;
			}
			if (k < 0) continue;
			double t = v.GetSampleTimeMs(i);
			b[k] += t;
			int kids = v.GetSampleChildrenCountRecursive(i);
			var top = new System.Collections.Generic.Dictionary<int, double>();
			for (int j = i + 1; j <= i + kids && j < n; j++)
			{
				int cid = v.GetSampleMarkerId(j);
				double ct = v.GetSampleTimeMs(j);
				if (cid == idGc) bgc[k] += ct;
				if (t >= 4 && ct >= 1) { top.TryGetValue(cid, out double o); if (ct > o) top[cid] = ct; }
			}
			if (t >= 4)
			{
				detail.Append(" | " + k + ":");
				foreach (var e in top) detail.Append(" " + v.GetMarkerName(e.Key).Replace(" ", "_") + "=" + e.Value.ToString("F1"));
			}
		}
		if (loop >= 40)
		{
			var big = new System.Collections.Generic.Dictionary<int, double>();
			for (int i = 0; i < n; i++)
			{
				double t = v.GetSampleTimeMs(i);
				if (t < 8) continue;
				int id = v.GetSampleMarkerId(i);
				big.TryGetValue(id, out double o); if (t > o) big[id] = t;
			}
			detail.Append(" || big:");
			foreach (var e in big)
			{
				string m = v.GetMarkerName(e.Key);
				if (m == "PlayerLoop" || m.StartsWith("UpdateScene") || m.EndsWith("ScriptRunBehaviourUpdate") || m == "BehaviourUpdate") continue;
				detail.Append(" " + m.Replace(" ", "_") + "=" + e.Value.ToString("F1"));
			}
		}
		sb.Append(f + "\t" + v.frameTimeMs.ToString("F2") + "\t" + loop.ToString("F2") + "\t" + b[0].ToString("F2") + "\t" + b[1].ToString("F2") + "\t" + b[2].ToString("F2") + "\t" + gc.ToString("F2") + "\t" + (bgc[0] + bgc[1] + bgc[2]).ToString("F2") + "\t" + (alloc / 1024) + "\t" + detail + "\n");
	}
}
return "last " + (f - 1) + "\n" + sb;
'''

STATE = r'''
var e = UnityEngine.Object.FindFirstObjectByType<Layout.LayoutEdges>();
var r = UnityEngine.Object.FindFirstObjectByType<Layout.LayoutRivers>();
var g = Layout.LayoutCellGround.Instance;
return (g ? g.Settled.ToString() : "-") + " " + (e ? e.Settled.ToString() : "-") + " " + (r ? r.Settled.ToString() : "-");
'''

REPORTS = r'''
var e = UnityEngine.Object.FindFirstObjectByType<Layout.LayoutEdges>();
var r = UnityEngine.Object.FindFirstObjectByType<Layout.LayoutRivers>();
var g = Layout.LayoutCellGround.Instance;
return "ground: " + (g ? g.Report : "-") + "\nedges: " + (e ? e.Report : "-") + "\nrivers: " + (r ? r.Report : "-");
'''

FLY = r'''
Ship ship = Ship.Flown;
CelestialBody body = null;
foreach (CelestialBody b in GameWorld.Current.Bodies) { if (b.bodyName == "Humble Abode") body = b; }
IRotatingFrame frame = RotatingFrame.Of(body);
if (RECORD)
{
	UnityEngine.Vector3 local = frame.ToLocal(ship.Rigidbody.position);
	PlayerPrefs.SetString("perfFlightStart", local.x + "," + local.y + "," + local.z);
}
string[] s = PlayerPrefs.GetString("perfFlightStart").Split(',');
UnityEngine.Vector3 start = new UnityEngine.Vector3(float.Parse(s[0]), float.Parse(s[1]), float.Parse(s[2]));
UnityEngine.Vector3 up0 = start.normalized;
UnityEngine.Vector3 axis = UnityEngine.Vector3.Cross(up0, UnityEngine.Vector3.ProjectOnPlane(UnityEngine.Vector3.forward, up0)).normalized;
float radius = start.magnitude + 150;
float angle = STEP * SPEED / radius * UnityEngine.Mathf.Rad2Deg;
UnityEngine.Vector3 dir = UnityEngine.Quaternion.AngleAxis(angle, axis) * up0;
UnityEngine.Vector3 local2 = dir * radius;
UnityEngine.Vector3 world = frame.ToWorld(local2);
UnityEngine.Vector3 tangent = frame.PhysicsRotation * UnityEngine.Vector3.Cross(axis, dir).normalized;
UnityEngine.Vector3 upWorld = frame.PhysicsRotation * dir;
ship.TeleportTo(world, frame.VelocityAt(world) + tangent * SPEED_NOW, UnityEngine.Quaternion.LookRotation(tangent, upWorld));
return "ok " + STEP;
'''


def fly(step, moving=True, record=False):
    return ev(FLY.replace("RECORD", "true" if record else "false").replace("STEP", str(step)).replace("SPEED_NOW", f"{SPEED if moving else 0.0}f").replace("SPEED", f"{SPEED}f"))


def wait_settled(out, what, limit=240):
    t0 = time.time()
    while time.time() - t0 < limit:
        s = ev(STATE)
        if s == "True True True":
            secs = time.time() - t0
            out.write(f"{what}: settled in {secs:.0f} s\n")
            return secs
        time.sleep(1)
    out.write(f"{what}: not settled after {limit} s ({ev(STATE)})\n")
    return None


def main():
    out = open(os.path.join(HERE, LABEL + ".txt"), "w", encoding="utf-8")
    tsv = open(os.path.join(HERE, LABEL + ".tsv"), "w", encoding="utf-8")
    tsv.write("frame\tframe_ms\tloop_ms\tedges_ms\tground_ms\trivers_ms\tgc_ms\tgc_in_builders_ms\talloc_kb\tdetail\n")
    if subprocess.run([sys.executable, "tools/unity.py", "--who", "perf-flight", "play"]).returncode != 0:
        print("play failed")
        return 1
    for _ in range(60):
        if ev("return Frontend.Instance != null && Frontend.Instance.CurrentPage == Frontend.Page.Playing ? \"yes\" : \"no\";") == "yes":
            break
        time.sleep(2)
    time.sleep(5)
    # A standard site, the test camera 150 m over it, the Profiler on, and the time the area takes to fill
    for _ in range(40):
        if subprocess.run([sys.executable, "tools/unity.py", "--mine", "site", SITE]).returncode == 0:
            break
        time.sleep(3)
    # PIXEL_LIGHTS=<n> sets the pixel light limit for this run; NIGHT=1 waits (at 20x time) for the dark, so the pads' lights are on
    if os.environ.get("PIXEL_LIGHTS"):
        ev("UnityEngine.QualitySettings.pixelLightCount = " + os.environ["PIXEL_LIGHTS"] + "; return \"ok\";")
    if os.environ.get("NIGHT"):
        subprocess.run([sys.executable, "tools/unity.py", "--mine", "wait-sun", "-1", "-0.4"])
    ev("UnityEditorInternal.ProfilerDriver.ClearAllFrames(); UnityEditorInternal.ProfilerDriver.profileEditor = false; UnityEditorInternal.ProfilerDriver.enabled = true; return \"on\";")
    subprocess.run([sys.executable, "tools/unity.py", "--mine", "cam", "over", "150", "0", "15"])
    scanned = 0

    def scan():
        nonlocal scanned
        text = ev(SCAN.replace("FROM", str(scanned)))
        if text.startswith("last "):
            first, _, rest = text.partition("\n")
            scanned = int(first.split()[1]) + 1
            tsv.write(rest)
            tsv.flush()
        else:
            out.write("scan: " + text[:300] + "\n")

    # (the builders start within a moment of the camera arriving: wait for them to be busy, then time them)
    t0 = time.time()
    for _ in range(12):
        if ev(STATE) != "True True True":
            break
        time.sleep(0.5)
    while time.time() - t0 < 300:
        scan()
        if ev(STATE) == "True True True":
            break
        time.sleep(0.7)
    fill = time.time() - t0
    out.write(f"fill at the site: {fill:.0f} s ({ev(STATE)})\n")
    # Every built cell's meshes, for comparing what is built with and without the budget
    for _ in range(6):
        scan()
        time.sleep(0.7)
    dump = os.path.join(ROOT, "Temp", "budget-dump.tsv")
    if os.path.exists(dump):
        os.remove(dump)
    ev(open(os.path.join(os.path.dirname(os.path.abspath(__file__)), "dump.cs"), encoding="utf-8").read())
    for _ in range(60):
        if os.path.exists(dump):
            break
        time.sleep(1)
    time.sleep(1)
    if os.path.exists(dump):
        import shutil
        shutil.copy(dump, os.path.join(HERE, LABEL + "-dump.tsv"))
        shutil.copy(dump.replace(".tsv", ".bin"), os.path.join(HERE, LABEL + "-dump.bin"))
    tsv.write("# flight\n")
    print(ev(f"return TestCamera.Fly(0f, {SECONDS * SPEED}f, {SPEED}f, 150f, 15f);"))
    t0 = time.time()
    while time.time() - t0 < SECONDS + 5 and ev("return TestCamera.Flying.ToString();") == "True":
        scan()
        time.sleep(0.7)
    # Stopped: time the catching up
    t1 = time.time()
    while time.time() - t1 < 300:
        scan()
        if ev(STATE) == "True True True":
            break
        time.sleep(0.7)
    scan()
    out.write(f"caught up after the flight: {time.time() - t1:.0f} s ({ev(STATE)})\n")
    ev("UnityEditorInternal.ProfilerDriver.enabled = false; return \"off\";")
    out.write(ev(REPORTS) + "\n")
    tsv.close()
    out.close()
    subprocess.run([sys.executable, "tools/unity.py", "--who", "perf-flight", "--mine", "stop"])
    import shutil
    shutil.copy(os.path.join(ROOT, "Temp", "refresh.log"), os.path.join(HERE, LABEL + "-refresh.log"))
    print("done:", LABEL)
    return 0


if __name__ == "__main__":
    sys.exit(main())
