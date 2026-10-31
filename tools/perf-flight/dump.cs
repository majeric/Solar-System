UnityEditor.EditorApplication.CallbackFunction f = null;
f = () => {
	UnityEditor.EditorApplication.update -= f;
	var sb = new System.Text.StringBuilder();
	var bin = new System.IO.BinaryWriter(System.IO.File.Create("Temp/budget-dump.bin"));
	try
	{
		var roots = new System.Collections.Generic.List<(string, UnityEngine.Transform)>();
		var e = UnityEngine.Object.FindFirstObjectByType<Layout.LayoutEdges>();
		var r = UnityEngine.Object.FindFirstObjectByType<Layout.LayoutRivers>();
		if (e) roots.Add(("edges", e.transform));
		if (r) roots.Add(("rivers", r.transform));
		foreach (var gen in UnityEngine.Object.FindObjectsByType<CelestialBodyGenerator>(UnityEngine.FindObjectsSortMode.None))
		{
			var cellsHolder = gen.transform.Find("Cells");
			if (cellsHolder) roots.Add(("ground", cellsHolder));
		}
		foreach (var (who, root) in roots)
		{
			foreach (UnityEngine.Transform cell in root)
			{
				if (!cell.name.StartsWith("Cell ")) continue;
				var filters = cell.GetComponentsInChildren<UnityEngine.MeshFilter>(true);
				var lines = new System.Collections.Generic.List<string>();
				foreach (var mf in filters)
				{
					var m = mf.sharedMesh;
					if (!m) continue;
					string path = mf.name;
					for (var t = mf.transform.parent; t && t != cell; t = t.parent) path = t.name + "/" + path;
					ulong h = 1469598103934665603UL;
					void Add(int x) { unchecked { h = (h ^ (uint)x) * 1099511628211UL; } }
					void AddF(float x) { Add(System.BitConverter.SingleToInt32Bits(x)); }
					foreach (var c in m.colors) { AddF(c.r); AddF(c.g); AddF(c.b); AddF(c.a); }
					foreach (var u in m.uv2) { AddF(u.x); AddF(u.y); }
					int[] tris = m.triangles;
					foreach (var i in tris) Add(i);
					long at = bin.BaseStream.Position;
					foreach (var v in m.vertices) { bin.Write(v.x); bin.Write(v.y); bin.Write(v.z); }
					var ns = m.normals;
					bin.Write(ns.Length);
					foreach (var v in ns) { bin.Write(v.x); bin.Write(v.y); bin.Write(v.z); }
					lines.Add(who + "	" + cell.name + "	" + path + "	" + m.vertexCount + "	" + (tris.Length / 3) + "	" + h.ToString("x16") + "	" + at);
				}
				lines.Sort(System.StringComparer.Ordinal);
				foreach (var l in lines) sb.Append(l + "\n");
			}
		}
	}
	catch (System.Exception ex) { sb.Append("error " + ex); }
	bin.Dispose();
	System.IO.File.WriteAllText("Temp/budget-dump.tsv", sb.ToString());
};
UnityEditor.EditorApplication.update += f;
UnityEditor.EditorApplication.QueuePlayerLoopUpdate();
return "queued";
