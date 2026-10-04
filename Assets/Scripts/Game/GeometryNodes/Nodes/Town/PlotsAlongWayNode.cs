using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using GeometryNodes;

namespace Heliopause.GeometryNodes
{
	/// Plots set back from a way, as Humble Abode's settlements fill their lanes (SettlementLayout.FillAlong): walking
	/// each curve on one side or both, from a random 2-12 m in, a Length x Depth plot Setback beyond the way's edge,
	/// its front facing the way; after each plot a random Gap. A plot is refused, and the walk moves on 5 m, where the
	/// ground rises more than Max Rise across it (with a metre round it), where it overlaps a plot already placed, or
	/// where any of the ways (these and Keep Clear's) comes within its half width and 1.5 m of it; a way's width is
	/// its own where it carries one (a way network's, WayNode.WidthAttribute), else Width. A plot that meets another
	/// way first steps back from its own, a metre at a time up to Push Back. Plots come out as
	/// regions (plan faces with a "region" id, for For Each Region) at the ground's height at their centres, and as
	/// Centres: points facing the way, for Instance on Points. With Area connected (faces in plan), plots must lie
	/// wholly inside it (a town's bounds, a settlement's own ground). Layer Mask limits which scene colliders count as
	/// the ground (the terrain's layer, so trees and buildings don't read as rising ground).
	[GeoNode("Town/Plots Along Way")]
	public class PlotsAlongWayNode : GeoNode
	{
		public override void Define()
		{
			Setting("Sides", "Both", "Both", "Left", "Right");
			InGeometry("Curve");
			InGeometry("Ground");
			InGeometry("Keep Clear");
			InGeometry("Area");
			InFloat("Width", 4.5f);
			InFloat("Setback", 3);
			InFloat("Length", 10);
			InFloat("Depth", 8);
			InFloat("Gap Min", 2);
			InFloat("Gap Max", 6);
			InFloat("Max Rise", 4.5f);
			InFloat("Push Back", 0);
			InInt("Seed");
			InInt("Layer Mask", -1);
			OutGeometry("Plots");
			OutGeometry("Centres");
		}

		private struct Plot
		{
			public Vector2 Centre, Front, Half;
		}

