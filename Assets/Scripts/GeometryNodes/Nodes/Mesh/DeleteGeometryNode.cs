using System.Collections.Generic;
using UnityEngine;

namespace GeometryNodes
{
	/// Deletes the selected elements of a domain: points take their faces with them, faces leave orphan points
	/// behind to be dropped
	[GeoNode("Geometry/Delete Geometry")]
	public class DeleteGeometryNode : GeoNode
	{
		public override void Define()
		{
			SettingDomain();
			InGeometry();
			InSelection(); // Which to delete
			OutGeometry();
		}

		public override void Run(NodeContext ctx)
		{
			var g = ctx.Geometry();
			var domain = ctx.SettingDomain();
			var sel = ctx.Field("Selection");
			ctx.Set("Geometry", SeparateGeometryNode.Keep(g, domain, sel, true));
		}
	}
}
