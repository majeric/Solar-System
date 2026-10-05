using System.Collections.Generic;
using UnityEngine;

namespace GeometryNodes
{
	[GeoNode("Mesh/Mesh to Points")]
	public class MeshToPointsNode : GeoNode
	{
		public override void Define()
		{
			Setting("Mode", "Vertices", "Vertices", "Faces");
			InGeometry("Mesh");
			InSelection();
			OutGeometry("Points");
		}

		public override void Run(NodeContext ctx)
		{
			var g = ctx.GeometryRead("Mesh");
			var cloud = new PointCloud();
			if (g.Mesh != null)
			{
				var faces = ctx.Setting("Mode") == "Faces";
				var domain = faces ? Domain.Face : Domain.Point;
				var sel = ctx.Field("Selection").Bools(new FieldContext(g, domain));
				var pos = g.Positions(domain);
				var normals = MeshOps.Normals(g, domain);
				var kept = new List<int>();
				var keptNormals = new List<Vector3>();
				for (var i = 0; i < pos.Length; i++)
				{
					if (!sel[i])
					{
						continue;
					}
					cloud.Positions.Add(pos[i]);
					kept.Add(i);
					keptNormals.Add(normals[i]);
				}

				cloud.Attrs.CopyFrom(faces ? g.Mesh.FaceAttrs : g.Mesh.PointAttrs, kept);
				cloud.Attrs.Set("normal", keptNormals.ToArray());
				var rot = new Vector3[kept.Count];
				for (var i = 0; i < rot.Length; i++)
				{
					rot[i] = MeshOps.EulerAligningUp(keptNormals[i]);
				}
				cloud.Attrs.Set("rotation", rot);
			}

			ctx.Set("Points", new Geometry { Points = cloud });
		}
	}
}