		public override void Run(NodeContext ctx)
		{
			var sides = ctx.Setting("Sides") switch { "Left" => new[] { 1f }, "Right" => new[] { -1f }, _ => new[] { 1f, -1f } };
			var halfWidth = Mathf.Max(0, ctx.Float("Width") / 2);
			var setback = ctx.Float("Setback");
			var half = new Vector2(Mathf.Max(0.5f, ctx.Float("Length")) / 2, Mathf.Max(0.5f, ctx.Float("Depth")) / 2);
			var gapMin = ctx.Float("Gap Min");
			var gapMax = Mathf.Max(gapMin, ctx.Float("Gap Max"));
			var maxRise = ctx.Float("Max Rise");
			var pushBack = Mathf.Max(0, ctx.Float("Push Back"));
			var seed = ctx.Int("Seed");
			var ground = new WayNode.GroundSampler(ctx);
			// Each way at its own width (a way network's, WayNode.WidthAttribute), else Width: plots set back from its
			// edge, and keep clear of every way, these and Keep Clear's
			var lines = Lines(ctx.GeometryRead("Curve").Curves, halfWidth * 2, out var ownWidths);
			var clear = new List<List<Vector3>>(lines);
			var reaches = ownWidths.Select(w => w / 2).ToList();
			clear.AddRange(Lines(ctx.GeometryRead("Keep Clear").Curves, halfWidth * 2, out var widths));
			reaches.AddRange(widths.Select(w => w / 2));
			var area = new List<List<Vector2>>();
			var areaMesh = ctx.GeometryRead("Area").Mesh;
			for (var f = 0; areaMesh != null && f < areaMesh.FaceCount; f++)
			{
				var poly = new List<Vector2>();
				for (var i = 0; i < areaMesh.FaceSize[f]; i++) poly.Add(Plan(areaMesh.Positions[areaMesh.Corner(f, i)]));
				area.Add(poly);
			}

			var plots = new List<Plot>();
			var heights = new List<float>();
			var draw = 0;
			for (var l = 0; l < lines.Count; l++)
			{
				var line = lines[l];
				var lineHalf = ownWidths[l] / 2;
				var length = 0f;
				for (var k = 0; k + 1 < line.Count; k++) length += Plan(line[k + 1] - line[k]).magnitude;
				foreach (var side in sides)
				{
					var s = GeoRandom.Range(draw++, seed, 2, 12);
					while (s < length)
					{
						ctx.CheckBudget();
						var mid = s + half.x;
						if (mid > length - 2) break;
						At(line, mid, out var point, out var tangent);
						var normal = new Vector2(-tangent.y, tangent.x) * side;
						// Stepped back a metre at a time, up to Push Back, until it clears the other ways
						var plot = new Plot { Front = -normal, Half = half };
						var y = 0f;
						var fits = false;
						for (var back = 0f; back <= pushBack && !fits; back += 1)
						{
							plot.Centre = Plan(point) + normal * (lineHalf + setback + back + half.y);
							fits = Inside(plot, area) && Fits(plot, plots, clear, reaches, maxRise, ground, point.y, out y);
						}

						if (fits)
						{
							plots.Add(plot);
							heights.Add(y);
							s += half.x * 2 + GeoRandom.Range(draw++, seed, gapMin, gapMax);
						}
						else
						{
							s += 5;
						}
					}
				}
			}

			var mesh = new MeshData();
			var centres = new PointCloud();
			var rotations = new Vector3[plots.Count];
			var ids = new int[plots.Count];
			for (var i = 0; i < plots.Count; i++)
			{
				var p = plots[i];
				var corners = Corners(p);
				var face = new int[4];
				// Turned to look up if it came out facing down
				for (var c = 0; c < 4; c++) face[c] = mesh.AddPoint(new Vector3(corners[3 - c].x, heights[i], corners[3 - c].y));
				mesh.AddFace(face);
				if (mesh.FaceNormal(mesh.FaceCount - 1).y < 0) mesh.Flip(mesh.FaceCount - 1);
				ids[i] = i;
				centres.Add(new Vector3(p.Centre.x, heights[i], p.Centre.y));
				rotations[i] = new Vector3(0, Mathf.Atan2(p.Front.x, p.Front.y) * Mathf.Rad2Deg, 0);
			}

			mesh.FaceAttrs.Set(RegionOps.RegionAttribute, ids);
			centres.Attrs.Set("rotation", rotations);
			ctx.Set("Plots", new Geometry { Mesh = mesh });
			ctx.Set("Centres", new Geometry { Points = centres });
		}

		/// On gentle ground, clear of the other plots and of every way; y is the ground at the plot's centre
		private static bool Fits(Plot plot, List<Plot> placed, List<List<Vector3>> ways, List<float> halfWidths, float maxRise, WayNode.GroundSampler ground, float fallback,
			out float y)
		{
			y = ground.Height(plot.Centre, fallback);
			var side = new Vector2(plot.Front.y, -plot.Front.x);
			var low = float.MaxValue;
			var high = float.MinValue;
			for (var i = -2; i <= 2; i++)
			{
				for (var j = -2; j <= 2; j++)
				{
					var q = plot.Centre + side * ((plot.Half.x + 1) * i / 2f) + plot.Front * ((plot.Half.y + 1) * j / 2f);
					var h = ground.Height(q, fallback);
					low = Mathf.Min(low, h);
					high = Mathf.Max(high, h);
				}
			}

			if (high - low > maxRise) return false;
			foreach (var other in placed)
			{
				if (Overlap(plot, other)) return false;
			}

			for (var w = 0; w < ways.Count; w++)
			{
				var way = ways[w];
				var reach = halfWidths[w] + 1.5f;
				for (var k = 0; k + 1 < way.Count; k++)
				{
					var a = Plan(way[k]);
					var ab = Plan(way[k + 1]) - a;
					var n = Mathf.Max(1, Mathf.CeilToInt(ab.magnitude / 1.5f));
					for (var m = 0; m <= n; m++)
					{
						var d = a + ab * (m / (float)n) - plot.Centre;
						if (Mathf.Abs(Vector2.Dot(d, side)) < plot.Half.x + reach && Mathf.Abs(Vector2.Dot(d, plot.Front)) < plot.Half.y + reach) return false;
					}
				}
			}

			return true;
		}

