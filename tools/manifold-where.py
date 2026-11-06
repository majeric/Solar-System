"""Says WHERE a graph's mesh fails the manifold check (GeometryNodes.Editor.ManifoldCheck's rules): for each part and material mesh, the
open, non-manifold and flipped edges and the zero-area faces, with their positions (in the graph's own space, welded to 0.1 mm), so a
fix can go to the piece that makes them. Read-only; wrap it in the editor lock like the report:

    python tools/unity.py --who <name> locked "manifold where" -- python tools/manifold-where.py "Assets/GeometryNodes/Buildings/Dryfield/Farm/Masseria.asset" [--limit 12]

Prints to the terminal and Temp/manifold-where.txt.
"""
import argparse
import os
import subprocess
import sys

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))

BODY = r'''
var sb = new System.Text.StringBuilder();
int limit = LIMIT;
var graph = UnityEditor.AssetDatabase.LoadAssetAtPath<GeometryNodes.GeometryGraph>(@"GRAPH");
var output = graph.Build(new System.Collections.Generic.Dictionary<string, object>());
var lists = new System.Collections.Generic.List<(string, System.Collections.Generic.List<GeometryNodes.GeometryOutput.MeshPart>)> { ("", output.Meshes) };
foreach (var p in output.Parts) { lists.Add((p.Name, p.Meshes)); }
string F(UnityEngine.Vector3 v) => $"({v.x:F3},{v.y:F3},{v.z:F3})";
foreach (var (pname, list) in lists) { foreach (var mp in list) {
	if (mp.Level != 0) { continue; }
	var mesh = mp.Mesh; var verts = mesh.vertices; var tris = mesh.triangles;
	var keys = new System.Collections.Generic.Dictionary<(long, long, long), int>(); var pts = new System.Collections.Generic.List<UnityEngine.Vector3>();
	var w = new int[verts.Length];
	for (int i = 0; i < verts.Length; i++) {
		var p = verts[i]; var key = ((long)UnityEngine.Mathf.Round(p.x / 1e-4f), (long)UnityEngine.Mathf.Round(p.y / 1e-4f), (long)UnityEngine.Mathf.Round(p.z / 1e-4f));
		if (!keys.TryGetValue(key, out int id)) { id = pts.Count; keys[key] = id; pts.Add(p); }
		w[i] = id;
	}
	var edges = new System.Collections.Generic.Dictionary<(int, int), (int c, int f, System.Collections.Generic.List<int> t)>();
	var zero = new System.Collections.Generic.List<int>();
	for (int t = 0; t < tris.Length; t += 3) {
		int a = w[tris[t]], b = w[tris[t + 1]], c = w[tris[t + 2]];
		if (UnityEngine.Vector3.Cross(pts[b] - pts[a], pts[c] - pts[a]).sqrMagnitude < 1e-14f) { zero.Add(t / 3); }
		foreach (var (from, to) in new[] { (a, b), (b, c), (c, a) }) {
			if (from == to) { continue; }
			var k = from < to ? (from, to) : (to, from);
			if (!edges.TryGetValue(k, out var s)) { s = (0, 0, new System.Collections.Generic.List<int>()); }
			s.c++; if (from < to) { s.f++; } s.t.Add(t / 3); edges[k] = s;
		}
	}
	var open = new System.Collections.Generic.List<string>(); var non = new System.Collections.Generic.List<string>(); var flip = new System.Collections.Generic.List<string>();
	foreach (var kv in edges) {
		string d = $"{F(pts[kv.Key.Item1])}-{F(pts[kv.Key.Item2])} tris {string.Join(",", kv.Value.t)}";
		if (kv.Value.c == 1) { open.Add(d); } else if (kv.Value.c > 2) { non.Add(d + " x" + kv.Value.c); } else if (kv.Value.f != 1) { flip.Add(d); }
	}
	if (open.Count + non.Count + flip.Count + zero.Count == 0) { continue; }
	sb.AppendLine($"== {pname} material {mp.Material}: {tris.Length / 3} tris; open {open.Count}, non-manifold {non.Count}, flipped {flip.Count}, zero-area {zero.Count}");
	void Dump(string label, System.Collections.Generic.List<string> l) { for (int i = 0; i < l.Count && i < limit; i++) { sb.AppendLine($"  {label} {l[i]}"); } }
	Dump("open", open); Dump("non-manifold", non); Dump("flipped", flip);
	int shown = 0;
	foreach (var kv in edges) { if (kv.Value.c > 2 && shown++ < 2) { sb.AppendLine("  triangles on " + F(pts[kv.Key.Item1]) + "-" + F(pts[kv.Key.Item2])); foreach (int t in kv.Value.t) { sb.AppendLine($"    tri {t}: {F(pts[w[tris[t * 3]]])} {F(pts[w[tris[t * 3 + 1]]])} {F(pts[w[tris[t * 3 + 2]]])}"); } } }
	for (int i = 0; i < zero.Count && i < limit; i++) { int t = zero[i] * 3; sb.AppendLine($"  zero-area tri {zero[i]}: {F(pts[w[tris[t]]])} {F(pts[w[tris[t + 1]]])} {F(pts[w[tris[t + 2]]])}"); }
} }
System.IO.File.WriteAllText(@"OUT", sb.ToString());
return "ok";
'''


def main():
    parser = argparse.ArgumentParser(description="Where a graph's mesh fails the manifold check")
    parser.add_argument("graph", help="graph .asset path under Assets/")
    parser.add_argument("--limit", type=int, default=12, help="faults listed per kind per mesh (default 12)")
    args = parser.parse_args()
    out = os.path.join(ROOT, "Temp", "manifold-where.txt")
    code = BODY.replace("LIMIT", str(args.limit)).replace("GRAPH", args.graph.replace("\\", "/")).replace("OUT", out)
    if subprocess.run([sys.executable, "tools/unity.py", "eval", code], cwd=ROOT).returncode != 0:
        sys.exit("the editor didn't take the job")
    print(open(out).read() or "manifold")


main()
