using System.Collections.Generic;
using UnityEngine;

namespace GeometryNodes
{
	[GeoNode("Input/String")]
	public class StringNode : GeoNode
	{
		public override void Define()
		{
			InString("Value");
			Out("Value", ValueKind.String);
		}

		public override void Run(NodeContext ctx) => ctx.Set("Value", ctx.Field("Value"));
	}
}
