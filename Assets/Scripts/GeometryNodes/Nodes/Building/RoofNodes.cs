using System.Collections.Generic;
using UnityEngine;

namespace GeometryNodes
{
	/// The grammar's roofs (TownGrammar.RoofGarden and Terrace) on each roof outline, at the outline's height (Floors'
	/// Roof). Garden: a green tray 0.25 m deep set 0.4 m in, inside its white parapet, with a clipped hedge block in
	/// the middle. Terrace: a green tray 0.3 m deep, a glass railing 1.05 m high on the rim's edge, and Plants every
	/// Spacing round its edge 1.6 m in (points with a size, 1 or 2, for shrubs and small trees).
	[GeoNode("Building/Roof Garden")]
	public class RoofGardenNode : GeoNode
	{
		public static readonly Color Garden = new(0.40f, 0.63f, 0.29f);
		public static readonly Color Hedge = new(0.27f, 0.48f, 0.20f);

		public override void Define()
		{
			Setting("Style", "Garden", "Garden", "Terrace");
			InGeometry("Roof");
			InFloat("Spacing", 4.2f);
			InInt("Seed");
			InColor("Color", FloorsNode.White);
			InColor("Railing Color", FloorsNode.Railing);
			OutGeometry("Mesh");
			OutGeometry("Plants");
			Out("Top", ValueKind.Float);
		}

		public override void Run(NodeContext ctx)
		{
			var terrace = ctx.Setting("Style") == "Terrace";
			var w = new PrismWriter();
			var plants = new RoofOps.Plants(ctx.Int("Seed"));
			var top = float.MinValue;
			foreach (var (poly, z) in RoofOps.Roofs(ctx.GeometryRead("Roof")))
			{
				if (terrace)
				{
					top = Mathf.Max(top, RoofOps.Terrace(w, plants, poly, z, ctx.Color("Color"), ctx.Color("Railing Color"), ctx.Float("Spacing")));
					continue;
				}

				w.Prism(BuildingOps.Inset(poly, 0.4f), z, z + 0.25f, ctx.Color("Color"), Garden);
				top = Mathf.Max(top, z + 0.25f);
				if (poly.Count < 6) continue;
				var centre = RoofOps.Centre(poly);
				var size = Mathf.Max(0.8f, (poly[0] - centre).magnitude * 0.25f);
				var hedge = BuildingOps.RoundedRect(size, size * 0.5f, 0.2f, 1);
				for (var i = 0; i < hedge.Count; i++) hedge[i] += centre;
				w.Prism(hedge, z + 0.25f, z + 1.2f, Hedge, Hedge);
			}

			ctx.Set("Mesh", new Geometry { Mesh = w.Finish(null) });
			ctx.Set("Plants", plants.Geometry());
			ctx.Set("Top", top == float.MinValue ? 0 : top);
		}
	}

	/// The grammar's three tower crowns (TownGrammar.Crown) on each roof outline: Disc, a sweeping cantilevered disc
	/// on a glass drum with a planted terrace on top; Planted, a planted terrace with a ring of posts carrying a
	/// pergola ring; Rings, three turning rings stepping in, their ledges planted, and a slender cyan spire.
	[GeoNode("Building/Crown")]
	public class CrownNode : GeoNode
	{
		public static readonly Color DarkGlass = new(0.13f, 0.27f, 0.45f);
		public static readonly Color Accent = new(0.30f, 0.80f, 0.90f);

		public override void Define()
		{
			Setting("Kind", "Disc", "Disc", "Planted", "Rings");
			InGeometry("Roof");
			InInt("Seed");
			InColor("Color", FloorsNode.White);
			InColor("Glass Color", FloorsNode.Glass);
			InColor("Railing Color", FloorsNode.Railing);
			OutGeometry("Mesh");
			OutGeometry("Plants");
			Out("Top", ValueKind.Float);
		}

