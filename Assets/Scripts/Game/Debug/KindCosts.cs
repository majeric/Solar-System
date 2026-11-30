using System.Collections.Generic;
using System.Text;
using UnityEngine;

/// What each kind of thing costs to draw as the view stands, written to Snapshots/kind-costs-NAME.txt: the tiles' kinds
/// and the woods' models with each level's triangles and how many of each are drawn (Layout.LayoutTiles.Costs,
/// LayoutWoods.Costs), then the scene's own renderers in view, grouped by what made them. For judging whether a kind's
/// far level saves anything (docs/frame-rate-governor-plan.md, the models' levels of detail). Called from an eval in play
public static class KindCosts
{
	public static string Write(string name)
	{
		StringBuilder sb = new StringBuilder();
#if UNITY_EDITOR
		sb.AppendLine($"FRAME\ttriangles {UnityEditor.UnityStats.triangles}\tdraws {UnityEditor.UnityStats.drawCalls}\tbatches {UnityEditor.UnityStats.batches}\tset passes {UnityEditor.UnityStats.setPassCalls}\tshadow casters {UnityEditor.UnityStats.shadowCasters}");
#endif
		sb.AppendLine($"LEVELS\t{(Layout.LayoutTiles.NearModelsOnly ? "near models only" : "as built")}\tdetail scale {Layout.DetailGovernor.Scale:F2}");
		sb.AppendLine("TILES\tname\theight\treach\tmiddle\tfar\tcull\tfar from\ttiles\tnear tris\tnear drawn\tmiddle tris\tmiddle drawn\tfar tris\tfar drawn\twhole tris\twhole drawn");
		Layout.LayoutTiles.Costs(sb);
		sb.AppendLine("WOODS\tname\theight\tkind\tnear tris\tfar tris\tnear listed\tfar listed, casting\tfar listed");
		foreach (Layout.LayoutWoods woods in Object.FindObjectsByType<Layout.LayoutWoods>(FindObjectsSortMode.None))
		{
			woods.Costs(sb);
		}
		sb.AppendLine("RENDERERS\tgroup\tin view\ttriangles\tcasting shadows");
		Dictionary<string, (int count, long triangles, int casting)> groups = new Dictionary<string, (int, long, int)>();
		foreach (MeshRenderer renderer in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
		{
			MeshFilter filter = renderer.isVisible ? renderer.GetComponent<MeshFilter>() : null;
			if (!filter || !filter.sharedMesh)
			{
				continue;
			}
			long triangles = 0;
			for (int s = 0; s < filter.sharedMesh.subMeshCount; s++)
			{
				triangles += filter.sharedMesh.GetIndexCount(s) / 3;
			}
			string key = Group(renderer.transform);
			groups.TryGetValue(key, out (int count, long triangles, int casting) had);
			groups[key] = (had.count + 1, had.triangles + triangles, had.casting + (renderer.shadowCastingMode != UnityEngine.Rendering.ShadowCastingMode.Off ? 1 : 0));
		}
		List<KeyValuePair<string, (int count, long triangles, int casting)>> sorted = new List<KeyValuePair<string, (int count, long triangles, int casting)>>(groups);
		sorted.Sort((a, b) => b.Value.triangles.CompareTo(a.Value.triangles));
		foreach (KeyValuePair<string, (int count, long triangles, int casting)> group in sorted)
		{
			sb.AppendLine($"{group.Key}\t{group.Value.count}\t{group.Value.triangles}\t{group.Value.casting}");
		}
		System.IO.Directory.CreateDirectory("Snapshots");
		string path = $"Snapshots/kind-costs-{name}.txt";
		System.IO.File.WriteAllText(path, sb.ToString());
		return path;
	}

	/// A renderer's place by its three outermost names from the scene's root, with a cell's or a thing's number taken off,
	/// so that every cell's ground reads as one group
	private static string Group(Transform at)
	{
		List<string> names = new List<string>();
		for (Transform t = at; t; t = t.parent)
		{
			names.Add(t.name.TrimEnd('0', '1', '2', '3', '4', '5', '6', '7', '8', '9', ' ', '-'));
		}
		names.Reverse();
		return string.Join(" > ", names.GetRange(0, Mathf.Min(3, names.Count)));
	}
}
