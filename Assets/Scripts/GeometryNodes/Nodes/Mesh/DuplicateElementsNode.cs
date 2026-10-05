using System.Collections.Generic;

namespace GeometryNodes
{
	/// Copies the selected faces Amount times each, as separate faces with their own points (Blender's Duplicate Elements
	/// on faces: only the copies come out). Duplicate Index numbers the copies of each face from 0. Faces' and points'
	/// attributes go with them; for an outline shell, a copy pushed out along its normals.
	[GeoNode("Mesh/Duplicate Elements")]
	public class DuplicateElementsNode : GeoNode
	{
		public override void Define()
		{
			Setting("Domain", "Face", "Face");
			InGeometry();
			InSelection();
			InInt("Amount", 1);
			OutGeometry();
			Out("Duplicate Index", ValueKind.Int);
		}

		public override void Run(NodeContext ctx)
		{
			var g = ctx.GeometryRead();
			var m = g.Mesh;
			var result = new Geometry();
			if (m != null && m.FaceCount > 0)
			{
				var sel = ctx.Field("Selection").Bools(new FieldContext(g, Domain.Face));
				var amount = ctx.Field("Amount").Ints(new FieldContext(g, Domain.Face));
				var o = new MeshData();
				var faces = new List<int>();
				var points = new List<int>();
				var copies = new List<int>();
				for (var f = 0; f < m.FaceCount; f++)
				{
					if (!sel[f])
					{
						continue;
					}
					for (var k = 0; k < amount[f]; k++)
					{
						var corners = new int[m.FaceSize[f]];
						for (var i = 0; i < corners.Length; i++)
						{
							var p = m.Corner(f, i);
							corners[i] = o.AddPoint(m.Positions[p]);
							points.Add(p);
						}

						o.AddFace(corners);
						faces.Add(f);
						copies.Add(k);
					}
				}

				o.PointAttrs.CopyFrom(m.PointAttrs, points);
				o.FaceAttrs.CopyFrom(m.FaceAttrs, faces);
				o.FaceAttrs.Set("_duplicate_" + Data.id, copies.ToArray());
				result.Mesh = o;
			}

			ctx.Set("Geometry", result);
			ctx.Set("Duplicate Index", MeshOps.AttributeField("_duplicate_" + Data.id, ValueKind.Int));
		}
	}
}
