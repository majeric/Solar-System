using System.Collections.Generic;
using UnityEngine;

namespace GeometryNodes
{
	[GeoNode("Curve/Curve to Points")]
	public class CurveToPointsNode : GeoNode
	{
		public override void Define()
		{
			Setting("Mode", "Count", "Count", "Length", "Evaluated");
			InGeometry("Curve");
			InInt("Count", 10);
			InFloat("Length", 1);
			OutGeometry("Points");
			Out("Tangent", ValueKind.Vector);
			Out("Normal", ValueKind.Vector);
			Out("Rotation", ValueKind.Vector);
		}

		public override void Run(NodeContext ctx)
		{
			var g = ctx.GeometryRead("Curve");
			var cloud = new PointCloud();
			var tangents = new List<Vector3>();
			var normals = new List<Vector3>();
			var rotations = new List<Vector3>();
			if (g.Curves != null)
			{
				var mode = ctx.Setting("Mode");
				var count = Mathf.Max(1, ctx.Int("Count"));
				var length = Mathf.Max(1e-4f, ctx.Float("Length"));
				var resampled = new CurveData();
				for (var s = 0; s < g.Curves.SplineCount; s++)
				{
					if (mode == "Evaluated")
					{
						var pts = new List<Vector3>();
						for (var i = 0; i < g.Curves.SplineSize[s]; i++)
						{
							pts.Add(g.Curves.Point(s, i));
						}
						resampled.AddSpline(pts, g.Curves.Cyclic[s]);
					}
					else
					{
						var n = mode == "Length" ? Mathf.Max(2, Mathf.RoundToInt(g.Curves.Length(s) / length) + 1) : count;
						resampled.AddSpline(ResampleCurveNode.Sample(g.Curves, s, n), g.Curves.Cyclic[s]);
					}
				}

				for (var s = 0; s < resampled.SplineCount; s++)
				{
					var frames = MeshOps.CurveFrames(resampled, s);
					foreach (var f in frames)
					{
						cloud.Add(f.Position);
						tangents.Add(f.Tangent);
						normals.Add(f.Normal);
						// The rotation whose +Z is the tangent and +Y the normal, as Euler angles
						rotations.Add(Quaternion.LookRotation(f.Tangent, f.Normal).eulerAngles);
					}
				}

				cloud.Attrs.Set("tangent", tangents.ToArray());
				cloud.Attrs.Set("normal", normals.ToArray());
				cloud.Attrs.Set("rotation", rotations.ToArray());
			}

			ctx.Set("Points", new Geometry { Points = cloud });
			ctx.Set("Tangent", MeshOps.AttributeField("tangent", ValueKind.Vector));
			ctx.Set("Normal", MeshOps.AttributeField("normal", ValueKind.Vector));
			ctx.Set("Rotation", MeshOps.AttributeField("rotation", ValueKind.Vector));
		}
	}
}
