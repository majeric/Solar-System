try {
string body = "Humble Abode";
Layout.LayoutSettings settings = Layout.LayoutSettingsAssets.For(body);
Layout.WorldCells cells = Layout.WorldCellsBaker.Load(body);
Layout.WorldShore shore = Layout.WorldShoreBaker.Load(body);
Layout.WorldSettlements settlements = Layout.WorldSettlementsBaker.Load(body);
Layout.WorldRoutes routes = Layout.WorldRoutesBaker.Load(body);
Layout.WorldHeights heights = Layout.WorldHeightsBaker.Load(body);
System.Func<int, bool> sound = c => Layout.AncientSites.Sound(heights.HeightAt, cells.Surface, cells.Seeds[c], shore.Settings.SeaLevel);
Layout.WorldSpecialPlaces now = Layout.WorldSpecialPlaces.Find(cells, shore, Layout.WorldRiversBaker.Load(body), Layout.WorldRegionsBaker.Load(body), settlements, routes, Layout.WorldLandUseBaker.Load(body), Layout.WorldCoverBaker.Load(body), settings.specialPlaces, sound);
Layout.WorldSpecialPlaces was = Layout.WorldSpecialPlacesBaker.Load(body);
System.Text.StringBuilder t = new System.Text.StringBuilder();
t.AppendLine("was " + Layout.WorldSpecialPlacesBaker.Summary(was));
t.AppendLine("now " + Layout.WorldSpecialPlacesBaker.Summary(now));
int same = 0;
for (int i = 0; i < now.Places.Length && i < was.Places.Length; i++)
{
	Layout.SpecialPlace a = was.Places[i], b = now.Places[i];
	if (a.kind == b.kind && a.cell == b.cell) { same++; continue; }
	t.AppendLine((b.settlement >= 0 ? settlements.Places[b.settlement].kind + " " + b.settlement : "landmark") + ": " + a.kind + " cell " + a.cell + " -> " + b.kind + " cell " + b.cell + " (" + shore.Kinds[b.cell] + (routes.IsStation(b.cell) ? ", STATION" : "") + ")");
}
t.AppendLine("unchanged " + same);
return t.ToString();
} catch (System.Exception e) { return e.ToString(); }
