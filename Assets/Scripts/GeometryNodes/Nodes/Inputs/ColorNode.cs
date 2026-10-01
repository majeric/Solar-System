using System.Collections.Generic;
using UnityEngine;

namespace GeometryNodes
{
	[GeoNode("Input/Color")]
	public class ColorNode : GeoNode
	{
		public override void Define()
		{
			InColor("Value", Color.white);
			Out("Value", ValueKind.Color);
		}

		public override void Run(NodeContext ctx) => ctx.Set("Value", ctx.Field("Value"));
	}
}
