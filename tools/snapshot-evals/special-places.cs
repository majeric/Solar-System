try {
string dir = "Assets/Generated/Layout/Humble Abode ";
Layout.WorldCells cells = Layout.WorldCells.FromBytes(System.IO.File.ReadAllBytes(dir + "Cells.bytes"));
Layout.WorldShore shore = Layout.WorldShore.FromBytes(System.IO.File.ReadAllBytes(dir + "Shore.bytes"));
Layout.WorldSpecialPlaces places = Layout.WorldSpecialPlaces.FromBytes(System.IO.File.ReadAllBytes(dir + "Special Places.bytes"));
System.Text.StringBuilder t = new System.Text.StringBuilder();
foreach (Layout.SpecialPlace p in places.Places)
{
	if (p.kind != Layout.SpecialKind.HarbourLight && p.kind != Layout.SpecialKind.Lighthouse) { continue; }
	int sea = 0;
	for (int k = 0; k < cells.CornerCount(p.cell); k++) { Layout.CellKind n = shore.Kinds[cells.Neighbour(p.cell, k)]; sea += n == Layout.CellKind.Sea || n == Layout.CellKind.DeepSea ? 1 : 0; }
	t.AppendLine(p.kind + " cell " + p.cell + " settlement " + p.settlement + " " + shore.Kinds[p.cell] + " sea neighbours " + sea);
}
return t.ToString();
} catch (System.Exception e) { return e.ToString(); }
