try {
System.Text.StringBuilder t = new System.Text.StringBuilder();
string path = Layout.CellPackBaker.PathFor("Humble Abode");
using (Layout.CellPack.Reader reader = new Layout.CellPack.Reader(path, Layout.LayoutSurfaces.For("Humble Abode")))
{
	int[] cells = { 14786, 14642, 14930, 15019, 14875, 14697 };
	foreach (int c in cells)
	{
		Layout.CellPlan p = reader.Read(c);
		t.Append(c + " " + p.use + " province '" + Heliopause.GeometryNodes.Provinces.Of(p.region, p.seed.normalized) + "' base " + p.features.Count);
		Layout.EnergyGardens.Gather(p); t.Append(" energy " + p.features.Count);
		Layout.FarmPlanner.Gather(p, reader); t.Append(" farm " + p.features.Count);
		Layout.Heroes.Gather(p); t.Append(" hero " + p.features.Count + " (plots " + p.plots.Count + ")");
		Layout.TownPlanner.Gather(p); t.Append(" town " + p.features.Count);
		Layout.AncientSites.Gather(p); t.Append(" ancient " + p.features.Count);
		Layout.WildPlanting.Gather(p, reader); t.AppendLine(" wild " + p.features.Count);
	}
}
return t.ToString();
} catch (System.Exception e) { return e.ToString(); }
