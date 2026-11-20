using System.Collections.Generic;
using System.Text.Json.Nodes;
using UnityEngine;

/// A model's ground parts (Majeric, 2026-11-19: "There needs to be a solution in the model definition where the model is
/// fed the ground coordinates or something such that it can adjust to the ground position"; his decision the same day:
/// ground parts fitted on placing). The body of a building stays one baked mesh; what must meet the ground is marked in
/// the model's own graph by a label, and whoever places the model moves just those vertices to the ground it finds:
///   "Rooted: name" on a node: what it and the nodes feeding it make stands on the ground as whole pieces (a bush, a
///     planter, a post, a bench). Each piece moves up or down as one, by the ground's height under its own middle.
///   "Draped: name": what they make lies on the ground (paving, an apron, a path). Each vertex moves by the ground's
///     height under itself.
/// The bake carries the marks to the mesh in its third UV channel: x and y the anchor (the point of the ground the
/// vertex hangs from, in the model's frame, x and z), z the mode (0 none, 1 rooted, 2 draped). A marked vertex's new
/// height is its own plus the ground's height at its anchor less the ground's height where the model stands; an
/// unmarked one never moves. Nothing here knows any ground: the Model Review fits them to its sample terrain
/// (ModelReviewTerrain.Fit), and the world's placing is still to do (to-do models-know-ground-and-plot)
public static class Ada3DGroundMarks
{
	public const string RootedLabel = "Rooted:", DrapedLabel = "Draped:";
	public const int RootedMode = GroundFit.RootedMode, DrapedMode = GroundFit.DrapedMode;
	/// The mesh's UV channel the marks are kept in
	public const int Channel = GroundFit.Channel;

	/// The mode of each node at the top of the graph that makes a ground part: the nodes labelled as one and every node
	/// feeding them. Empty for a graph with no marks
	public static Dictionary<string, int> Marked(string assetJson)
	{
		Dictionary<string, int> modes = new Dictionary<string, int>();
		if (JsonNode.Parse(assetJson)?["settings"]?["graph"] is not JsonObject graph || graph["nodes"] is not JsonArray nodes)
		{
			return modes;
		}

		Dictionary<string, List<string>> feeding = new Dictionary<string, List<string>>();
		foreach (JsonNode link in graph["links"] as JsonArray ?? new JsonArray())
		{
			string to = (string)link?["to"]?["node"], from = (string)link?["from"]?["node"];
			if (to == null || from == null)
			{
				continue;
			}

			if (!feeding.TryGetValue(to, out List<string> sources))
			{
				feeding[to] = sources = new List<string>();
			}

			sources.Add(from);
		}

		foreach (JsonNode node in nodes)
		{
			string label = ((string)node?["label"] ?? "").TrimStart(), id = (string)node?["id"];
			int mode = label.StartsWith(RootedLabel) ? RootedMode : label.StartsWith(DrapedLabel) ? DrapedMode : 0;
			if (mode == 0 || id == null)
			{
				continue;
			}

			Stack<string> open = new Stack<string>();
			open.Push(id);
			while (open.Count > 0)
			{
				string at = open.Pop();
				if (modes.ContainsKey(at))
				{
					continue;
				}

				modes[at] = mode;
				if (feeding.TryGetValue(at, out List<string> sources))
				{
					foreach (string source in sources)
					{
						open.Push(source);
					}
				}
			}
		}

		return modes;
	}

	/// Gives every rooted vertex its piece's anchor: the middle, in plan, of the piece it belongs to. A piece is what one
	/// node made that hangs together or overlaps in plan (a bush's blobs, a planter and its plant), so two bushes made
	/// by one node each keep their own. pieces names the node that made each rooted vertex, null for the rest. Returns
	/// how many vertices carry a mark
	public static int Anchor(List<Vector3> positions, List<Vector4> ground, List<string> pieces, List<List<int>> submeshes)
	{
		int marked = 0;
		int[] parent = new int[positions.Count];
		Dictionary<(string, Vector3Int), int> welded = new Dictionary<(string, Vector3Int), int>();
		for (int i = 0; i < parent.Length; i++)
		{
			parent[i] = i;
			if (ground[i].z > 0)
			{
				marked++;
			}

			if (pieces[i] == null)
			{
				continue;
			}

			// (every face has vertices of its own: those at one place, made by one node, are one)
			Vector3 p = positions[i] * 1000f;
			(string, Vector3Int) key = (pieces[i], new Vector3Int(Mathf.RoundToInt(p.x), Mathf.RoundToInt(p.y), Mathf.RoundToInt(p.z)));
			if (welded.TryGetValue(key, out int first))
			{
				parent[i] = first;
			}
			else
			{
				welded[key] = i;
			}
		}

		int Find(int i)
		{
			while (parent[i] != i)
			{
				parent[i] = parent[parent[i]];
				i = parent[i];
			}

			return i;
		}

		// A triangle's corners are one shell, and so, through the places they share, are the faces that meet
		foreach (List<int> triangles in submeshes)
		{
			for (int t = 0; t + 2 < triangles.Count; t += 3)
			{
				if (pieces[triangles[t]] != null)
				{
					parent[Find(triangles[t + 1])] = Find(triangles[t]);
					parent[Find(triangles[t + 2])] = Find(triangles[t]);
				}
			}
		}

		Dictionary<int, (string Piece, Rect Plan)> shells = new Dictionary<int, (string, Rect)>();
		for (int i = 0; i < parent.Length; i++)
		{
			if (pieces[i] == null)
			{
				continue;
			}

			int root = Find(i);
			Vector2 at = new Vector2(positions[i].x, positions[i].z);
			shells[root] = shells.TryGetValue(root, out (string Piece, Rect Plan) shell)
				? (shell.Piece, Rect.MinMaxRect(Mathf.Min(shell.Plan.xMin, at.x), Mathf.Min(shell.Plan.yMin, at.y), Mathf.Max(shell.Plan.xMax, at.x), Mathf.Max(shell.Plan.yMax, at.y)))
				: (pieces[i], new Rect(at, Vector2.zero));
		}

		// Shells of one node that overlap in plan are one piece
		List<int> roots = new List<int>(shells.Keys);
		bool merged = true;
		while (merged)
		{
			merged = false;
			for (int a = 0; a < roots.Count && !merged; a++)
			{
				for (int b = a + 1; b < roots.Count && !merged; b++)
				{
					(string Piece, Rect Plan) one = shells[roots[a]], other = shells[roots[b]];
					if (one.Piece != other.Piece || !Grown(one.Plan).Overlaps(Grown(other.Plan)))
					{
						continue;
					}

					shells[roots[a]] = (one.Piece, Rect.MinMaxRect(Mathf.Min(one.Plan.xMin, other.Plan.xMin), Mathf.Min(one.Plan.yMin, other.Plan.yMin),
						Mathf.Max(one.Plan.xMax, other.Plan.xMax), Mathf.Max(one.Plan.yMax, other.Plan.yMax)));
					parent[roots[b]] = roots[a];
					shells.Remove(roots[b]);
					roots.RemoveAt(b);
					merged = true;
				}
			}
		}

		for (int i = 0; i < parent.Length; i++)
		{
			if (pieces[i] != null)
			{
				Vector2 middle = shells[Find(i)].Plan.center;
				ground[i] = new Vector4(middle.x, middle.y, RootedMode, 0);
			}
		}

		return marked;
	}

	private static Rect Grown(Rect plan) => Rect.MinMaxRect(plan.xMin - 0.05f, plan.yMin - 0.05f, plan.xMax + 0.05f, plan.yMax + 0.05f);
}
