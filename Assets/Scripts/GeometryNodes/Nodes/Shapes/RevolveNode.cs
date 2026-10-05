using System.Collections.Generic;
using UnityEngine;

namespace GeometryNodes
{
	/// A profile curve turned about an axis through the origin (Blender's Spin, a lathe): domes, windows, tanks,
	/// columns, vases. Draw the profile in a plane holding the axis (for the z axis: x is the distance out, z along
	/// it). Points on the axis close the surface there with a fan. A cyclic profile makes a closed shell. Faces
	/// point away from the axis (a closed shell: outward), whichever way the profile was drawn; Flip reverses that.
	/// Points of a full turn are shared round the seam, so Set Shade Smooth rounds it off without a crease.
	[GeoNode("Mesh/Revolve")]
	public class RevolveNode : GeoNode
	{
		public override void Define()
		{
			Setting("Axis", "Z", "X", "Y", "Z");
			InGeometry("Profile");
			InInt("Segments", 32);
			InFloat("Angle", 360);
			InBool("Flip");
			OutGeometry("Mesh");
		}

		public override void Run(NodeContext ctx)
		{
			var axis = ctx.Setting("Axis") == "X" ? Vector3.right : ctx.Setting("Axis") == "Y" ? Vector3.up : Vector3.forward;
			var segments = Mathf.Clamp(ctx.Int("Segments"), 3, 512);
			var angle = Mathf.Clamp(ctx.Float("Angle"), -360, 360);
			var full = Mathf.Abs(Mathf.Abs(angle) - 360) < 1e-3f;
			var m = new MeshData();
			var curves = ctx.GeometryRead("Profile").Curves;
			if (curves != null)
			{
				for (var s = 0; s < curves.SplineCount; s++)
				{
					var profile = new List<Vector3>();
					for (var i = 0; i < curves.SplineSize[s]; i++)
					{
						profile.Add(curves.Positions[curves.SplineStart[s] + i]);
					}
					Revolve(m, profile, curves.Cyclic[s], axis, segments, angle, full, ctx.Bool("Flip"));
				}
			}

			ctx.Set("Mesh", new Geometry { Mesh = m });
		}

		/// Adds one profile's surface to m
		public static void Revolve(MeshData m, List<Vector3> profile, bool cyclic, Vector3 axis, int segments, float angle, bool full, bool flip)
		{
			var n = profile.Count;
			if (n < 2)
			{
				return;
			}
			var rings = full ? segments : segments + 1;
			var first = m.FaceCount;
			// Each profile point's copies round the turn; a point on the axis is one shared point
			var ids = new int[n][];
			for (var i = 0; i < n; i++)
			{
				var p = profile[i];
				var onAxis = (p - Vector3.Dot(p, axis) * axis).sqrMagnitude < 1e-10f;
				ids[i] = new int[rings];
				var shared = onAxis ? m.AddPoint(p) : -1;
				for (var k = 0; k < rings; k++)
				{
					ids[i][k] = onAxis ? shared : m.AddPoint(Quaternion.AngleAxis(angle * k / segments, axis) * p);
				}
			}

			var spans = cyclic ? n : n - 1;
			for (var i = 0; i < spans; i++)
			{
				var a = ids[i];
				var b = ids[(i + 1) % n];
				for (var k = 0; k < segments; k++)
				{
					var k1 = (k + 1) % rings;
					var quad = new List<int> { a[k], a[k1], b[k1], b[k] };
					// Drop the repeated corner where an edge touches the axis (a triangle of the fan)
					for (var q = quad.Count - 1; q > 0; q--)
					{
						if (quad[q] == quad[q - 1])
						{
							quad.RemoveAt(q);
						}
					}
					if (quad.Count > 1 && quad[0] == quad[quad.Count - 1])
					{
						quad.RemoveAt(quad.Count - 1);
					}
					if (quad.Count >= 3)
					{
						m.AddFace(quad);
					}
				}
			}

			// Outward: a closed shell by its signed volume, an open surface by facing away from the axis
			var outward = 0.0;
			for (var f = first; f < m.FaceCount; f++)
			{
				var c = m.FaceCentre(f);
				var normal = m.FaceNormal(f) * m.FaceArea(f);
				outward += cyclic ? Vector3.Dot(c, normal) : Vector3.Dot(c - Vector3.Dot(c, axis) * axis, normal);
			}

			if ((outward < 0) != flip)
			{
				for (var f = first; f < m.FaceCount; f++)
				{
					m.Flip(f);
				}
			}
		}
	}
}
