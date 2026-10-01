using System.Collections.Generic;
using UnityEngine;

namespace GeometryNodes
{
	/// Moves, turns and scales each instance about its own origin (or in its parent's frame with Local off)
	[GeoNode("Point/Transform Instances")]
	public class TransformInstancesNode : GeoNode
	{
		public override void Define()
		{
			InGeometry("Instances");
			InSelection();
			InVector("Translation");
			InVector("Rotation");
			InVector("Scale", Vector3.one);
			InBool("Local Space", true);
			OutGeometry("Instances");
		}

		public override void Run(NodeContext ctx)
		{
			var g = ctx.Geometry("Instances");
			var inst = g.Instances;
			if (inst != null && inst.Count > 0)
			{
				var fc = new FieldContext(g, Domain.Instance);
				var sel = ctx.Field("Selection").Bools(fc);
				var t = ctx.Field("Translation").Vectors(fc);
				var r = ctx.Field("Rotation").Vectors(fc);
				var s = ctx.Field("Scale").Vectors(fc);
				var local = ctx.Bool("Local Space");
				for (var i = 0; i < inst.Count; i++)
				{
					if (!sel[i]) continue;
					var m = Matrix4x4.TRS(t[i], Quaternion.Euler(r[i]), s[i]);
					inst.Transforms[i] = local ? inst.Transforms[i] * m : m * inst.Transforms[i];
				}
			}

			ctx.Set("Instances", g);
		}
	}
}
