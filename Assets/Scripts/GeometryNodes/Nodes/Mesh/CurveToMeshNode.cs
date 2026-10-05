using System.Collections.Generic;
using UnityEngine;

namespace GeometryNodes
{
	/// Sweeps a profile (a curve in the XY plane, Z along the path) along each spline, scaled by the "radius"
	/// point attribute when there is one. A closed profile's faces point out of it whichever way round it was drawn
	/// (as Blender's do): an anticlockwise one, like Curve Circle's, used to sweep into an inside-out tube
	[GeoNode("Curve/Curve to Mesh")]
	public class CurveToMeshNode : GeoNode
	{
		public override void Define()
		{
			InGeometry("Curve");
			InGeometry("Profile Curve");
			InBool("Fill Caps");
			OutGeometry("Mesh");
		}

		public override void Run(NodeContext ctx)
		{
			var curve = ctx.GeometryRead("Curve").Curves;
			var profile = ctx.GeometryRead("Profile Curve").Curves;
			var m = new MeshData();
			if (curve != null && profile != null && profile.SplineCount > 0)
			{
				var caps = ctx.Bool("Fill Caps");
				var radius = curve.PointAttrs.Get("radius")?.Floats();
				var colours = curve.PointAttrs.Get("color")?.Colors();
				var faceColours = new List<Color>();
				for (var s = 0; s < curve.SplineCount; s++)
				{
					var frames = MeshOps.CurveFrames(curve, s);
					var n = frames.Length;
					if (n < 2)
					{
						continue;
					}
					for (var ps = 0; ps < profile.SplineCount; ps++)
					{
						var pn = profile.SplineSize[ps];
						var closed = profile.Cyclic[ps];
						// Faces point out when the profile runs clockwise in its XY plane: read an anticlockwise one backwards
						var area = 0f;
						if (closed)
						{
							for (var k = 0; k < pn; k++)
							{
								var p0 = profile.Point(ps, k);
								var p1 = profile.Point(ps, (k + 1) % pn);
								area += p0.x * p1.y - p1.x * p0.y;
							}
						}
						var backwards = area > 0;
						var rings = new int[n][];
						for (var i = 0; i < n; i++)
						{
							var f = frames[i];
							var r = radius != null ? radius[curve.SplineStart[s] + i] : 1;
							if (radius != null && r == 0)
							{
								r = 1;
							}
							rings[i] = new int[pn];
							for (var k = 0; k < pn; k++)
							{
								var q = profile.Point(ps, backwards ? pn - 1 - k : k);
								rings[i][k] = m.AddPoint(f.Position + (f.Binormal * q.x + f.Normal * q.y + f.Tangent * q.z) * r);
							}
						}

						var segments = curve.Cyclic[s] ? n : n - 1;
						var edges = closed ? pn : pn - 1;
						for (var i = 0; i < segments; i++)
						{
							var a = rings[i];
							var b = rings[(i + 1) % n];
							for (var k = 0; k < edges; k++)
							{
								var k2 = (k + 1) % pn;
								m.AddFace(a[k], a[k2], b[k2], b[k]);
								if (colours != null)
								{
									faceColours.Add(colours[curve.SplineStart[s] + i]);
								}
							}
						}

						if (caps && closed && !curve.Cyclic[s])
						{
							var first = new int[pn];
							for (var k = 0; k < pn; k++)
							{
								first[k] = rings[0][pn - 1 - k];
							}
							m.AddFace(first);
							m.AddFace(rings[n - 1]);
							if (colours != null)
							{
								faceColours.Add(colours[curve.SplineStart[s]]);
								faceColours.Add(colours[curve.SplineStart[s] + n - 1]);
							}
						}
					}
				}

				if (colours != null)
				{
					m.FaceAttrs.Set("color", faceColours.ToArray());
				}
			}

			ctx.Set("Mesh", new Geometry { Mesh = m });
		}
	}
}
