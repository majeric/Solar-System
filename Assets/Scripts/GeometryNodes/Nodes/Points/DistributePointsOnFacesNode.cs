using System.Collections.Generic;
using UnityEngine;

namespace GeometryNodes
{
	[GeoNode("Point/Distribute Points on Faces")]
	public class DistributePointsOnFacesNode : GeoNode
	{
		public override void Define()
		{
			Setting("Mode", "Random", "Random", "Poisson Disk");
			InGeometry("Mesh");
			InSelection();
			InFloat("Distance Min", 0.5f);
			InFloat("Density", 1);
			InFloat("Density Max", 10);
			InFloat("Density Factor", 1);
			InInt("Seed");
			OutGeometry("Points");
			Out("Normal", ValueKind.Vector);
			Out("Rotation", ValueKind.Vector);
		}

		public override void Run(NodeContext ctx)
		{
			var g = ctx.GeometryRead("Mesh");
			var cloud = new PointCloud();
			if (g.Mesh != null && g.Mesh.FaceCount > 0)
			{
				var poisson = ctx.Setting("Mode") == "Poisson Disk";
				var fc = new FieldContext(g, Domain.Face);
				var sel = ctx.Field("Selection").Bools(fc);
				var density = ctx.Field(poisson ? "Density Max" : "Density").Floats(fc);
				cloud = MeshOps.DistributeOnFaces(g.Mesh, sel, density, ctx.Float("Distance Min"), ctx.Float("Density Factor"), ctx.Int("Seed"), poisson);
				// Stable ids so downstream randomness doesn't reshuffle when a point is added elsewhere
				var ids = new int[cloud.Count];
				var seed = ctx.Int("Seed");
				for (var i = 0; i < ids.Length; i++) ids[i] = (int)(GeoRandom.Hash(i, seed) & 0x7FFFFFFF);
				cloud.Attrs.Set("id", ids);
			}

			ctx.Set("Points", new Geometry { Points = cloud });
			ctx.Set("Normal", MeshOps.AttributeField("normal", ValueKind.Vector));
			ctx.Set("Rotation", MeshOps.AttributeField("rotation", ValueKind.Vector));
		}
	}
}