		public override void Run(NodeContext ctx)
		{
			var kind = ctx.Setting("Kind");
			var seed = ctx.Int("Seed");
			var tint = ctx.Color("Color");
			var glass = ctx.Color("Glass Color");
			var railing = ctx.Color("Railing Color");
			var w = new PrismWriter();
			var plants = new RoofOps.Plants(seed);
			var top = float.MinValue;
			var index = 0;
			foreach (var (roof, z) in RoofOps.Roofs(ctx.GeometryRead("Roof")))
			{
				var centre = RoofOps.Centre(roof);
				var reach = 0f;
				foreach (var p in roof) reach = Mathf.Max(reach, (p - centre).magnitude);
				switch (kind)
				{
					case "Disc":
					{
						w.Prism(RoofOps.Shape(reach * 0.55f, reach * 0.45f, 2.2f, 20, centre, 0), z, z + 3.2f, glass);
						var turn = GeoRandom.Range(index, seed, -20, 20, 1);
						w.Prism(RoofOps.Shape(reach * 1.08f, reach * 0.9f, 2.4f, 28, centre + new Vector2(0, -0.8f), turn), z + 3.2f, z + 3.7f, tint, tint, tint);
						top = Mathf.Max(top, RoofOps.Terrace(w, plants, RoofOps.Shape(reach * 0.9f, reach * 0.72f, 2.4f, 24, centre, 0), z + 3.7f, tint, railing, 7));
						break;
					}
					case "Planted":
					{
						RoofOps.Terrace(w, plants, roof, z, tint, railing, 3.2f);
						plants.Add(centre, z + 0.3f, 3);
						for (var i = 0; i < 4; i++)
						{
							var turn = i * Mathf.PI / 2 + GeoRandom.Value(index * 4 + i, seed, 2);
							plants.Add(centre + new Vector2(Mathf.Cos(turn), Mathf.Sin(turn)) * reach * 0.4f, z + 0.3f, 3);
						}

						var ring = RoofOps.Shape(reach * 0.55f, reach * 0.55f, 2, 16, centre, 0);
						for (var i = 0; i < ring.Count; i += 4)
						{
							w.Prism(RoofOps.Shape(0.18f, 0.18f, 2, 6, ring[i], 0), z + 0.3f, z + 3.45f, tint);
						}

						w.Prism(BuildingOps.Inset(ring, -0.4f), z + 3.4f, z + 3.75f, tint, tint, tint);
						top = Mathf.Max(top, z + 3.75f);
						break;
					}
					default:
					{
						var r = reach * 0.7f;
						var h = z;
						for (var i = 0; i < 3; i++)
						{
							var ring = RoofOps.Shape(r, r * 0.8f, 2.3f, 20, centre + new Vector2(0, -i * 0.6f), i * 12);
							w.Prism(ring, h, h + 1.4f, i % 2 == 0 ? tint : DarkGlass, tint);
							// The ring the next one steps back from is a planted ledge
							if (i < 2) plants.AlongOutline(BuildingOps.Inset(ring, 0.8f), h + 1.4f, 4.5f, 0.3f);
							h += 1.4f;
							r *= 0.72f;
						}

						var spire = GeoRandom.Range(index, seed, 5, 10, 3);
						RoofOps.Frustum(w, centre, 0.25f, 0.04f, h, h + spire, 6, Accent);
						top = Mathf.Max(top, h + spire);
						break;
					}
				}

				index++;
			}

			ctx.Set("Mesh", new Geometry { Mesh = w.Finish(null) });
			ctx.Set("Plants", plants.Geometry());
			ctx.Set("Top", top == float.MinValue ? 0 : top);
		}
	}

	/// Shared pieces of the roof nodes
	public static class RoofOps
	{
		/// Each outline of a curve geometry with its height (the first point's)
		public static IEnumerable<(List<Vector2> poly, float y)> Roofs(Geometry g)
		{
			var outlines = BuildingOps.Outlines(g);
			var c = g.Curves;
			for (var s = 0; c != null && s < c.SplineCount && s < outlines.Count; s++) yield return (outlines[s], c.Point(s, 0).y);
		}

		public static Vector2 Centre(List<Vector2> poly)
		{
			var centre = Vector2.zero;
			foreach (var p in poly) centre += p;
			return centre / poly.Count;
		}

