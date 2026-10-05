using System.Collections.Generic;
using UnityEngine;
using GeometryNodes;

namespace Heliopause.GeometryNodes
{
	/// Points beside a way, the way Fair Weather's props are placed (PropNode.Along): every Spacing along each curve,
	/// the first half a spacing in, Offset beyond the way's edge, on alternating sides, both, or one; every Nth left
	/// out (Skip Every: the hedges' gaps) and any within Clearance of Keep Clear's curves (crossings). Each point faces
	/// the way (its rotation's forward points at it, so a model's length lies along the way) and carries its side
	/// (-1 left, 1 right) and its count along the curve. Numbers: lamps 0.8 m off every 22 m in a city, 30 in a
	/// suburb, 70 on lanes; benches 1.2 m off every 45 m; hedges 1.6 m off every 6.5 m on both sides, every 4th left out.
	/// Layer Mask limits which scene colliders count as the ground (the terrain's layer, not trees or buildings).
	[GeoNode("Town/Along Way")]
	public class AlongWayNode : GeoNode
	{
		public override void Define()
		{
			Setting("Mode", "Ground", "Ground", "Raised");
			Setting("Sides", "Alternate", "Alternate", "Both", "Left", "Right");
			InGeometry("Curve");
			InGeometry("Ground");
			InGeometry("Keep Clear");
			InFloat("Width", 3);
			InFloat("Height", 8);
			InFloat("Spacing", 22);
			InFloat("Offset", 0.8f);
			InInt("Skip Every");
			InFloat("Clearance", 2);
			InInt("Layer Mask", -1);
			OutGeometry("Points");
			Out("Side", ValueKind.Int);
			Out("Index", ValueKind.Int);
		}

		public override void Run(NodeContext ctx)
		{
			bool raised = ctx.Setting("Mode") == "Raised";
			string sides = ctx.Setting("Sides");
			float height = ctx.Float("Height");
			float spacing = Mathf.Max(0.25f, ctx.Float("Spacing"));
			float offset = ctx.Float("Offset");
			int skip = ctx.Int("Skip Every");
			float clearance = ctx.Float("Clearance");
			CurveData clear = ctx.GeometryRead("Keep Clear").Curves;
			WayNode.GroundSampler ground = new WayNode.GroundSampler(ctx);
			PointCloud points = new PointCloud();
			List<Vector3> rotations = new List<Vector3>();
			List<int> sideList = new List<int>();
			List<int> indices = new List<int>();
			CurveData curves = ctx.GeometryRead("Curve").Curves;
			// Each way's own width (a way network's, WayNode.WidthAttribute), else Width
			float[] widths = WayNode.Widths(curves, ctx.Float("Width"));
			for (int s = 0; curves != null && s < curves.SplineCount; s++)
			{
				int n = curves.SplineSize[s];
				int count = curves.Cyclic[s] ? n : n - 1;
				float across = widths[s] / 2 + offset;
				float travelled = spacing / 2;
				int k = 0;
				for (int i = 0; i < count; i++)
				{
					Vector3 a = curves.Point(s, i);
					Vector3 b = curves.Point(s, (i + 1) % n);
					Vector2 seg = new Vector2(b.x - a.x, b.z - a.z);
					float length = seg.magnitude;
					if (length < 1e-5f)
					{
						continue;
					}
					Vector2 dir = seg / length;
					Vector2 left = new Vector2(-dir.y, dir.x);
					while (travelled < length)
					{
						Vector3 at = Vector3.Lerp(a, b, travelled / length);
						if (skip <= 0 || k % skip != skip - 1)
						{
							foreach (int side in Sides(sides, k))
							{
								Vector2 p = new Vector2(at.x, at.z) - left * side * across;
								if (clear != null && clearance > 0 && WayNode.EdgeDistance(clear, p) < clearance)
								{
									continue;
								}
								// Nor where another of these ways crosses or joins (a hedge across a side path)
								if (clearance > 0 && curves.SplineCount > 1 && WayNode.EdgeDistance(curves, p, ctx.Float("Width"), s) < clearance)
								{
									continue;
								}
								float y = raised ? at.y + height : ground.Height(p, at.y);
								points.Add(new Vector3(p.x, y, p.y));
								// Facing the way: from the point back towards the curve
								Vector2 facing = left * side;
								rotations.Add(new Vector3(0, Mathf.Atan2(facing.x, facing.y) * Mathf.Rad2Deg, 0));
								sideList.Add(side);
								indices.Add(k);
							}
						}

						k++;
						travelled += spacing;
					}

					travelled -= length;
				}
			}

			Vector3[] normals = new Vector3[points.Count];
			for (int i = 0; i < normals.Length; i++)
			{
				normals[i] = Vector3.up;
			}
			points.Attrs.Set("rotation", rotations.ToArray());
			points.Attrs.Set("normal", normals);
			points.Attrs.Set("side", sideList.ToArray());
			points.Attrs.Set("along", indices.ToArray());
			ctx.Set("Points", new Geometry { Points = points });
			ctx.Set("Side", MeshOps.AttributeField("side", ValueKind.Int));
			ctx.Set("Index", MeshOps.AttributeField("along", ValueKind.Int));
		}

		/// -1 is the curve's left, 1 its right; alternating starts on the left, as the lamps do
		private static int[] Sides(string mode, int k) => mode switch
		{
			"Both" => new[] { -1, 1 },
			"Left" => new[] { -1 },
			"Right" => new[] { 1 },
			_ => new[] { k % 2 == 0 ? -1 : 1 },
		};
	}
}
