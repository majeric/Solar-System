using System.Collections.Generic;
using UnityEngine;

namespace GeometryNodes
{
	/// The "id" attribute when the geometry has one (scattered points keep theirs through instancing), else the index
	[GeoNode("Input/ID")]
	public class IdNode : GeoNode
	{
		public override void Define() => Out("ID", ValueKind.Int);

		public override void Run(NodeContext ctx) => ctx.Set("ID", Field.Of(c =>
		{
			var a = c.Geometry?.Attributes(c.Domain)?.Get("id");
			if (a != null && a.Count == c.Count) return a.Ints();
			var r = new int[c.Count];
			for (var i = 0; i < r.Length; i++) r[i] = i;
			return r;
		}));
	}
}
