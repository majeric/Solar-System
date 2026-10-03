using System.Collections.Generic;
using UnityEngine;

namespace GeometryNodes
{
	/// Adds real point lights to the geometry (the game allows no fake glows): one at Position, or one per point
	/// offset by Position (lamps along a path). They follow Transform and instancing, and GeometryOutput builds
	/// each as a Light. In "At Points" the other inputs are fields read per point.
	[GeoNode("Geometry/Point Light")]
	public class PointLightNode : GeoNode
	{
		public static readonly Color WarmWhite = new(1f, 0.85f, 0.6f);

		public override void Define()
		{
			Setting("Mode", "Single", "Single", "At Points");
			SettingToggle("Shadows", false);
			InGeometry();
			InSelection();
			InVector("Position");
			InColor("Color", WarmWhite);
			InFloat("Range", 10);
			InFloat("Intensity", 1);
			OutGeometry();
		}

		public override void Run(NodeContext ctx)
		{
			var g = ctx.Geometry();
			var shadows = ctx.SettingBool("Shadows");
			var label = string.IsNullOrEmpty(Data?.label) ? "Light" : Data.label;
			var place = ctx.Evaluator?.Place;
			var group = string.IsNullOrEmpty(place) ? label : place + "/" + label;
			if (ctx.Setting("Mode") != "At Points")
			{
				g.Lights.Add(new PointLightData(ctx.Vector("Position"), ctx.Color("Color"), ctx.Float("Range"), ctx.Float("Intensity"), shadows, group));
				ctx.Set("Geometry", g);
				return;
			}

			var list = MeshOps.PointList(g);
			var domain = list != null ? Domain.Point : Domain.Instance;
			var positions = list != null ? list.ToArray() : g.Positions(Domain.Instance);
			var fc = new FieldContext(g, domain, positions.Length);
			var sel = ctx.Field("Selection").Bools(fc);
			var offset = ctx.Field("Position").Vectors(fc);
			var colour = ctx.Field("Color").Colors(fc);
			var range = ctx.Field("Range").Floats(fc);
			var intensity = ctx.Field("Intensity").Floats(fc);
			for (var i = 0; i < positions.Length; i++)
			{
				if (!sel[i]) continue;
				g.Lights.Add(new PointLightData(positions[i] + offset[i], colour[i], range[i], intensity[i], shadows, group));
			}

			ctx.Set("Geometry", g);
		}
	}
}
