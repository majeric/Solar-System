using System.Collections.Generic;
using UnityEngine;

namespace GeometryNodes
{
	[GeoNode("Input/Normal")]
	public class NormalNode : GeoNode
	{
		public override void Define() => Out("Normal", ValueKind.Vector);
		public override void Run(NodeContext ctx) => ctx.Set("Normal", Field.Of(c => c.Geometry != null ? MeshOps.Normals(c.Geometry, c.Domain) : new Vector3[c.Count]));
	}
}
