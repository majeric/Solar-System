using System.Collections.Generic;
using UnityEngine;

namespace GeometryNodes
{
	/// Cuts each region into lots the way town parcels are cut: across its long axis (of its oriented bounding
	/// box) near the middle, again and again, until a lot's long side is at most Min Size or Max Depth is reached.
	/// Convex regions cut exactly; concave ones are approximated. New faces get fresh "region" ids, "parent" (the
	/// region they came from) and the parent's other face attributes.
	[GeoNode("Region/Split Lots")]
	public class SplitLotsNode : GeoNode
	{
		public override void Define()
		{
			InGeometry("Regions");
			InFloat("Min Size", 6);
			InInt("Max Depth", 4);
			InInt("Seed");
			InFloat("Jitter", 0.3f);
			InFloat("Gap");
			OutGeometry("Regions");
		}

		public override void Run(NodeContext ctx)
		{
			var src = ctx.GeometryRead("Regions").Mesh;
			var m = new MeshData();
			var parents = new List<int>();
			if (src != null && src.FaceCount > 0)
			{
				var split = new Splitter
				{
					MinSize = Mathf.Max(1e-3f, ctx.Float("Min Size")),
					// Keys double per level, so deeper than this would overflow them (and nobody needs 2^24 lots)
					MaxDepth = Mathf.Clamp(ctx.Int("Max Depth"), 0, 24),
					Seed = ctx.Int("Seed"),
					Jitter = Mathf.Clamp01(ctx.Float("Jitter")),
					Gap = Mathf.Max(0, ctx.Float("Gap")),
				};
				var ids = RegionOps.RegionIds(src);
				var lots = new List<List<Vector2>>();
				for (var f = 0; f < src.FaceCount; f++)
				{
					lots.Clear();
					split.Split(RegionOps.FacePolygon(src, f), 0, 1, ids[f], lots);
					var y = src.FaceCentre(f).y;
					foreach (var lot in lots)
					{
						var t = RegionOps.AddFace(m, lot, y);
						MeshOps.CopyFaceAttrs(src, f, m, t);
						parents.Add(ids[f]);
					}
				}
			}

			var region = new int[m.FaceCount];
			for (var i = 0; i < region.Length; i++)
			{
				region[i] = i;
			}
			m.FaceAttrs.Set(RegionOps.RegionAttribute, region);
			m.FaceAttrs.Set("parent", parents.ToArray());
			ctx.Set("Regions", new Geometry { Mesh = m });
		}

		private sealed class Splitter
		{
			public float MinSize;
			public int MaxDepth;
			public int Seed;
			public float Jitter;
			public float Gap;

			/// key numbers the piece within its region (root 1, children 2k and 2k + 1) so the cuts are hashed
			public void Split(List<Vector2> poly, int depth, int key, int parent, List<List<Vector2>> lots)
			{
				RegionOps.LongAxis(poly, out var axis, out var lo, out var hi, out _);
				var length = hi - lo;
				if (depth >= MaxDepth || length <= MinSize || length <= Gap + 1e-3f)
				{
					lots.Add(poly);
					return;
				}

				var t = 0.5f + (GeoRandom.Value(unchecked((int)GeoRandom.Hash(parent, key)), Seed) - 0.5f) * Jitter;
				var cut = lo + length * t;
				var a = RegionOps.Clean(RegionOps.Clip(poly, axis, cut - Gap * 0.5f));
				var b = RegionOps.Clean(RegionOps.Clip(poly, -axis, -(cut + Gap * 0.5f)));
				if (a.Count < 3 || b.Count < 3)
				{
					lots.Add(poly);
					return;
				}

				Split(a, depth + 1, key * 2, parent, lots);
				Split(b, depth + 1, key * 2 + 1, parent, lots);
			}
		}
	}
}
