using System.Collections.Generic;
using UnityEngine;
using GeometryNodes;

namespace Heliopause.GeometryNodes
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
			bool terrace = ctx.Setting("Style") == "Terrace";
			PrismWriter w = new PrismWriter();
			RoofOps.Plants plants = new RoofOps.Plants(ctx.Int("Seed"));
			float top = float.MinValue;
			foreach ((List<Vector2> poly, float z) in RoofOps.Roofs(ctx.GeometryRead("Roof")))
			{
				if (terrace)
				{
					top = Mathf.Max(top, RoofOps.Terrace(w, plants, poly, z, ctx.Color("Color"), ctx.Color("Railing Color"), ctx.Float("Spacing")));
					continue;
				}

				w.Prism(BuildingOps.Inset(poly, 0.4f), z, z + 0.25f, ctx.Color("Color"), Garden);
				top = Mathf.Max(top, z + 0.25f);
				if (poly.Count < 6)
				{
					continue;
				}
				Vector2 centre = RoofOps.Centre(poly);
				float size = Mathf.Max(0.8f, (poly[0] - centre).magnitude * 0.25f);
				List<Vector2> hedge = BuildingOps.RoundedRect(size, size * 0.5f, 0.2f, 1);
				for (int i = 0; i < hedge.Count; i++)
				{
					hedge[i] += centre;
				}
				w.Prism(hedge, z + 0.25f, z + 1.2f, Hedge, Hedge);
			}

			w.CloseHoles();
			ctx.Set("Mesh", new Geometry { Mesh = w.Finish(null) });
			ctx.Set("Plants", plants.Geometry());
			ctx.Set("Top", top == float.MinValue ? 0 : top);
		}
	}
}
