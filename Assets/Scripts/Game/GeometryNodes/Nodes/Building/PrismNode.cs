using UnityEngine;
using GeometryNodes;

namespace Heliopause.GeometryNodes
{
	/// The town grammar's basic mass (TownGrammar.Prism and Rim): each outline curve stood up as walls from Bottom to
	/// Bottom + Height above the outline's own height, closed by caps. Inset moves the walls in (negative: out).
	/// Bullnose makes the grammar's rounded slab edge instead: three bands, the middle Proud of the outline. Glass is
	/// a Prism with a glass colour (alpha 0). Outputs the top height (the first outline's) and the outline at the top,
	/// inset as built, for whatever stands on it.
	[GeoNode("Building/Prism")]
	public class PrismNode : GeoNode
	{
		public override void Define()
		{
			Setting("Style", "Plain", "Plain", "Bullnose");
			InGeometry("Outline");
			InFloat("Bottom");
			InFloat("Height", 3);
			InFloat("Inset");
			InFloat("Proud", 0.3f);
			InColor("Wall Color", FloorsNode.White);
			InBool("Cap Top", true);
			InColor("Top Color", FloorsNode.White);
			InBool("Cap Bottom", true);
			InColor("Bottom Color", FloorsNode.White);
			OutGeometry("Mesh");
			Out("Top", ValueKind.Float);
			OutGeometry("Top Outline");
		}

		public override void Run(NodeContext ctx)
		{
			var bullnose = ctx.Setting("Style") == "Bullnose";
			var bottom = ctx.Float("Bottom");
			var height = Mathf.Max(0.001f, ctx.Float("Height"));
			var inset = ctx.Float("Inset");
			var wall = ctx.Color("Wall Color");
			Color? top = ctx.Bool("Cap Top") ? ctx.Color("Top Color") : null;
			Color? under = ctx.Bool("Cap Bottom") ? ctx.Color("Bottom Color") : null;
			var w = new PrismWriter();
			var outlines = new CurveData();
			var topHeight = float.MinValue;
			foreach (var (outline, y) in RoofOps.Roofs(ctx.GeometryRead("Outline")))
			{
				var poly = Mathf.Abs(inset) > 1e-5f ? BuildingOps.Inset(outline, inset) : outline;
				var y0 = y + bottom;
				var y1 = y0 + height;
				if (bullnose)
				{
					w.Rim(poly, y0, height, Mathf.Max(0, ctx.Float("Proud")), wall);
				}
				else
				{
					w.Prism(poly, y0, y1, wall, top, under);
				}
				var ring = new Vector3[poly.Count];
				for (var i = 0; i < ring.Length; i++)
				{
					ring[i] = new Vector3(poly[i].x, y1, poly[i].y);
				}
				outlines.AddSpline(ring, true);
				if (topHeight == float.MinValue)
				{
					topHeight = y1;
				}
			}

			ctx.Set("Mesh", new Geometry { Mesh = w.Finish(null) });
			ctx.Set("Top", topHeight == float.MinValue ? bottom + height : topHeight);
			ctx.Set("Top Outline", new Geometry { Curves = outlines });
		}
	}
}
