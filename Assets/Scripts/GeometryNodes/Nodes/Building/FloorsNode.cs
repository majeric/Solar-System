using UnityEngine;

namespace GeometryNodes
{
	/// The town grammar's floors on each footprint curve: per floor a white bullnose slab rim standing proud, a white
	/// spandrel, then a band of glass set in; a roof rim on top. Balconies push the rims out as decks with glass
	/// railings. Outputs the roof height and outline (for roof gardens or the next tier) and a selection of the glass.
	[GeoNode("Building/Floors")]
	public class FloorsNode : GeoNode
	{
		public static readonly Color White = new(0.97f, 0.97f, 0.96f);
		public static readonly Color Glass = new(0.20f, 0.42f, 0.68f);
		public static readonly Color Railing = new(0.38f, 0.62f, 0.86f);
		public const float RailingHeight = 1.05f;
		public const float RailingThickness = 0.05f;

		public override void Define()
		{
			InGeometry("Footprint");
			InInt("Floors", 4);
			InFloat("Base Height");
			InFloat("Floor Height", 3.5f);
			InFloat("Slab Depth", 0.5f);
			InFloat("Proud", 0.3f);
			InFloat("Spandrel", 0.8f);
			InFloat("Glass Inset", 0.2f);
			InBool("Balconies");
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
			var floors = Mathf.Clamp(ctx.Int("Floors"), 0, 200);
			var y0 = ctx.Float("Base Height");
			var h = Mathf.Max(0.5f, ctx.Float("Floor Height"));
			var slab = Mathf.Clamp(ctx.Float("Slab Depth"), 0.05f, h * 0.5f);
			var proud = Mathf.Max(0, ctx.Float("Proud"));
			var spandrel = Mathf.Clamp(ctx.Float("Spandrel"), 0, h - slab - 0.1f);
			var inset = ctx.Float("Glass Inset");
			var balconies = ctx.Bool("Balconies");
			var white = ctx.Color("Slab Color");
			var glass = ctx.Color("Glass Color");
			var railing = ctx.Color("Railing Color");
			if (balconies)
			{
				proud += 1.1f;
				spandrel = 0;
			}

			var w = new PrismWriter();
			var roofCurves = new CurveData();
			var top = y0 + floors * h + slab;
			foreach (var poly in BuildingOps.Outlines(ctx.GeometryRead("Footprint")))
			{
				var wall = BuildingOps.Inset(poly, 0.05f);
				var inner = BuildingOps.Inset(poly, inset);
				// The railing stands on the deck's top, in from the rim's rounded edge (PrismWriter.Rim's soft step)
				var deck = BuildingOps.Inset(poly, -proud + Mathf.Min(proud, 0.2f));
				var deckInner = BuildingOps.Inset(deck, RailingThickness);
				for (var f = 0; f < floors; f++)
				{
					var y = y0 + f * h;
					w.Rim(poly, y, slab, proud, white);
					if (spandrel > 0)
					{
						w.Prism(wall, y + slab, y + slab + spandrel, white);
						// The sill where the glass steps in from the spandrel; left open, it showed the inside
						if (Mathf.Abs(inset - 0.05f) > 1e-3f) w.Ring(wall, inner, y + slab + spandrel, inset > 0.05f, white);
					}

					if (balconies)
					{
						// A glass panel with two faces and a top, so it reads from the deck as well as from outside
						w.Walls(deck, y + slab, y + slab + RailingHeight, true, railing, true);
						w.Walls(deckInner, y + slab, y + slab + RailingHeight, false, railing, true);
						w.Ring(deck, deckInner, y + slab + RailingHeight, true, railing, true);
					}

					w.Prism(inner, y + slab + spandrel, y + h, glass, null, null, true);
				}

				w.Rim(poly, y0 + floors * h, slab, proud, white);
				var roof = new Vector3[poly.Count];
				for (var i = 0; i < roof.Length; i++) roof[i] = new Vector3(poly[i].x, top, poly[i].y);
				roofCurves.AddSpline(roof, true);
			}

			var tag = "_glass_" + (Data?.id ?? 0);
			ctx.Set("Mesh", new Geometry { Mesh = w.Finish(tag) });
			ctx.Set("Glass", MeshOps.AttributeField(tag, ValueKind.Bool));
			ctx.Set("Top", top);
			ctx.Set("Roof", new Geometry { Curves = roofCurves });
		}
	}
}
