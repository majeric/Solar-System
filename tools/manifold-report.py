"""Checks building graphs for closed, manifold meshes (GeometryNodes.Editor.ManifoldCheck) and writes a report, a few graphs a frame so
the editor stays free. Read-only apart from the report; stops, and says so, if play starts. Run it under the editor lock:

    python tools/unity.py --who <name> locked "manifold report" -- python tools/manifold-report.py --name <name> [folders or graphs...]

    python tools/manifold-report.py --name homes Assets/GeometryNodes/Buildings/Homes
    python tools/manifold-report.py --name barn "Assets/GeometryNodes/Landscape/Graphs/Barn.asset"
    python tools/manifold-report.py                  # every building graph (about 30 s), to Temp/manifold-report-all.tsv
    python tools/manifold-report.py --no-plants      # the same, trees, bushes and wild plants left out of the totals and rows

A graph that takes a plot (a Region input) is given one: its own size where TownGraphs, CivicGraphs or HomesGraphs list it, else 14 x 11 m;
one that takes a Footprint is given an 8 x 6 m rectangle. Their rows say so in the input column ("plot 24x20", "footprint 8x6").

The report is Temp/manifold-report-<name>.tsv: a row a graph (mesh "all", everything it builds) and a row a mesh it makes (by material,
by named part, each named object as "object <name>", each instanced shape once as "instance <placement>"; a row that is one map tile of a
mesh cut into tiles says so, as its cut seams read as open edges the whole mesh doesn't have),
with triangles, shells, open, non-manifold and flipped edges, zero-area faces, stray vertices, inside-out shells, manifold (yes, no,
or empty: it built nothing), seconds, any error, the input it was given, and "plant" on a plant's rows (a part, object or placement named
after a graph under Trees, Bushes or Wild). It prints the totals.
"""
import argparse
import csv
import os
import subprocess
import sys
import time

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))

# Every building graph (Majeric, 2026-11-03: "review the building graphs and fix any non-manifold issues"): plants, terrain and water left out
FOLDERS = [
    "Assets/GeometryNodes/Tower Kit", "Assets/GeometryNodes/Village Kit", "Assets/GeometryNodes/World/Town Kit", "Assets/GeometryNodes/World/Dryfield",
    "Assets/GeometryNodes/World/Saltmere", "Assets/GeometryNodes/World/Thwaite", "Assets/GeometryNodes/World/Carrowmoor", "Assets/GeometryNodes/World/Appleforth",
    "Assets/GeometryNodes/World/Wintermarch", "Assets/GeometryNodes/World/Every", "Assets/GeometryNodes/World/Crops", "Assets/GeometryNodes/World/Industry",
    "Assets/GeometryNodes/World/Rail", "Assets/GeometryNodes/Buildings", "Assets/GeometryNodes/Village", "Assets/GeometryNodes/City", "Assets/GeometryNodes/Landmarks",
] + [f"Assets/GeometryNodes/Landscape/Graphs/{n}.asset" for n in
     ("Barn", "Greenhouse", "Dome", "Villa", "Village", "Town", "Stewardship", "Terraced Tower", "Ruin", "Ruins", "Skywalk")]

