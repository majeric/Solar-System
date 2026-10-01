using System.Collections.Generic;
using UnityEngine;

namespace GeometryNodes
{
	[GeoNode("Input/Vector")]
	public class VectorNode : GeoNode
	{
		public override void Define()
		{
			InVector("Value");
			Out("Value", ValueKind.Vector);
		}

		public override void Run(NodeContext ctx) => ctx.Set("Value", ctx.Field("Value"));
	}
}
