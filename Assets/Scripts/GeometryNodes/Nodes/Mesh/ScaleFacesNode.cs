using UnityEngine;

namespace GeometryNodes
{
	/// Scales the selected faces about their own centres (individual), for broken tops and shrunken rubble
	[GeoNode("Mesh/Scale Faces")]
	public class ScaleFacesNode : GeoNode
	{
		public override void Define()
		{
			InGeometry("Mesh");
			InSelection();
			InFloat("Scale", 1);
			OutGeometry("Mesh");
		}

		public override void Run(NodeContext ctx)
		{
			var g = ctx.Geometry("Mesh");
			var m = g.Mesh;
			if (m != null && m.FaceCount > 0)
			{
				var fc = new FieldContext(g, Domain.Face);
				var sel = ctx.Field("Selection").Bools(fc);
				var scale = ctx.Field("Scale").Floats(fc);
				// Faces sharing a point pull it different ways; use the mean of their requests
				var sum = new Vector3[m.PointCount];
				var count = new int[m.PointCount];
				for (var f = 0; f < m.FaceCount; f++)
				{
					if (!sel[f])
					{
						continue;
					}
					var c = m.FaceCentre(f);
					for (var i = 0; i < m.FaceSize[f]; i++)
					{
						var p = m.Corner(f, i);
						sum[p] += c + (m.Positions[p] - c) * scale[f];
						count[p]++;
					}
				}

				for (var p = 0; p < m.PointCount; p++)
				{
					if (count[p] > 0)
					{
						m.Positions[p] = sum[p] / count[p];
					}
				}
			}

			ctx.Set("Mesh", g);
		}
	}
}
