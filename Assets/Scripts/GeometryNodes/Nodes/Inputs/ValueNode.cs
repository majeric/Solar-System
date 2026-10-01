using System.Collections.Generic;
using UnityEngine;

namespace GeometryNodes
{
	[GeoNode("Input/Value")]
	public class ValueNode : GeoNode
	{
		public override void Define()
		{
			InFloat("Value");
			Out("Value", ValueKind.Float);
		}

		public override void Run(NodeContext ctx) => ctx.Set("Value", ctx.Field("Value"));
	}
}
