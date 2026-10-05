using System.Collections.Generic;
using UnityEngine;
using GeometryNodes;

namespace Heliopause.GeometryNodes
{
	/// Planting spots round a building (TownGrammar.PlantRim and FootBed): every Spacing along each outline, Inset in
	/// from it (negative: out, a bed round the foot), Height above the outline's own height; Big Share of them size 2,
	/// the rest 1 (Roof Garden's sizes: 1 a shrub, 2 a big shrub). Front keeps only the stretches facing +z (a
	/// terrace's front edge); Door Clear leaves the doorway at the front (+z, x near 0) clear by that much either side.
	[GeoNode("Building/Plant Rim")]
	public class PlantRimNode : GeoNode
	{
		public override void Define()
		{
			Setting("Side", "All", "All", "Front");
			InGeometry("Outline");
			InFloat("Inset", 0.8f);
			InFloat("Spacing", 4);
			InFloat("Height");
			InFloat("Big Share", 0.3f);
			InFloat("Door Clear");
			InInt("Seed");
			OutGeometry("Plants");
		}

		public override void Run(NodeContext ctx)
		{
			var frontOnly = ctx.Setting("Side") == "Front";
			var inset = ctx.Float("Inset");
			var spacing = Mathf.Max(0.3f, ctx.Float("Spacing"));
			var lift = ctx.Float("Height");
			var bigShare = ctx.Float("Big Share");
			var clear = ctx.Float("Door Clear");
			var seed = ctx.Int("Seed");
			var points = new PointCloud();
			var sizes = new List<float>();
			foreach (var (outline, y) in RoofOps.Roofs(ctx.GeometryRead("Outline")))
			{
				var edge = BuildingOps.Inset(outline, inset);
				var travelled = spacing * 0.5f;
				for (var k = 0; k < edge.Count; k++)
				{
					var p0 = edge[k];
					var p1 = edge[(k + 1) % edge.Count];
					var length = (p1 - p0).magnitude;
					if (length < 1e-5f)
					{
						continue;
					}
					// Counter-clockwise outlines: the outward normal is the edge turned right
					var facesFront = (p1.x - p0.x) / length < -0.7f;
					while (travelled < length)
					{
						var p = Vector2.Lerp(p0, p1, travelled / length);
						travelled += spacing;
						if (frontOnly && !facesFront)
						{
							continue;
						}
						if (clear > 0 && p.y > 0 && Mathf.Abs(p.x) < clear)
						{
							continue;
						}
						points.Add(new Vector3(p.x, y + lift, p.y));
						sizes.Add(GeoRandom.Value(sizes.Count, seed, 7) < bigShare ? 2 : 1);
					}

					travelled -= length;
				}
			}

			points.Attrs.Set("size", sizes.ToArray());
			var up = new Vector3[points.Count];
			for (var i = 0; i < up.Length; i++)
			{
				up[i] = Vector3.up;
			}
			points.Attrs.Set("normal", up);
			ctx.Set("Plants", new Geometry { Points = points });
		}
	}
}
