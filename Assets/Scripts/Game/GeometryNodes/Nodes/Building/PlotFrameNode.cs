using UnityEngine;
using GeometryNodes;

namespace Heliopause.GeometryNodes
{
	/// A plot's frame, for building something at the origin and setting it on the plot: its Centre (at the plot's
	/// height), the Rotation that turns +Z to face its front (Y, degrees), and its Width (along the front) and Depth.
	/// The front faces the nearest of Face Towards' curves (the paths) when connected, else +Z. Plot: a region's
	/// outline (For Each Region's Region) or any footprint curve.
	[GeoNode("Building/Plot Frame")]
	public class PlotFrameNode : GeoNode
	{
		public override void Define()
		{
			InGeometry("Plot");
			InGeometry("Face Towards");
			Out("Centre", ValueKind.Vector);
			Out("Rotation", ValueKind.Vector);
			Out("Width", ValueKind.Float);
			Out("Depth", ValueKind.Float);
		}

		public override void Run(NodeContext ctx)
		{
			var plot = ctx.GeometryRead("Plot");
			var outlines = BuildingOps.Outlines(plot);
			var centre = Vector3.zero;
			var front = Vector2.up;
			float width = 0, depth = 0;
			if (outlines.Count > 0)
			{
				var poly = outlines[0];
				var c = RoofOps.Centre(poly);
				var towards = ctx.GeometryRead("Face Towards").Curves;
				if (towards != null && towards.PointCount > 1)
				{
					front = DoorsNode.Towards(towards, c, front);
				}
				var side = new Vector2(front.y, -front.x);
				float s0 = float.MaxValue, s1 = float.MinValue, f0 = float.MaxValue, f1 = float.MinValue;
				foreach (var p in poly)
				{
					var d = p - c;
					s0 = Mathf.Min(s0, Vector2.Dot(d, side));
					s1 = Mathf.Max(s1, Vector2.Dot(d, side));
					f0 = Mathf.Min(f0, Vector2.Dot(d, front));
					f1 = Mathf.Max(f1, Vector2.Dot(d, front));
				}

				width = s1 - s0;
				depth = f1 - f0;
				var mid = c + side * (s0 + s1) / 2 + front * (f0 + f1) / 2;
				var y = 0f;
				var points = plot.Curves.Positions;
				for (var i = 0; i < points.Count; i++)
				{
					y += points[i].y;
				}
				centre = new Vector3(mid.x, points.Count > 0 ? y / points.Count : 0, mid.y);
			}

			ctx.Set("Centre", centre);
			ctx.Set("Rotation", new Vector3(0, Mathf.Atan2(front.x, front.y) * Mathf.Rad2Deg, 0));
			ctx.Set("Width", width);
			ctx.Set("Depth", depth);
		}
	}
}
