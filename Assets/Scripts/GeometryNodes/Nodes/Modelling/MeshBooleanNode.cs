using System;
using UnityEngine;

namespace GeometryNodes
{
	/// Union, Difference or Intersect of closed meshes (see Csg). Mesh B may hold several parts (join them upstream):
	/// Union merges every overlapping part of A and B, Difference cuts each part of B out of A. Faces keep their
	/// colour and material, so a window cut by a Difference shows the cutter's colour on its reveals.
	[GeoNode("Mesh/Boolean")]
	public class MeshBooleanNode : GeoNode
	{
		public override void Define()
		{
			Setting("Operation", "Difference", "Union", "Difference", "Intersect");
			InGeometry("Mesh A");
			InGeometry("Mesh B");
			OutGeometry("Mesh");
		}

		public override void Run(NodeContext ctx)
		{
			var g = ctx.Geometry("Mesh A");
			var b = ctx.GeometryRead("Mesh B");
			var op = Enum.TryParse<Csg.Operation>(ctx.Setting("Operation"), out var o) ? o : Csg.Operation.Difference;
			if (g.Mesh != null || b?.Mesh != null) g.Mesh = Csg.Apply(g.Mesh, b?.Mesh, op);
			if (op == Csg.Operation.Union && b != null)
			{
				// B's other parts (colliders, points) come along with its solid, as a Join would bring them
				var extras = b.Clone();
				extras.Mesh = null;
				g = Geometry.Join(new[] { g, extras });
			}

			ctx.Set("Mesh", g);
		}
	}
}
