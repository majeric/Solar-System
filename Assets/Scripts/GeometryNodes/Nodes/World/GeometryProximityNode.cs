using UnityEngine;

namespace GeometryNodes
{
	/// The nearest point on a target's points, edges or faces to each element being evaluated, and how far it is.
	/// Edges are a mesh's edges and a curve's segments, so a path curve works as a target (keeping props off
	/// paths); points take every mesh, cloud and curve point. Plan (XZ) measures across the ground only, ignoring
	/// height, and Position is then the target's real point there. Is Valid is false when the target has nothing
	/// of that element (Distance is then huge, so "closer than" selects nothing).
	[GeoNode("Sample/Geometry Proximity")]
	public class GeometryProximityNode : GeoNode
	{
		private sealed class Result
		{
			public Vector3[] Position;
			public float[] Distance;
			public bool[] Valid;
		}

		public override void Define()
		{
			Setting("Target Element", "Faces", "Points", "Edges", "Faces");
			SettingToggle("Plan (XZ)", false);
			InGeometry("Target");
			InVector("Source Position");
			Out("Position", ValueKind.Vector);
			Out("Distance", ValueKind.Float);
			Out("Is Valid", ValueKind.Bool);
		}

		public override void Run(NodeContext ctx)
		{
			var target = ctx.GeometryRead("Target");
			var element = ctx.Setting("Target Element");
			var plan = ctx.SettingBool("Plan (XZ)");
			var srcConnected = ctx.IsConnected("Source Position");
			var src = ctx.Field("Source Position");

			ProximityTree tree = null;
			var memo = new WorldFields.Memo<Result>(c =>
			{
				tree ??= new ProximityTree(Primitives(target, element), plan);
				var o = WorldFields.Positions(c, src, srcConnected);
				var r = new Result { Position = new Vector3[c.Count], Distance = new float[c.Count], Valid = new bool[c.Count] };
				for (var i = 0; i < c.Count; i++)
				{
					if (tree.Nearest(o[i], out var hit))
					{
						r.Position[i] = hit.Point;
						r.Distance[i] = hit.Distance;
						r.Valid[i] = true;
					}
					else
					{
						r.Position[i] = o[i];
						r.Distance[i] = float.MaxValue;
					}
				}

				return r;
			});

			ctx.Set("Position", Field.Of(c => memo.Get(c).Position));
			ctx.Set("Distance", Field.Of(c => memo.Get(c).Distance));
			ctx.Set("Is Valid", Field.Of(c => memo.Get(c).Valid));
		}

		public static ProximityPrimitives Primitives(Geometry g, string element)
		{
			var p = new ProximityPrimitives();
			switch (element)
			{
				case "Points":
					if (g.Mesh != null)
					{
						p.AddPoints(g.Mesh.Positions);
					}
					if (g.Points != null)
					{
						p.AddPoints(g.Points.Positions);
					}
					if (g.Curves != null)
					{
						p.AddPoints(g.Curves.Positions);
					}
					break;
				case "Edges":
					if (g.Mesh != null)
					{
						p.AddEdges(g.Mesh);
					}
					if (g.Curves != null)
					{
						p.AddSegments(g.Curves);
					}
					break;
				default:
					if (g.Mesh != null)
					{
						p.AddFaces(g.Mesh);
					}
					break;
			}

			return p;
		}
	}
}
