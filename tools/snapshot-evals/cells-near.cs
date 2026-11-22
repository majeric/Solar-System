string path = Layout.CellPackBaker.PathFor("Humble Abode");
using (Layout.CellPack.Reader reader = new Layout.CellPack.Reader(path, Layout.LayoutSurfaces.For("Humble Abode")))
{
	System.Text.StringBuilder t = new System.Text.StringBuilder();
	System.Collections.Generic.List<int> ring = new System.Collections.Generic.List<int> { 14786 };
	System.Collections.Generic.HashSet<int> seen = new System.Collections.Generic.HashSet<int> { 14786 };
	for (int d = 0; d < 4; d++)
	{
		System.Collections.Generic.List<int> next = new System.Collections.Generic.List<int>();
		foreach (int c in ring)
		{
			Layout.CellPlan p = reader.Read(c);
			string sp = "";
			foreach (var s in p.specials) { sp += s.kind + " "; }
			t.AppendLine(d + " " + c + " " + p.use + "/" + p.cover + " s" + p.settlement + " r" + p.ring + " usable " + p.usable.ToString("F2") + " plots " + p.plots.Count + " paths " + p.paths.Count + " pieces " + p.pieces.Count + " spots " + p.spots.Count + " " + sp + (p.station ? "STATION" : ""));
			foreach (int n in p.neighbours) { if (n >= 0 && seen.Add(n)) { next.Add(n); } }
		}
		ring = next;
	}
	return t.ToString();
}
