using System.Collections.Generic;
using UnityEngine;

namespace GeometryNodes
{
	/// A grid of lots centred on the origin, streets of width Gap between them (and half a street round the
	/// edge, as Voronoi Regions leaves). Region faces with "region" = row x Lots X + column, and "row" and "column".
	[GeoNode("Region/Grid Regions")]
	public class GridRegionsNode : GeoNode
	{
		public override void Define()
		{
			InFloat("Size X", 20);
			InFloat("Size Z", 20);
			InInt("Lots X", 4);
			InInt("Lots Z", 4);
			InFloat("Gap", 1);
			OutGeometry("Regions");
		}

		public override void Run(NodeContext ctx)
		{
			var sx = Mathf.Abs(ctx.Float("Size X"));
			var sz = Mathf.Abs(ctx.Float("Size Z"));
			var lx = Mathf.Max(1, ctx.Int("Lots X"));
			var lz = Mathf.Max(1, ctx.Int("Lots Z"));
			var gap = Mathf.Max(0, ctx.Float("Gap"));
			var px = sx / lx;
			var pz = sz / lz;
			var m = new MeshData();
			var region = new List<int>();
			var rows = new List<int>();
			var columns = new List<int>();
			if (px > gap && pz > gap)
			{
				for (var row = 0; row < lz; row++)
				{
					for (var col = 0; col < lx; col++)
				{
					var x0 = -sx * 0.5f + col * px + gap * 0.5f;
					var z0 = -sz * 0.5f + row * pz + gap * 0.5f;
					var x1 = x0 + px - gap;
					var z1 = z0 + pz - gap;
					RegionOps.AddFace(m, new List<Vector2> { new(x0, z0), new(x1, z0), new(x1, z1), new(x0, z1) }, 0);
					region.Add(row * lx + col);
					rows.Add(row);
					columns.Add(col);
				}
				}
			}

			m.FaceAttrs.Set(RegionOps.RegionAttribute, region.ToArray());
			m.FaceAttrs.Set("row", rows.ToArray());
			m.FaceAttrs.Set("column", columns.ToArray());
			ctx.Set("Regions", new Geometry { Mesh = m });
		}
	}
}
