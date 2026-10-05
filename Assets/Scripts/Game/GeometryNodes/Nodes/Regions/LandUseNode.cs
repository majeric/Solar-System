using System.Collections.Generic;
using UnityEngine;
using GeometryNodes;

namespace Heliopause.GeometryNodes
{
	/// Tags regions with land uses by growth through neighbours, the way a settlement spreads: the first use (a
	/// city) starts at the region nearest Centre and claims its share of the regions one neighbour at a time; each
	/// next use (suburb, farmland...) starts on the edge of everything claimed so far and grows through its own
	/// neighbours; the last takes the rest. Each step claims the neighbour nearest Centre, give or take Roughness
	/// (0 gives even rings, 1 ragged ones), so each use comes out as one patch wrapped round the ones before, never
	/// scattered cells (only the last, the leftovers, can be in pieces). Regions are neighbours when their
	/// outlines come within Neighbour Distance (so cells with paths between them still count). Writes the face
	/// attribute "use" (the use's place in Uses) and, with Colour on, each use's colour.
	[GeoNode("Region/Land Use")]
	public class LandUseNode : GeoNode
	{
		/// The colours of the usual uses; any other gets a grey
		public static readonly Dictionary<string, Color> Colours = new(System.StringComparer.OrdinalIgnoreCase)
		{
			["City"] = new Color(0.86f, 0.86f, 0.84f),
			["Suburb"] = new Color(0.62f, 0.74f, 0.48f),
			["Farmland"] = new Color(0.80f, 0.70f, 0.38f),
			["Forest"] = new Color(0.22f, 0.42f, 0.20f),
			["Meadow"] = new Color(0.50f, 0.66f, 0.32f),
			["Park"] = new Color(0.40f, 0.62f, 0.30f),
			["Water"] = new Color(0.25f, 0.50f, 0.66f),
		};

		public const string UseAttribute = "use";

		public override void Define()
		{
			SettingToggle("Colour", true);
			InGeometry("Regions");
			InString("Uses", "City, Suburb, Farmland, Forest");
			InString("Shares", "0.15, 0.3, 0.3, 0.25");
			InVector("Centre");
			InFloat("Roughness", 0.5f);
			InFloat("Neighbour Distance", 0.5f);
			InInt("Seed");
			OutGeometry("Regions");
		}

