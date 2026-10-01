using System.Collections.Generic;
using UnityEngine;

namespace GeometryNodes
{
	[GeoNode("Input/Boolean")]
	public class BooleanNode : GeoNode
	{
		public override void Define()
		{
			InBool("Value");
			Out("Value", ValueKind.Bool);
		}

		public override void Run(NodeContext ctx) => ctx.Set("Value", ctx.Field("Value"));
	}
}
