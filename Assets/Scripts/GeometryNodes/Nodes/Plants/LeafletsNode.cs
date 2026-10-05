using UnityEngine;

namespace GeometryNodes
{
	/// Leaflets along each spline of a curve, as on a palm frond or a fern: a saw-tooth strip either side of the
	/// curve, each leaflet pointing on along it and hanging below it, widest in the middle. Both faces are drawn
	/// (a frond is seen from below as well as above), the under one darker.
	[GeoNode("Plant/Leaflets")]
	public class LeafletsNode : GeoNode
	{
		public override void Define()
		{
			InGeometry("Curve");
			InFloat("Width", 0.12f);
			InFloat("Hang", 0.45f);
			InInt("Seed");
			InColor("Colour", new Color(0.36f, 0.56f, 0.20f));
			OutGeometry("Mesh");
		}

		public override void Run(NodeContext ctx)
		{
			var curve = ctx.GeometryRead("Curve").Curves;
			var w = new TreeWriter(ctx.Int("Seed"));
			var widest = ctx.Float("Width");
			var hang = ctx.Float("Hang");
			var colour = ctx.Color("Colour");
			var under = new Color(colour.r * 0.62f, colour.g * 0.62f, colour.b * 0.62f, 1);
			for (var s = 0; curve != null && s < curve.SplineCount; s++)
			{
				var n = curve.SplineSize[s];
				for (var k = 0; k < n - 1; k++)
				{
					var a = curve.Point(s, k);
					var b = curve.Point(s, k + 1);
					var along = b - a;
					var side = Vector3.Cross(Vector3.up, along);
					side = side.sqrMagnitude > 1e-10f ? side.normalized : TreeWriter.Perpendicular(along);
					var up = Vector3.Cross(along, side).normalized;
					if (up.y < 0)
					{
						up = -up;
					}
					var t = (k + 1f) / (n - 1);
					var width = widest * Mathf.Pow(Mathf.Sin(Mathf.PI * Mathf.Lerp(0.12f, 0.96f, t)), 0.7f) * w.Range(0.85f, 1.1f);
					for (var lr = -1; lr <= 1; lr += 2)
					{
						var tip = b + along * 0.35f + side * (lr * width) - Vector3.up * width * hang;
						w.Face(w.Vary(colour, 0.07f), up, a, b, tip);
						w.Face(w.Vary(under, 0.05f), -up, a, b, tip);
					}
				}
			}

			ctx.Set("Mesh", new Geometry { Mesh = w.Done() });
		}
	}
}
