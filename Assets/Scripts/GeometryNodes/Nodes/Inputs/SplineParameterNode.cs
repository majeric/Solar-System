using UnityEngine;

namespace GeometryNodes
{
	/// Where a curve point is along its spline: factor 0..1, length from the start, and its index
	[GeoNode("Input/Spline Parameter")]
	public class SplineParameterNode : GeoNode
	{
		public override void Define()
		{
			Out("Factor", ValueKind.Float);
			Out("Length", ValueKind.Float);
			Out("Index", ValueKind.Int);
		}

		public override void Run(NodeContext ctx)
		{
			ctx.Set("Factor", Field.Of(c => Along(c, true)));
			ctx.Set("Length", Field.Of(c => Along(c, false)));
			ctx.Set("Index", Field.Of(c =>
			{
				var r = new int[c.Count];
				var cv = c.Geometry?.Curves;
				if (cv == null)
				{
					return r;
				}
				for (var s = 0; s < cv.SplineCount; s++)
				{
					for (var i = 0; i < cv.SplineSize[s]; i++)
				{
					var k = cv.SplineStart[s] + i;
					if (k < r.Length)
					{
						r[k] = i;
					}
				}
				}

				return r;
			}));
		}

		private static float[] Along(FieldContext c, bool factor)
		{
			var r = new float[c.Count];
			var cv = c.Geometry?.Curves;
			if (cv == null || c.Domain != Domain.Point || cv.PointCount != c.Count)
			{
				return r;
			}
			for (var s = 0; s < cv.SplineCount; s++)
			{
				var total = cv.Length(s);
				var run = 0f;
				for (var i = 0; i < cv.SplineSize[s]; i++)
				{
					if (i > 0)
					{
						run += Vector3.Distance(cv.Point(s, i - 1), cv.Point(s, i));
					}
					r[cv.SplineStart[s] + i] = factor ? (total > 0 ? run / total : 0) : run;
				}
			}

			return r;
		}
	}
}
