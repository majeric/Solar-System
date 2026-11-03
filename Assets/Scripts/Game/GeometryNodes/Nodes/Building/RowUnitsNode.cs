using System.Collections.Generic;
using UnityEngine;
using GeometryNodes;

namespace Heliopause.GeometryNodes
{
	/// A terrace row's plan (TownGrammar.TerraceRow): Footprint's curved band, Width across x, Depth deep, bowing Sag
	/// towards the front (+z), cut across into Units equal houses. Units: one plan face per house (regions for For
	/// Each Region), each with "region" (its index) and "floors", drawn between Floors Min and Max from the Seed.
	/// Fins: the white fins standing at the joins, Fin Proud past the band front and back, as tall as the house to
	/// their right plus Fin Above (the grammar's), from Base Height. Outline: the whole band, for the foundation.
	[GeoNode("Building/Row Units")]
	public class RowUnitsNode : GeoNode
	{
		public override void Define()
		{
			InFloat("Width", 30);
			InFloat("Depth", 10);
			InFloat("Sag", 2.5f);
			InInt("Units", 5);
			InInt("Floors Min", 2);
			InInt("Floors Max", 4);
			InInt("Seed");
			InInt("Resolution", 4);
			InFloat("Base Height");
			InFloat("Floor Height", 3.5f);
			InFloat("Fin Above", 0.8f);
			InFloat("Fin Thickness", 0.3f);
			InFloat("Fin Proud", 0.6f);
			InColor("Fin Color", FloorsNode.White);
			OutGeometry("Units");
			OutGeometry("Fins");
			OutGeometry("Outline");
		}

		public override void Run(NodeContext ctx)
		{
			var hx = Mathf.Max(0.5f, ctx.Float("Width") / 2);
			var depth = Mathf.Max(0.5f, ctx.Float("Depth"));
			var sag = ctx.Float("Sag");
			var units = Mathf.Clamp(ctx.Int("Units"), 1, 64);
			var lo = Mathf.Max(1, ctx.Int("Floors Min"));
			var hi = Mathf.Max(lo, ctx.Int("Floors Max"));
			var seed = ctx.Int("Seed");
			var n = Mathf.Clamp(ctx.Int("Resolution"), 1, 32);
			var y0 = ctx.Float("Base Height");
			var floorHeight = ctx.Float("Floor Height");
			var unitWidth = 2 * hx / units;

			// The band's centre line and its normal at x, as BuildingOps.Band draws it, so the units tile the band
			Vector2 Centre(float x)
			{
				var t = x / hx;
				return new Vector2(x, sag * (1 - t * t) - sag / 2);
			}

			Vector2 Normal(float x) => new Vector2(2 * sag * (x / hx) / hx, 1).normalized;

			var plan = new MeshData();
			var regions = new int[units];
			var floors = new int[units];
			for (var u = 0; u < units; u++)
			{
				regions[u] = u;
				floors[u] = Mathf.Min(hi, lo + Mathf.FloorToInt(GeoRandom.Value(u, seed, 11) * (hi - lo + 1)));
				var x0 = -hx + unitWidth * u;
				var front = new List<int>();
				var back = new List<int>();
				for (var k = 0; k <= n; k++)
				{
					// A millimetre in from each join, so neighbouring houses do not share party-wall faces (the fin covers the gap)
					var x = x0 + 0.001f + (unitWidth - 0.002f) * k / n;
					var c = Centre(x);
					var normal = Normal(x);
					front.Add(plan.AddPoint(Vec(c + normal * depth / 2, y0)));
					back.Add(plan.AddPoint(Vec(c - normal * depth / 2, y0)));
				}

				// Front right to left then back left to right runs counter-clockwise from above; reversed, it faces up
				front.Reverse();
				var face = new List<int>(front);
				face.AddRange(back);
				face.Reverse();
				plan.AddFace(face);
			}

			plan.FaceAttrs.Set("region", regions);
			plan.FaceAttrs.Set("floors", floors);

			// The fins at the joins, each as tall as the house to its right
			var w = new PrismWriter();
			var half = Mathf.Max(0.01f, ctx.Float("Fin Thickness") / 2);
			var reach = depth / 2 + Mathf.Max(0, ctx.Float("Fin Proud"));
			var finColour = ctx.Color("Fin Color");
			for (var u = 1; u < units; u++)
			{
				var x = -hx + unitWidth * u;
				var c = Centre(x);
				var normal = Normal(x);
				var along = new Vector2(normal.y, -normal.x);
				var fin = new List<Vector2> { c - along * half - normal * reach, c + along * half - normal * reach, c + along * half + normal * reach, c - along * half + normal * reach };
				if (BuildingOps.SignedArea(fin) < 0)
				{
					fin.Reverse();
				}
				w.Prism(fin, y0, y0 + floors[u] * floorHeight + ctx.Float("Fin Above"), finColour, finColour, finColour);
			}

			var outline = new CurveData();
			var band = BuildingOps.Band(hx, depth, sag, Mathf.Max(2, units * n));
			var ring = new Vector3[band.Count];
			for (var i = 0; i < ring.Length; i++)
			{
				ring[i] = Vec(band[i], y0);
			}
			outline.AddSpline(ring, true);

			ctx.Set("Units", new Geometry { Mesh = plan });
			ctx.Set("Fins", new Geometry { Mesh = w.Finish(null) });
			ctx.Set("Outline", new Geometry { Curves = outline });
		}

		private static Vector3 Vec(Vector2 p, float y) => new(p.x, y, p.y);
	}
}
