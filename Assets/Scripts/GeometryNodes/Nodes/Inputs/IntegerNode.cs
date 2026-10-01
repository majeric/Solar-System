using System.Collections.Generic;
using UnityEngine;

namespace GeometryNodes
{
	[GeoNode("Input/Integer")]
	public class IntegerNode : GeoNode
	{
		public override void Define()
		{
			InInt("Value");
			Out("Value", ValueKind.Int);
		}

		public override void Run(NodeContext ctx) => ctx.Set("Value", ctx.Field("Value"));
	}
}