BODY = r'''
var paths = new System.Collections.Generic.List<string>();
foreach (var t in new[] { TARGETS }) {
	if (t.EndsWith(".asset")) { paths.Add(t); continue; }
	foreach (var g in UnityEditor.AssetDatabase.FindAssets("t:GeometryGraph", new[] { t })) { paths.Add(UnityEditor.AssetDatabase.GUIDToAssetPath(g)); }
}
paths = System.Linq.Enumerable.ToList(System.Linq.Enumerable.Distinct(paths));
var report = @"REPORT"; var progress = @"PROGRESS"; bool noPlants = NOPLANTS;
var plantNames = new System.Collections.Generic.HashSet<string>();
foreach (var g in UnityEditor.AssetDatabase.FindAssets("t:GeometryGraph", new[] { "Assets/GeometryNodes/Trees", "Assets/GeometryNodes/Bushes", "Assets/GeometryNodes/Wild" })) { plantNames.Add(System.IO.Path.GetFileNameWithoutExtension(UnityEditor.AssetDatabase.GUIDToAssetPath(g))); }
System.Func<string, bool> plant = n => { if (string.IsNullOrEmpty(n)) { return false; } foreach (var seg in n.Split('/')) { if (plantNames.Contains(System.Text.RegularExpressions.Regex.Replace(seg, @"\s*\d+$", ""))) { return true; } } return false; };
System.Func<string, bool> skip = noPlants ? plant : null;
System.IO.File.WriteAllText(report, "path\tmesh\ttriangles\tshells\topen\tnon-manifold\tflipped\tzero-area\tstray\tinside-out\tmanifold\tseconds\terror\tinput\tplant\n");
int i = 0;
string given = "";
string Row(string path, string mesh, GeometryNodes.Editor.ManifoldCheck.Result r, double s, string error, bool isPlant = false) => $"{path}\t{mesh}\t{r.Triangles}\t{r.Shells}\t{r.OpenEdges}\t{r.NonManifoldEdges}\t{r.FlippedEdges}\t{r.ZeroArea}\t{r.Stray}\t{r.InsideOut}\t{(error != null ? "error" : r.Triangles == 0 ? "empty" : r.Manifold ? "yes" : "no")}\t{s:F2}\t{error}\t{given}\t{(isPlant ? "plant" : "")}\n";
UnityEditor.EditorApplication.CallbackFunction step = null;
step = () => {
	if (UnityEditor.EditorApplication.isPlayingOrWillChangePlaymode) { UnityEditor.EditorApplication.update -= step; System.IO.File.WriteAllText(progress, $"stopped for play at {i}/{paths.Count}"); return; }
	var start = System.DateTime.Now;
	while (i < paths.Count && (System.DateTime.Now - start).TotalSeconds < 0.4) {
		string path = paths[i++]; var sb = new System.Text.StringBuilder(); var t0 = System.DateTime.Now;
		var made = new System.Collections.Generic.List<UnityEngine.Mesh>();
		try {
			var graph = UnityEditor.AssetDatabase.LoadAssetAtPath<GeometryNodes.GeometryGraph>(path);
			if (graph == null) { throw new System.IO.FileNotFoundException("no graph at " + path); }
			var inputs = new System.Collections.Generic.Dictionary<string, object>(); given = "";
			string graphName = System.IO.Path.GetFileNameWithoutExtension(path);
			foreach (var inp in graph.inputs) {
				if (inp.kind != GeometryNodes.ValueKind.Geometry) { continue; }
				if (inp.name == "Region") {
					UnityEngine.Vector2 size;
					if (!Heliopause.GeometryNodes.Editor.TownGraphs.Plots.TryGetValue(graphName, out size) && !Heliopause.GeometryNodes.Editor.CivicGraphs.Plots.TryGetValue(graphName, out size)
						&& !Heliopause.GeometryNodes.Editor.HomesGraphs.PlotSizes.TryGetValue(graphName, out size)) { size = new UnityEngine.Vector2(14, 11); }
					inputs["Region"] = Heliopause.GeometryNodes.Editor.HomesGraphs.Plot(UnityEngine.Vector3.zero, size.x, size.y); given = $"plot {size.x:0.#}x{size.y:0.#}";
				} else if (inp.name == "Footprint") {
					var curves = new GeometryNodes.CurveData();
					curves.AddSpline(new System.Collections.Generic.List<UnityEngine.Vector3> { new UnityEngine.Vector3(-4, 0, -3), new UnityEngine.Vector3(4, 0, -3), new UnityEngine.Vector3(4, 0, 3), new UnityEngine.Vector3(-4, 0, 3) }, true);
					inputs["Footprint"] = new GeometryNodes.Geometry { Curves = curves }; given = "footprint 8x6";
				}
			}
			var output = graph.Build(inputs);
			var lists = new System.Collections.Generic.List<(string, System.Collections.Generic.List<GeometryNodes.GeometryOutput.MeshPart>)> { ("", output.Meshes) };
			foreach (var p in output.Parts) { lists.Add((p.Name, p.Meshes)); }
			var pieces = System.Linq.Enumerable.ToList(GeometryNodes.Editor.ManifoldCheck.Pieces(output, skip));
			foreach (var (name, list) in lists) { foreach (var m in list) { if (m.Mesh != null && !UnityEditor.AssetDatabase.Contains(m.Mesh)) { made.Add(m.Mesh); } } }
			foreach (var o in output.Objects) { foreach (var m in o.Meshes) { if (m.Mesh != null && !UnityEditor.AssetDatabase.Contains(m.Mesh)) { made.Add(m.Mesh); } } }
			foreach (var inst in output.Instances) { foreach (var m in new[] { inst.Mesh, inst.Middle, inst.Far }) { if (m != null && !UnityEditor.AssetDatabase.Contains(m) && !made.Contains(m)) { made.Add(m); } } }
			double s = (System.DateTime.Now - t0).TotalSeconds;
			sb.Append(Row(path, "all", GeometryNodes.Editor.ManifoldCheck.Check(output, skip), s, null));
			foreach (var (name, list) in lists) { bool p = plant(name); if (p && noPlants) { continue; } foreach (var m in list) { if (m.Level == 0) { sb.Append(Row(path, (name == "" ? "" : name + " ") + "material " + m.Material + (string.IsNullOrEmpty(m.Tile) ? "" : $" tile {m.Tile} (a cut piece: its seams read open)"), GeometryNodes.Editor.ManifoldCheck.Check(new[] { m.Mesh }), 0, null, p)); } } }
			foreach (var (name, meshes) in pieces) { if (name != "") { sb.Append(Row(path, name, GeometryNodes.Editor.ManifoldCheck.Check(meshes), 0, null, plant(name.Substring(name.IndexOf(' ') + 1)))); } }
		} catch (System.Exception e) { sb.Append(Row(path, "all", default, (System.DateTime.Now - t0).TotalSeconds, e.GetType().Name + ": " + e.Message.Replace("\t", " ").Replace("\n", " "))); }
		foreach (var m in made) { UnityEngine.Object.DestroyImmediate(m); }
		System.IO.File.AppendAllText(report, sb.ToString());
	}
	System.IO.File.WriteAllText(progress, i >= paths.Count ? $"done {paths.Count}" : $"{i}/{paths.Count}");
	if (i >= paths.Count) { UnityEditor.EditorApplication.update -= step; }
};
UnityEditor.EditorApplication.update += step;
return $"queued {paths.Count}";
'''


