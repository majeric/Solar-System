using System.Collections.Generic;
using UnityEngine;

namespace GeometryNodes
{
	/// Points in rows round a surface of revolution about +Y (Mesh/Revolve's Y axis, its Profile in XY: x out, y
	/// up): Rows rings spread between From and To (shares of the profile's height), Count points round each, every
	/// other row turned half a step when Stagger is on (a honeycomb: the wind tower's holes). Each point stands
	/// Offset out from the surface; its normal is the surface's and its rotation turns +Z onto that normal with +Y up
	/// the slope, so a shape drawn facing +Z (a Curve Circle in XY, filled) lies flat on the surface when instanced.
	[GeoNode("Point/Rows on Revolve")]
	public class RowsOnRevolveNode : GeoNode
	{
		public override void Define()
		{
			InGeometry("Profile");
			InInt("Rows", 6);
			InInt("Count", 9);
			InFloat("From", 0.1f);
			InFloat("To", 0.9f);
			InBool("Stagger", true);
			InFloat("Offset", 0.02f);
			OutGeometry("Points");
		}

		public override void Run(NodeContext ctx)
		{
			var points = new PointCloud();
			var normals = new List<Vector3>();
			var rotations = new List<Vector3>();
			var c = ctx.GeometryRead("Profile").Curves;
			var profile = new List<Vector2>();
			if (c != null && c.SplineCount > 0)
			{
				for (var i = 0; i < c.SplineSize[0]; i++)
				{
					profile.Add(c.Point(0, i));
				}
			}

			if (profile.Count > 1)
			{
				float low = float.MaxValue, high = float.MinValue;
				foreach (var p in profile)
				{
					low = Mathf.Min(low, p.y);
					high = Mathf.Max(high, p.y);
				}

				var rows = Mathf.Clamp(ctx.Int("Rows"), 1, 256);
				var count = Mathf.Clamp(ctx.Int("Count"), 1, 256);
				var from = ctx.Float("From");
				var to = ctx.Float("To");
				var stagger = ctx.Bool("Stagger");
				var offset = ctx.Float("Offset");
				for (var j = 0; j < rows; j++)
				{
					var y = Mathf.Lerp(low, high, Mathf.Lerp(from, to, (j + 0.5f) / rows));
					if (!At(profile, y, out var r, out var slope))
					{
						continue;
					}
					for (var k = 0; k < count; k++)
					{
						var a = 2 * Mathf.PI * (k + (stagger && j % 2 == 1 ? 0.5f : 0)) / count;
						var radial = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
						var normal = (radial * slope.x + Vector3.up * slope.y).normalized;
						points.Add(radial * r + Vector3.up * y + normal * offset);
						normals.Add(normal);
						rotations.Add(Quaternion.LookRotation(normal, Vector3.up).eulerAngles);
					}
				}
			}

			points.Attrs.Set("normal", normals.ToArray());
			points.Attrs.Set("rotation", rotations.ToArray());
			ctx.Set("Points", new Geometry { Points = points });
		}

		/// The profile's radius at height y and its outward normal there (in r, y), from the first segment spanning y
		private static bool At(List<Vector2> profile, float y, out float r, out Vector2 normal)
		{
			for (var i = 0; i + 1 < profile.Count; i++)
			{
				var a = profile[i];
				var b = profile[i + 1];
				if (y < Mathf.Min(a.y, b.y) || y > Mathf.Max(a.y, b.y) || Mathf.Abs(b.y - a.y) < 1e-6f)
				{
					continue;
				}
				r = Mathf.Lerp(a.x, b.x, (y - a.y) / (b.y - a.y));
				var d = (b - a) * Mathf.Sign(b.y - a.y);
				normal = new Vector2(d.y, -d.x).normalized;
				return true;
			}

			r = 0;
			normal = Vector2.right;
			return false;
		}
	}
}
