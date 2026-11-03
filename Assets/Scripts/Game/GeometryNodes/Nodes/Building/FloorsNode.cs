using System.Collections.Generic;
using UnityEngine;
using GeometryNodes;

namespace Heliopause.GeometryNodes
{
	/// The town grammar's floors on each footprint curve: per floor a white bullnose slab rim standing proud, a white
	/// spandrel, then a band of glass set in; a roof rim on top. Balconies push the rims out as decks with glass
	/// railings. Outputs the roof height and outline (for roof gardens or the next tier) and a selection of the glass.
	/// Window Width over zero punches windows into white walls instead (the town's style): white piers between
	/// windows of that width, at least Pier Width, under a white Head, the glass set in behind them.
	[GeoNode("Building/Floors")]
	public class FloorsNode : GeoNode
	{
		public static readonly Color White = new(0.97f, 0.97f, 0.96f);
		public static readonly Color Glass = new(0.20f, 0.42f, 0.68f);
		public static readonly Color Railing = new(0.38f, 0.62f, 0.86f);
		public const float RailingHeight = 1.05f;

		/// Floor to floor (m) for every graph's buildings: 4.2 leaves a 2.9 m band of glass between the 0.5 m slab and
		/// the 0.8 m spandrel, a generous room for the 1.8 m astronaut (3.5, Fair Weather's, read as a 7 ft ceiling)
		public const float FloorHeight = 4.2f;
		public const float RailingThickness = 0.05f;

		public override void Define()
		{
			InGeometry("Footprint");
			InInt("Floors", 4);
			InFloat("Base Height");
			InFloat("Floor Height", FloorHeight);
			InFloat("Slab Depth", 0.5f);
			InFloat("Proud", 0.3f);
			InFloat("Spandrel", 0.8f);
			InFloat("Glass Inset", 0.2f);
			InBool("Balconies");
			InFloat("Window Width");
			InFloat("Pier Width", 1.2f);
			InFloat("Head", 0.6f);
			InColor("Slab Color", White);
			InColor("Glass Color", Glass);
			InColor("Railing Color", Railing);
			OutGeometry("Mesh");
			Out("Glass", ValueKind.Bool);
			Out("Top", ValueKind.Float);
			OutGeometry("Roof");
		}

		public override void Run(NodeContext ctx)
		{
			int floors = Mathf.Clamp(ctx.Int("Floors"), 0, 200);
			float y0 = ctx.Float("Base Height");
			float h = Mathf.Max(0.5f, ctx.Float("Floor Height"));
			float slab = Mathf.Clamp(ctx.Float("Slab Depth"), 0.05f, h * 0.5f);
			float proud = Mathf.Max(0, ctx.Float("Proud"));
			float spandrel = Mathf.Clamp(ctx.Float("Spandrel"), 0, h - slab - 0.1f);
			float inset = ctx.Float("Glass Inset");
			bool balconies = ctx.Bool("Balconies");
			Color white = ctx.Color("Slab Color");
			Color glass = ctx.Color("Glass Color");
			Color railing = ctx.Color("Railing Color");
			float windowWidth = ctx.Float("Window Width");
			float pierWidth = Mathf.Max(0.2f, ctx.Float("Pier Width"));
			float head = Mathf.Clamp(ctx.Float("Head"), 0, h - slab - spandrel - 0.5f);
			if (balconies)
			{
				proud += 1.1f;
				spandrel = 0;
			}

			PrismWriter w = new PrismWriter();
			CurveData roofCurves = new CurveData();
			float top = y0 + floors * h + slab;
			foreach (List<Vector2> poly in BuildingOps.Outlines(ctx.GeometryRead("Footprint")))
			{
				List<Vector2> wall = BuildingOps.Inset(poly, 0.05f);
				List<Vector2> inner = BuildingOps.Inset(poly, inset);
				// The railing stands on the deck's top, in from the rim's rounded edge (PrismWriter.Rim's soft step)
				// (a millimetre in, so the railing is a closed solid of its own and shares no edge with the rim beneath)
				List<Vector2> deck = BuildingOps.Inset(poly, -proud + Mathf.Min(proud, 0.2f) + 0.001f);
				List<Vector2> deckInner = BuildingOps.Inset(deck, RailingThickness);
				for (int f = 0; f < floors; f++)
				{
					float y = y0 + f * h;
					w.Rim(poly, y, slab, proud, white);
					if (spandrel > 0)
					{
						w.Prism(wall, y + slab, y + slab + spandrel, white);
						// The sill where the glass steps in from the spandrel; left open, it showed the inside
						if (Mathf.Abs(inset - 0.05f) > 1e-3f)
						{
							w.Ring(wall, inner, y + slab + spandrel, inset > 0.05f, white);
						}
					}

					if (balconies)
					{
						// A glass panel with two faces and a top, so it reads from the deck as well as from outside
						w.Walls(deck, y + slab, y + slab + RailingHeight, true, railing, true);
						w.Walls(deckInner, y + slab, y + slab + RailingHeight, false, railing, true);
						w.Ring(deck, deckInner, y + slab + RailingHeight, true, railing, true);
						w.Ring(deck, deckInner, y + slab, false, railing, true);
					}

					w.Prism(inner, y + slab + spandrel, y + h, glass, null, null, true);
					if (windowWidth > 0)
					{
						Windows(w, wall, inner, y + slab + spandrel, y + h - head, y + h, windowWidth, pierWidth, white);
					}
				}

				w.Rim(poly, y0 + floors * h, slab, proud, white);
				Vector3[] roof = new Vector3[poly.Count];
				for (int i = 0; i < roof.Length; i++)
				{
					roof[i] = new Vector3(poly[i].x, top, poly[i].y);
				}
				roofCurves.AddSpline(roof, true);
			}

			string tag = "_glass_" + (Data?.id ?? 0);
			w.CloseHoles();
			ctx.Set("Mesh", new Geometry { Mesh = w.Finish(tag) });
			ctx.Set("Glass", MeshOps.AttributeField(tag, ValueKind.Bool));
			ctx.Set("Top", top);
			ctx.Set("Roof", new Geometry { Curves = roofCurves });
		}

