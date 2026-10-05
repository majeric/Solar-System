using UnityEngine;

namespace GeometryNodes
{
	/// The direction a curve runs at each of its points (unit length), as Blender's Curve Tangent: zero off curves
	[GeoNode("Input/Curve Tangent")]
	public class CurveTangentNode : GeoNode
	{
		public override void Define() => Out("Tangent", ValueKind.Vector);

		public override void Run(NodeContext ctx) => ctx.Set("Tangent", Field.Of(c =>
		{
			var r = new Vector3[c.Count];
			var cv = c.Geometry?.Curves;
			if (cv == null || c.Domain != Domain.Point || cv.PointCount != c.Count)
			{
				return r;
			}
			for (var s = 0; s < cv.SplineCount; s++)
			{
				var frames = MeshOps.CurveFrames(cv, s);
				for (var i = 0; i < frames.Length; i++)
				{
					r[cv.SplineStart[s] + i] = frames[i].Tangent;
				}
			}

			return r;
		}));
	}
}
