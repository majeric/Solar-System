using System.Collections.Generic;
using UnityEngine;

namespace GeometryNodes
{
	[GeoNode("Input/Index")]
	public class IndexNode : GeoNode
	{
		public override void Define() => Out("Index", ValueKind.Int);

		public override void Run(NodeContext ctx) => ctx.Set("Index", Field.Of(c =>
		{
			var r = new int[c.Count];
			for (var i = 0; i < r.Length; i++) r[i] = i;
			return r;
		}));
	}
}