		/// White wall round the glass band leaving windows: a head from top down to head, and piers between windows
		/// of the given width, the bays shared out evenly round the outline; each pier a block from the wall's face back
		/// to the glass, its sides the windows' reveals
		private static void Windows(PrismWriter w, List<Vector2> wall, List<Vector2> inner, float sill, float headFoot, float top, float window, float pier, Color white)
		{
			// Solids that overlap the glass band and the spandrel by a few centimetres rather than meet them edge to edge: the head a
			// closed ring wall, each pier a closed block
			List<Vector2> behind = BuildingOps.Inset(inner, 0.03f);
			if (top > headFoot + 1e-3f)
			{
				w.Walls(wall, headFoot, top, true, white);
				w.Walls(behind, headFoot, top, false, white);
				w.Ring(wall, behind, headFoot, false, white);
				w.Ring(wall, behind, top, true, white);
			}

			int n = wall.Count;
			float[] lengths = new float[n];
			float total = 0f;
			for (int k = 0; k < n; k++)
			{
				total += lengths[k] = (wall[(k + 1) % n] - wall[k]).magnitude;
			}
			int bays = Mathf.Max(1, Mathf.FloorToInt(total / (window + pier)));
			float bay = total / bays;
			float pierLength = bay - window;
			if (pierLength < 0.1f)
			{
				return;
			}
			for (int i = 0; i < bays; i++)
			{
				float s0 = i * bay;
				List<Vector2> block = new List<Vector2>();
				Along(wall, behind, lengths, s0, out Vector2 o0, out Vector2 b0, out int k0);
				Along(wall, behind, lengths, s0 + pierLength, out Vector2 o1, out Vector2 b1, out int k1);
				block.Add(o0);
				// The outline's corners inside the pier (the pier never runs past the outline's start: s0 + pier < total)
				for (int k = k0 + 1; k <= k1; k++)
				{
					block.Add(wall[k % n]);
				}

				block.Add(o1);
				block.Add(b1);
				for (int k = k1; k > k0; k--)
				{
					block.Add(behind[k % n]);
				}

				block.Add(b0);
				// A pier that starts or ends within a few centimetres of a corner would carry a sliver edge: drop the near repeats
				List<Vector2> clean = new List<Vector2>(block.Count);
				foreach (Vector2 point in block)
				{
					if (clean.Count == 0 || (point - clean[clean.Count - 1]).sqrMagnitude > 4e-4f)
					{
						clean.Add(point);
					}
				}

				if (clean.Count > 1 && (clean[0] - clean[clean.Count - 1]).sqrMagnitude <= 4e-4f)
				{
					clean.RemoveAt(clean.Count - 1);
				}

				if (clean.Count < 3)
				{
					continue;
				}

				block = clean;
				if (BuildingOps.SignedArea(block) < 0)
				{
					block.Reverse();
				}

				// From a little into the spandrel to a little into the head
				w.Prism(block, sill - 0.05f, headFoot + 0.05f, white, white, white);
			}
		}

		private static Vector3 P(Vector2 p, float y) => new(p.x, y, p.y);

		/// The point at arc length s round the wall outline, the matching point on the inner one, and the edge it's on
		private static void Along(List<Vector2> wall, List<Vector2> inner, float[] lengths, float s, out Vector2 outer, out Vector2 back, out int edge)
		{
			int n = wall.Count;
			for (int k = 0; k < n; k++)
			{
				if (s <= lengths[k] || k == n - 1)
				{
					float t = lengths[k] > 1e-6f ? Mathf.Clamp01(s / lengths[k]) : 0;
					outer = Vector2.Lerp(wall[k], wall[(k + 1) % n], t);
					back = Vector2.Lerp(inner[k], inner[(k + 1) % n], t);
					edge = k;
					return;
				}

				s -= lengths[k];
			}

			outer = wall[0];
			back = inner[0];
			edge = 0;
		}
	}
}