		public override void Run(NodeContext ctx)
		{
			var g = ctx.Geometry("Regions");
			var mesh = g.Mesh;
			if (mesh == null || mesh.FaceCount == 0)
			{
				ctx.Set("Regions", g);
				return;
			}

			var uses = new List<string>();
			foreach (var u in ctx.String("Uses").Split(','))
			{
				if (u.Trim().Length > 0)
				{
					uses.Add(u.Trim());
				}
			}
			if (uses.Count == 0)
			{
				uses.Add("Use");
			}
			var shares = new List<float>();
			foreach (var s in ctx.String("Shares").Split(','))
			{
				shares.Add(float.TryParse(s.Trim(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var v) ? Mathf.Max(0, v) : 0);
			}

			var polys = new List<Vector2>[mesh.FaceCount];
			for (var f = 0; f < polys.Length; f++)
			{
				polys[f] = RegionOps.FacePolygon(mesh, f);
			}
			var use = Grow(polys, uses.Count, shares, ctx.Vector("Centre"), ctx.Float("Roughness"), Mathf.Max(0, ctx.Float("Neighbour Distance")), ctx.Int("Seed"),
				ctx.CheckBudget);

			mesh.FaceAttrs.Set(UseAttribute, use);
			if (ctx.SettingBool("Colour"))
			{
				var colours = new Color[use.Length];
				for (var f = 0; f < use.Length; f++)
				{
					colours[f] = Colours.TryGetValue(uses[use[f]], out var c) ? c : new Color(0.6f, 0.6f, 0.6f);
				}
				mesh.FaceAttrs.Set("color", colours);
			}

			ctx.Set("Regions", g);
		}

		/// Each polygon's use (0 to count - 1), grown as the node describes
		public static int[] Grow(List<Vector2>[] polys, int count, IList<float> shares, Vector3 centre, float roughness, float reach, int seed, System.Action check = null)
		{
			var n = polys.Length;
			var use = new int[n];
			for (var f = 0; f < n; f++)
			{
				use[f] = -1;
			}
			var neighbours = Neighbours(polys, reach, check);
			var centres = new Vector2[n];
			var spread = 0f;
			for (var f = 0; f < n; f++)
			{
				centres[f] = LloydRelaxNode.Centroid(polys[f]);
				spread += Mathf.Sqrt(Mathf.Abs(RegionOps.SignedArea(polys[f])));
			}

			// The random part of the order, in units of a typical cell's width
			spread = spread / n * Mathf.Max(0, roughness) * 2;
			var c = new Vector2(centre.x, centre.z);
			var score = new float[n];
			for (var f = 0; f < n; f++)
			{
				score[f] = (centres[f] - c).magnitude + spread * GeoRandom.Value(f, seed, 0x51);
			}

			var total = 0f;
			for (var u = 0; u < count; u++)
			{
				total += u < shares.Count ? shares[u] : 0;
			}
			var edge = new HashSet<int>();   // unclaimed regions touching anything claimed
			var claimed = 0;
			for (var u = 0; u < count; u++)
			{
				check?.Invoke();
				var last = u == count - 1;
				var want = last ? n - claimed : Mathf.RoundToInt((u < shares.Count ? shares[u] : 0) / Mathf.Max(total, 1e-6f) * n);
				// A use grows through its own neighbours, so it stays one patch: it starts on the edge of what's
				// claimed (the first use, or one hemmed in, starts at the best unclaimed region anywhere)
				var own = new HashSet<int>();
				for (var k = 0; k < want && claimed < n; k++)
				{
					var best = Lowest(own.Count > 0 ? own : edge, score);
					if (best < 0)
					{
						best = Lowest(edge, score);
					}
					if (best < 0)
					{
						for (var f = 0; f < n; f++)
						{
							if (use[f] < 0 && (best < 0 || score[f] < score[best]))
							{
								best = f;
							}
						}
					}

					use[best] = u;
					claimed++;
					own.Remove(best);
					edge.Remove(best);
					foreach (var m in neighbours[best])
					{
						if (use[m] >= 0)
						{
							continue;
						}
						own.Add(m);
						edge.Add(m);
					}
				}
			}

			return use;
		}

		/// The region of the set with the lowest score (ties to the lower index), or -1 for an empty set
		private static int Lowest(HashSet<int> set, float[] score)
		{
			var best = -1;
			foreach (var f in set)
			{
				if (best < 0 || score[f] < score[best] || score[f] == score[best] && f < best)
				{
					best = f;
				}
			}
			return best;
		}

		/// Which polygons touch: their outlines come within reach of each other (a shared edge, or a path's width)
		public static List<int>[] Neighbours(List<Vector2>[] polys, float reach, System.Action check = null)
		{
			var n = polys.Length;
			var lists = new List<int>[n];
			var min = new Vector2[n];
			var max = new Vector2[n];
			for (var f = 0; f < n; f++)
			{
				lists[f] = new List<int>();
				min[f] = new Vector2(float.MaxValue, float.MaxValue);
				max[f] = new Vector2(float.MinValue, float.MinValue);
				foreach (var p in polys[f])
				{
					min[f] = Vector2.Min(min[f], p);
					max[f] = Vector2.Max(max[f], p);
				}
			}

			var r = reach + 1e-3f;
			for (var i = 0; i < n; i++)
			{
				if (i % 64 == 0)
				{
					check?.Invoke();
				}
				for (var j = i + 1; j < n; j++)
				{
					if (min[i].x > max[j].x + r || min[j].x > max[i].x + r || min[i].y > max[j].y + r || min[j].y > max[i].y + r)
					{
						continue;
					}
					if (!Touch(polys[i], polys[j], r))
					{
						continue;
					}
					lists[i].Add(j);
					lists[j].Add(i);
				}
			}

			return lists;
		}

		/// Whether two outlines run within r of each other along more than a point: some edge of one has both a
		/// point near the other and length alongside it (corner-to-corner touches don't make neighbours)
		private static bool Touch(List<Vector2> a, List<Vector2> b, float r)
		{
			var near = 0f;
			for (int i = 0, j = a.Count - 1; i < a.Count; j = i++)
			{
				var p = a[j];
				var q = a[i];
				var length = (q - p).magnitude;
				if (length < 1e-6f)
				{
					continue;
				}
				// Sample the edge; the run of samples near b approximates the length shared
				const int samples = 8;
				var hits = 0;
				for (var s = 0; s <= samples; s++)
				{
					var x = Vector2.Lerp(p, q, s / (float)samples);
					if (Distance(x, b) <= r)
					{
						hits++;
					}
				}

				if (hits >= 2)
				{
					near += length * (hits - 1) / samples;
				}
				if (near > r)
				{
					return true;
				}
			}

			return false;
		}

		private static float Distance(Vector2 x, List<Vector2> poly)
		{
			var best = float.MaxValue;
			for (int i = 0, j = poly.Count - 1; i < poly.Count; j = i++)
			{
				best = Mathf.Min(best, RegionOps.SegmentDistanceSq(x, poly[j], poly[i]));
			}
			return Mathf.Sqrt(best);
		}
	}
}
