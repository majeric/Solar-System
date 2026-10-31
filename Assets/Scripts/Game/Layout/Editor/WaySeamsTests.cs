using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace Layout
{
	/// Where ways meet, the pieces join exactly (Majeric, 2026-10-29: "Intersections must flawlessly seam with their
	/// paths"): every junction patch's outline holds the very end of each lane or town way that meets it (no gap, no
	/// overlap), no two ways meet without a patch between them, every bridge, ford and level crossing starts and stops
	/// where its way does, and a crossing's ends are flush with the way's top. Asked of the pieces LayoutEdges lays out
	/// (LayoutEdges.Prepare), so it checks what is built. Needs the cell plans made
	public class WaySeamsTests
	{
		/// How far apart two points that should be one may lie (m)
		private const float Joint = 0.005f;

		private class End
		{
			public string what;
			public int cell;
			public Vector3 left, right;
			public Vector3 Middle => (left + right) / 2;
		}

		private static List<End> ends;
		private static List<(string what, int cell, Vector3 hub, List<Vector3> outline)> patches;
		private static List<(string what, int cell, Vector3 first, Vector3 last)> crossings;

		private static void Load()
		{
			if (ends != null)
			{
				return;
			}
			string pack = CellPackBaker.PathFor("Humble Abode");
			if (!System.IO.File.Exists(pack))
			{
				Assert.Ignore("the cell plans aren't made");
			}
			ends = new List<End>();
			patches = new List<(string, int, Vector3, List<Vector3>)>();
			crossings = new List<(string, int, Vector3, Vector3)>();
			using CellPack.Reader reader = new CellPack.Reader(pack);
			for (int c = 0; c < reader.Count; c++)
			{
				LayoutEdges.Prepared prepared = LayoutEdges.Prepare(reader, c);
				float radius = prepared.plan.seed.magnitude;
				List<Vector3> d = prepared.directions;
				List<(string what, EdgeKind kind, int from, int count, float length)> pieces = prepared.pieces;
				for (int p = 0; p < pieces.Count; p++)
				{
					(string what, EdgeKind kind, int from, int n, float _) = pieces[p];
					if (kind != EdgeKind.Lane)
					{
						continue;
					}
					List<int> lines = new List<int> { from };
					while (p + 1 < pieces.Count && pieces[p + 1].what == "")
					{
						lines.Add(pieces[++p].from);
					}
					if (what.StartsWith("Verge"))
					{
						continue;
					}
					if (lines.Count == 1)
					{
						List<Vector3> outline = new List<Vector3>();
						for (int i = 1; i < n; i++)
						{
							outline.Add(d[from + i] * radius);
						}
						patches.Add((what, c, d[from] * radius, outline));
						continue;
					}
					int last = lines[lines.Count - 1];
					ends.Add(new End { what = what, cell = c, left = d[from] * radius, right = d[last] * radius });
					ends.Add(new End { what = what, cell = c, left = d[from + n - 1] * radius, right = d[last + n - 1] * radius });
				}
				foreach ((string what, LaneCrossing _, int from, int count, float _, float _) in prepared.crossings)
				{
					crossings.Add((what, c, d[from] * radius, d[from + count - 1] * radius));
				}
			}
		}

		private static bool Same(Vector3 a, Vector3 b) => (a - b).sqrMagnitude <= Joint * Joint;

		/// The patches reaching into another's, by their place in patches (none, with close junctions merged)
		private static HashSet<int> crowded;

		private static HashSet<int> Crowded(out List<string> examples)
		{
			examples = new List<string>();
			HashSet<int> found = new HashSet<int>();
			Dictionary<Vector3Int, List<int>> byPlace = new Dictionary<Vector3Int, List<int>>();
			for (int i = 0; i < patches.Count; i++)
			{
				Vector3Int key = Vector3Int.FloorToInt(patches[i].hub / 30);
				if (!byPlace.TryGetValue(key, out List<int> list))
				{
					byPlace[key] = list = new List<int>();
				}
				list.Add(i);
			}
			for (int i = 0; i < patches.Count; i++)
			{
				(string what, int cell, Vector3 hub, List<Vector3> outline) = patches[i];
				Vector3Int key = Vector3Int.FloorToInt(hub / 30);
				for (int x = -1; x <= 1; x++)
				{
					for (int y = -1; y <= 1; y++)
					{
						for (int z = -1; z <= 1; z++)
						{
							if (!byPlace.TryGetValue(key + new Vector3Int(x, y, z), out List<int> list))
							{
								continue;
							}
							foreach (int j in list)
							{
								// (the same patch in another cell's plan shares its node)
								if (Same(patches[j].hub, hub))
								{
									continue;
								}
								foreach (Vector3 p in outline)
								{
									if (Inside(patches[j].hub, patches[j].outline, p) && FromOutline(patches[j].outline, p) > Joint)
									{
										found.Add(i);
										found.Add(j);
										examples.Add($"{what} (cell {cell}) reaches into {patches[j].what} (cell {patches[j].cell})");
										break;
									}
								}
							}
						}
					}
				}
			}
			return found;
		}

		/// Each junction patch holds, as two neighbouring corners of its outline, the end of every way whose end lies on or
		/// in it: the way stops exactly where the patch starts, neither short of it (a gap) nor into it (an overlap)
		[Test]
		public void JunctionPatchesHoldTheirWaysEnds()
		{
			Load();
			Dictionary<Vector3Int, List<End>> near = Index(ends);
			crowded ??= Crowded(out List<string> _);
			int seams = 0, skipped = 0;
			List<string> failures = new List<string>();
			for (int i = 0; i < patches.Count; i++)
			{
				(string what, int cell, Vector3 hub, List<Vector3> outline) = patches[i];
				if (crowded.Contains(i))
				{
					skipped++;
					continue;
				}
				foreach (End end in Around(near, hub))
				{
					bool left = outline.Exists(p => Same(p, end.left));
					bool right = outline.Exists(p => Same(p, end.right));
					if (left && right)
					{
						seams++;
						continue;
					}
					// An end not at this patch lies well outside it; one touching or inside it is a bad seam
					float gap = Mathf.Min(FromOutline(outline, end.left), FromOutline(outline, end.right));
					if (gap < 0.5f || Inside(hub, outline, end.Middle))
					{
						failures.Add($"{what} (cell {cell}) and {end.what} (cell {end.cell}): {gap * 1000:F0} mm off");
					}
				}
			}
			Debug.Log($"Way seams: {patches.Count:N0} junction patches, {seams:N0} way ends meeting them exactly, {failures.Count} bad, {skipped} crowded left out");
			Assert.Greater(seams, 1000, "too few junctions to tell");
			Assert.IsEmpty(failures, $"{failures.Count} bad junction seams, e.g. " + string.Join("; ", failures.GetRange(0, Mathf.Min(8, failures.Count))));
		}

		/// No two ways meet without a patch: two ends that touch either are one and the same line across (ways running
		/// straight on) or both meet a patch
		[Test]
		public void NoWaysMeetWithoutAPatch()
		{
			Load();
			Dictionary<Vector3Int, List<End>> near = Index(ends);
			HashSet<End> patched = new HashSet<End>();
			foreach ((string _, int _, Vector3 hub, List<Vector3> outline) in patches)
			{
				foreach (End end in Around(near, hub))
				{
					if (outline.Exists(p => Same(p, end.left)) && outline.Exists(p => Same(p, end.right)))
					{
						patched.Add(end);
					}
				}
			}
			List<string> failures = new List<string>();
			foreach (End end in ends)
			{
				if (patched.Contains(end))
				{
					continue;
				}
				foreach (End other in Around(near, end.Middle))
				{
					if (other == end || patched.Contains(other) || other.what == end.what && other.cell == end.cell)
					{
						continue;
					}
					bool same = Same(end.left, other.left) && Same(end.right, other.right) || Same(end.left, other.right) && Same(end.right, other.left);
					bool touching = Mathf.Min(Mathf.Min((end.left - other.left).magnitude, (end.left - other.right).magnitude),
						Mathf.Min((end.right - other.left).magnitude, (end.right - other.right).magnitude)) < 0.5f;
					if (!same && touching)
					{
						failures.Add($"{end.what} (cell {end.cell}) meets {other.what} (cell {other.cell}) with no patch, {(end.left - other.left).magnitude:F4} {(end.right - other.right).magnitude:F4} / {(end.left - other.right).magnitude:F4} {(end.right - other.left).magnitude:F4} m apart");
					}
				}
			}
			Assert.IsEmpty(failures, $"{failures.Count} unpatched meetings, e.g. " + string.Join("; ", failures.GetRange(0, Mathf.Min(8, failures.Count))));
		}

		/// No two junction patches overlap: junctions closer together than the way between them needs are merged into one
		/// when the lanes are laid (Junctions.Merge, WorldLanes.Merged)
		[Test]
		public void PatchesDoNotOverlap()
		{
			Load();
			crowded = Crowded(out List<string> examples);
			Assert.IsEmpty(crowded, $"{crowded.Count} of {patches.Count} patches overlap a neighbour, e.g. " +
				string.Join("; ", examples.GetRange(0, Mathf.Min(6, examples.Count))));
		}

		/// Every bridge, ford and level crossing starts and stops on the middle of a way's end, or of a junction patch's
		/// edge where the crossing reaches it: no gap or overlap along the way
		[Test]
		public void CrossingsStartWhereTheirWaysStop()
		{
			Load();
			Dictionary<Vector3Int, List<End>> near = Index(ends);
			int joints = 0;
			List<string> failures = new List<string>();
			foreach ((string what, int cell, Vector3 first, Vector3 last) in crossings)
			{
				foreach (Vector3 at in new[] { first, last })
				{
					bool met = false;
					float nearest = float.MaxValue;
					foreach (End end in Around(near, at))
					{
						met |= Same(end.Middle, at);
						nearest = Mathf.Min(nearest, Mathf.Min((end.Middle - at).magnitude, Mathf.Min((end.left - at).magnitude, (end.right - at).magnitude)));
					}
					// (or another crossing's end, where two follow on)
					foreach ((string other, int otherCell, Vector3 otherFirst, Vector3 otherLast) in crossings)
					{
						if ((other != what || otherCell != cell) && ((otherFirst - at).sqrMagnitude < 100 || (otherLast - at).sqrMagnitude < 100))
						{
							met |= Same(otherFirst, at) || Same(otherLast, at);
							nearest = Mathf.Min(nearest, Mathf.Min((otherFirst - at).magnitude, (otherLast - at).magnitude));
						}
					}
					foreach ((string _, int _, Vector3 hub, List<Vector3> outline) in patches)
					{
						if (met || (hub - at).sqrMagnitude > 30 * 30)
						{
							continue;
						}
						nearest = Mathf.Min(nearest, FromOutline(outline, at));
						for (int k = 0; k < outline.Count && !met; k++)
						{
							met = Same((outline[k] + outline[(k + 1) % outline.Count]) / 2, at);
						}
					}
					if (met)
					{
						joints++;
					}
					else if (nearest < 1)
					{
						// Something within a metre but not met exactly: a gap or an overlap (nothing near: the way ends there)
						failures.Add($"{what} (cell {cell}): {nearest * 1000:F0} mm from the nearest way");
					}
				}
			}
			Debug.Log($"Way seams: {crossings.Count:N0} crossings, {joints:N0} ends meeting their ways exactly");
			Assert.IsEmpty(failures, $"{failures.Count} crossing ends meet no way, e.g. " + string.Join("; ", failures.GetRange(0, Mathf.Min(8, failures.Count))));
		}

		/// A crossing's ends are flush with the top of the ways they join: a bridge's deck top, and a level crossing's
		/// panels' tops, at the way's own height there, whatever the ground and the track do between
		[Test]
		public void CrossingEndsAreFlushWithTheWay()
		{
			float[] surface = { 6100.37f, 6100.61f, 6098.2f, 6097.9f, 6100.05f, 6100.44f };
			foreach (bool bridge in new[] { true, false })
			{
				foreach (float level in new[] { float.NaN, 6099.4f, 6101.2f })
				{
					float[] deck = LayoutEdges.CrossingProfile(bridge, surface, 1, 4, 12, level);
					float top = bridge ? 0 : LayoutEdges.PanelHeight;
					Assert.AreEqual(surface[1], deck[0] + top, 0.001f, $"{(bridge ? "bridge" : "level crossing")} start, track {level}");
					Assert.AreEqual(surface[4], deck[3] + top, 0.001f, $"{(bridge ? "bridge" : "level crossing")} end, track {level}");
				}
			}
		}

		private static Dictionary<Vector3Int, List<End>> Index(List<End> all)
		{
			Dictionary<Vector3Int, List<End>> index = new Dictionary<Vector3Int, List<End>>();
			foreach (End end in all)
			{
				Vector3Int key = Vector3Int.FloorToInt(end.Middle / 10);
				if (!index.TryGetValue(key, out List<End> list))
				{
					index[key] = list = new List<End>();
				}
				list.Add(end);
			}
			return index;
		}

		/// The ends within about 10 m of a point
		private static IEnumerable<End> Around(Dictionary<Vector3Int, List<End>> index, Vector3 at)
		{
			Vector3Int key = Vector3Int.FloorToInt(at / 10);
			for (int x = -1; x <= 1; x++)
			{
				for (int y = -1; y <= 1; y++)
				{
					for (int z = -1; z <= 1; z++)
					{
						if (index.TryGetValue(key + new Vector3Int(x, y, z), out List<End> list))
						{
							foreach (End end in list)
							{
								yield return end;
							}
						}
					}
				}
			}
		}

		private static float FromOutline(List<Vector3> outline, Vector3 p)
		{
			float nearest = float.MaxValue;
			for (int k = 0; k < outline.Count; k++)
			{
				Vector3 a = outline[k], ab = outline[(k + 1) % outline.Count] - a;
				float t = Mathf.Clamp01(Vector3.Dot(p - a, ab) / Mathf.Max(1e-9f, ab.sqrMagnitude));
				nearest = Mathf.Min(nearest, (a + ab * t - p).magnitude);
			}
			return nearest;
		}

		/// Whether a point lies in a patch's fan (in the plane touching the planet at its hub)
		private static bool Inside(Vector3 hub, List<Vector3> outline, Vector3 p)
		{
			Vector3 up = hub.normalized;
			for (int k = 0; k < outline.Count; k++)
			{
				Vector3 a = outline[k] - hub, b = outline[(k + 1) % outline.Count] - hub, q = p - hub;
				float ab = Vector3.Dot(Vector3.Cross(a, b), up);
				if (Mathf.Abs(ab) < 1e-6f)
				{
					continue;
				}
				float s = Vector3.Dot(Vector3.Cross(a, q), up) / ab;
				float t = Vector3.Dot(Vector3.Cross(q, b), up) / ab;
				if (s > 0.01f && t > 0.01f && s + t < 0.99f)
				{
					return true;
				}
			}
			return false;
		}
	}
}
