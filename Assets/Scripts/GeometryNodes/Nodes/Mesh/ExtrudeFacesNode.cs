using System.Collections.Generic;
using UnityEngine;

namespace GeometryNodes
{
	/// Moves the selected faces by Offset x Offset Scale, building side walls. Offset left at zero (unconnected) means
	/// each face's own normal, as Blender's does; a value typed on the node or a link replaces the normals.
	[GeoNode("Mesh/Extrude Faces")]
	public class ExtrudeFacesNode : GeoNode
	{
		public override void Define()
		{
			SettingToggle("Individual", false);
			InGeometry("Mesh");
			InSelection();
			InVector("Offset");
			InFloat("Offset Scale", 1);
			OutGeometry("Mesh");
			Out("Top", ValueKind.Bool);
			Out("Side", ValueKind.Bool);
		}

		public override void Run(NodeContext ctx)
		{
			var g = ctx.Geometry("Mesh");
			var m = g.Mesh;
			if (m != null && m.FaceCount > 0)
			{
				var fc = new FieldContext(g, Domain.Face);
				var sel = ctx.Field("Selection").Bools(fc);
				var scale = ctx.Field("Offset Scale").Floats(fc);
				var set = ctx.IsConnected("Offset") || ctx.Vector("Offset") != Vector3.zero;
				var offset = set ? ctx.Field("Offset").Vectors(fc) : MeshOps.Normals(g, Domain.Face);
				var full = new Vector3[m.FaceCount];
				for (var f = 0; f < full.Length; f++) full[f] = offset[f] * scale[f];
				MeshOps.ExtrudeFaces(m, sel, full, ctx.SettingBool("Individual"), out var top, out var side);
				var tag = "_" + (Data?.id ?? 0);
				m.FaceAttrs.Set("_top" + tag, top);
				m.FaceAttrs.Set("_side" + tag, side);
				ctx.Set("Top", MeshOps.AttributeField("_top" + tag, ValueKind.Bool));
				ctx.Set("Side", MeshOps.AttributeField("_side" + tag, ValueKind.Bool));
			}

			ctx.Set("Mesh", g);
		}
	}
}