		/// Every corner inside one of the area's faces (true when there is no area)
		private static bool Inside(Plot plot, List<List<Vector2>> area)
		{
			if (area.Count == 0) return true;
			foreach (var corner in Corners(plot))
			{
				var inside = false;
				foreach (var poly in area) inside |= RegionOps.Contains(poly, corner);
				if (!inside) return false;
			}

			return true;
		}

		private static Vector2[] Corners(Plot p)
		{
			var side = new Vector2(p.Front.y, -p.Front.x);
			return new[]
			{
				p.Centre + side * p.Half.x + p.Front * p.Half.y, p.Centre - side * p.Half.x + p.Front * p.Half.y,
				p.Centre - side * p.Half.x - p.Front * p.Half.y, p.Centre + side * p.Half.x - p.Front * p.Half.y,
			};
		}

		/// Two rectangles overlap unless one of their four axes separates them
		private static bool Overlap(Plot a, Plot b)
		{
			var ca = Corners(a);
			var cb = Corners(b);
			foreach (var axis in new[] { a.Front, new Vector2(a.Front.y, -a.Front.x), b.Front, new Vector2(b.Front.y, -b.Front.x) })
			{
				float minA = float.MaxValue, maxA = float.MinValue, minB = float.MaxValue, maxB = float.MinValue;
				foreach (var c in ca)
				{
					minA = Mathf.Min(minA, Vector2.Dot(c, axis));
					maxA = Mathf.Max(maxA, Vector2.Dot(c, axis));
				}

				foreach (var c in cb)
				{
					minB = Mathf.Min(minB, Vector2.Dot(c, axis));
					maxB = Mathf.Max(maxB, Vector2.Dot(c, axis));
				}

				if (maxA <= minB + 1e-4f || maxB <= minA + 1e-4f) return false;
			}

			return true;
		}

		private static Vector2 Plan(Vector3 v) => new(v.x, v.z);

		/// The curves as polylines (a cyclic one closed), and each one's width (WayNode.Widths: its own, else fallback)
		private static List<List<Vector3>> Lines(CurveData c, float fallback, out List<float> widths)
		{
			var list = new List<List<Vector3>>();
			widths = new List<float>();
			var given = WayNode.Widths(c, fallback);
			for (var s = 0; c != null && s < c.SplineCount; s++)
			{
				var line = new List<Vector3>();
				for (var i = 0; i < c.SplineSize[s]; i++) line.Add(c.Point(s, i));
				if (c.Cyclic[s] && line.Count > 2) line.Add(line[0]);
				if (line.Count > 1)
				{
					list.Add(line);
					widths.Add(given[s]);
				}
			}

			return list;
		}

		/// The point and plan direction a distance along a polyline
		private static void At(List<Vector3> line, float distance, out Vector3 point, out Vector2 tangent)
		{
			for (var k = 0; k + 1 < line.Count; k++)
			{
				var segment = Plan(line[k + 1] - line[k]).magnitude;
				if (distance <= segment || k == line.Count - 2)
				{
					tangent = Plan(line[k + 1] - line[k]) / Mathf.Max(1e-4f, segment);
					point = Vector3.Lerp(line[k], line[k + 1], Mathf.Clamp01(distance / Mathf.Max(1e-4f, segment)));
					return;
				}

				distance -= segment;
			}

			point = line[0];
			tangent = Vector2.right;
		}
	}
}
