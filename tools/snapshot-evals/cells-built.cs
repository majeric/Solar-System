try {
System.Text.StringBuilder t = new System.Text.StringBuilder();
UnityEngine.GameObject ha = UnityEngine.GameObject.Find("Humble Abode");
Layout.LayoutEdges edges = ha.GetComponentInChildren<Layout.LayoutEdges>();
Layout.CellLoader loader = ha.GetComponentInChildren<Layout.CellLoader>();
System.Reflection.BindingFlags bf = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public;
System.Collections.IDictionary built = (System.Collections.IDictionary)typeof(Layout.LayoutEdges).GetField("built", bf).GetValue(edges);
t.AppendLine("camera cell " + loader.CameraCell + " height " + loader.Height + " built cells " + built.Count + " waiting " + edges.Waiting + " building " + edges.Building);
int[] cells = { 14786, 14642, 14930, 15019, 14875, 14697, 14553, 14731 };
foreach (int c in cells)
{
	t.Append(c + ": reached " + loader.Reached(c) + " dist " + loader.Distance(c).ToString("F0") + " leastRange " + loader.LeastRange(c).ToString("F1") + " leastHeight " + loader.LeastHeight(c).ToString("F2") + " guaranteed " + loader.Guaranteed(c) + " asked " + loader.Asked(Layout.FrameBudget.Builder.Edges, c) + " failed " + loader.Failed(Layout.FrameBudget.Builder.Edges, c));
	if (built.Contains(c))
	{
		object s = built[c];
		System.Type st = s.GetType();
		System.Collections.IList entries = (System.Collections.IList)st.GetField("entries").GetValue(s);
		System.Collections.IList standing = (System.Collections.IList)st.GetField("standing").GetValue(s);
		Layout.CellPlan plan = (Layout.CellPlan)st.GetField("plan").GetValue(s);
		t.Append(" | entries " + (entries == null ? -1 : entries.Count) + " cursor " + st.GetField("cursor").GetValue(s) + " standing " + standing.Count + " opened " + st.GetField("opened").GetValue(s) + " hidden " + st.GetField("hidden").GetValue(s) + " features " + (plan == null ? -1 : plan.features.Count));
	}
	else { t.Append(" | NOT in built"); }
	t.AppendLine();
}
return t.ToString();
} catch (System.Exception e) { return e.ToString(); }