def main():
    parser = argparse.ArgumentParser(description="Manifold check over building graphs, to Temp/manifold-report-<name>.tsv")
    parser.add_argument("targets", nargs="*", help="folders or graph .asset paths under Assets/ (none: every building graph)")
    parser.add_argument("--name", default=None, help="the report's name (default: all, or the first target's)")
    parser.add_argument("--timeout", type=float, default=280, help="seconds to wait for the editor (default 280)")
    parser.add_argument("--no-plants", action="store_true", help="leave trees, bushes and wild plants out of the totals and rows")
    args = parser.parse_args()
    targets = [t.replace("\\", "/").rstrip("/") for t in args.targets] or FOLDERS
    name = args.name or ("all" if not args.targets else os.path.splitext(os.path.basename(targets[0]))[0].replace(" ", "-").lower())
    report = os.path.join(ROOT, "Temp", f"manifold-report-{name}.tsv")
    progress = report + ".progress"
    if os.path.exists(progress):
        os.remove(progress)
    listed = ", ".join('@"' + t.replace('"', '""') + '"' for t in targets)
    code = BODY.replace("TARGETS", listed).replace("REPORT", report).replace("PROGRESS", progress).replace("NOPLANTS", "true" if args.no_plants else "false")
    if subprocess.run([sys.executable, "tools/unity.py", "eval", code], cwd=ROOT).returncode != 0:
        sys.exit("the editor didn't take the job (playing, or busy?)")
    start = time.time()
    while True:
        state = open(progress).read() if os.path.exists(progress) else "starting"
        if state.startswith("done") or state.startswith("stopped"):
            break
        if time.time() - start > args.timeout:
            sys.exit(f"not finished after {args.timeout:.0f} s ({state}); the report so far is {report}")
        time.sleep(2)

    rows = [r for r in csv.DictReader(open(report, encoding="utf8"), delimiter="\t") if r["mesh"] == "all"]
    count = {k: sum(1 for r in rows if r["manifold"] == k) for k in ("yes", "no", "empty", "error")}
    print(f"{state}: {len(rows)} graphs, {count['no']} not manifold, {count['yes']} manifold, {count['empty']} empty, {count['error']} errors")
    for r in rows:
        if r["manifold"] in ("no", "error"):
            print(f"  {r['path']}: open {r['open']}, non-manifold {r['non-manifold']}, flipped {r['flipped']}, zero-area {r['zero-area']}, "
                  f"inside-out {r['inside-out']}{', ' + r['error'] if r['error'] else ''}")
    print(report)
    sys.exit(0 if state.startswith("done") and count["no"] == 0 and count["error"] == 0 else 1)


main()