		/// A superellipse turned by degrees about its centre
		public static List<Vector2> Shape(float hx, float hy, float n, int segments, Vector2 centre, float degrees)
		{
			var poly = BuildingOps.Superellipse(hx, hy, n, segments);
			var cos = Mathf.Cos(degrees * Mathf.Deg2Rad);
			var sin = Mathf.Sin(degrees * Mathf.Deg2Rad);
			for (var i = 0; i < poly.Count; i++) poly[i] = centre + new Vector2(poly[i].x * cos - poly[i].y * sin, poly[i].x * sin + poly[i].y * cos);
			return poly;
		}

		/// A planted terrace: a green tray 0.3 m deep 0.3 m in, a glass railing on the edge (0.05 m thick, faces both
		/// ways, so it reads from the terrace too), plants round it 1.6 m in. Returns the railing's top.
		public static float Terrace(PrismWriter w, Plants plants, List<Vector2> poly, float z, Color tint, Color railing, float spacing)
		{
			w.Prism(BuildingOps.Inset(poly, 0.3f), z, z + 0.3f, tint, RoofGardenNode.Garden);
			var outer = BuildingOps.Inset(poly, -0.1f);
			var inner = BuildingOps.Inset(poly, -0.05f);
			w.Walls(outer, z, z + FloorsNode.RailingHeight, true, railing);
			w.Walls(inner, z, z + FloorsNode.RailingHeight, false, railing);
			w.Ring(outer, inner, z + FloorsNode.RailingHeight, true, railing);
			plants.AlongOutline(BuildingOps.Inset(poly, 1.6f), z + 0.3f, spacing, 0.7f);
			return z + FloorsNode.RailingHeight;
		}

		/// A tapering post of n sides from radius r0 at y0 to r1 at y1, closed at the top
		public static void Frustum(PrismWriter w, Vector2 c, float r0, float r1, float y0, float y1, int n, Color colour)
		{
			var top = new List<Vector3>();
			for (var k = 0; k < n; k++)
			{
				var a0 = 2 * Mathf.PI * k / n;
				var a1 = 2 * Mathf.PI * (k + 1) / n;
				var d0 = new Vector3(Mathf.Cos(a0), 0, Mathf.Sin(a0));
				var d1 = new Vector3(Mathf.Cos(a1), 0, Mathf.Sin(a1));
				var o = new Vector3(c.x, 0, c.y);
				w.Polygon(new[] { o + d0 * r0 + Vector3.up * y0, o + d1 * r0 + Vector3.up * y0, o + d1 * r1 + Vector3.up * y1, o + d0 * r1 + Vector3.up * y1 },
					(d0 + d1) * (y1 - y0) + Vector3.up * (r0 - r1), colour);
				top.Add(o + d0 * r1 + Vector3.up * y1);
			}

			w.Polygon(top, Vector3.up, colour);
		}

		/// Planting spots (the grammar hands these to the ecology): points with a size, 1 small to 3 a tree
		public sealed class Plants
		{
			private readonly PointCloud _points = new();
			private readonly List<float> _sizes = new();
			private readonly int _seed;

			public Plants(int seed) => _seed = seed;

			public void Add(Vector2 p, float y, float size)
			{
				_points.Add(new Vector3(p.x, y, p.y));
				_sizes.Add(size);
			}

			/// Every spacing round an outline, from half a spacing in; bigShare of them size 2, the rest 1
			public void AlongOutline(List<Vector2> poly, float y, float spacing, float bigShare)
			{
				var travelled = spacing * 0.5f;
				for (var k = 0; k < poly.Count; k++)
				{
					var p0 = poly[k];
					var p1 = poly[(k + 1) % poly.Count];
					var length = (p1 - p0).magnitude;
					while (travelled < length)
					{
						Add(Vector2.Lerp(p0, p1, travelled / length), y, GeoRandom.Value(_points.Count, _seed, 7) < bigShare ? 2 : 1);
						travelled += spacing;
					}

					travelled -= length;
				}
			}

			public Geometry Geometry()
			{
				_points.Attrs.Set("size", _sizes.ToArray());
				var up = new Vector3[_points.Count];
				for (var i = 0; i < up.Length; i++) up[i] = Vector3.up;
				_points.Attrs.Set("normal", up);
				return new Geometry { Points = _points };
			}
		}
	}
}
