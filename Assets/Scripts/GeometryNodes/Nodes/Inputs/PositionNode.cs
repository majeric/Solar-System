using System.Collections.Generic;
using UnityEngine;

namespace GeometryNodes
{
	[GeoNode("Input/Position")]
	public class PositionNode : GeoNode
	{
		public override void Define() => Out("Position", ValueKind.Vector);
		public override void Run(NodeContext ctx) => ctx.Set("Position", Field.Of(c => c.Geometry?.Positions(c.Domain) ?? new Vector3[c.Count]));
	}
}
