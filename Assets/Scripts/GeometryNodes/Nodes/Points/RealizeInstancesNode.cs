using System.Collections.Generic;
using UnityEngine;

namespace GeometryNodes
{
	/// Bakes instances into real mesh, points and curves (prefab instances stay as they are)
	[GeoNode("Point/Realize Instances")]
	public class RealizeInstancesNode : GeoNode
	{
		public override void Define()
		{
			InGeometry();
			OutGeometry();
		}

		public override void Run(NodeContext ctx)
		{
			ctx.Set("Geometry", Realize(ctx.GeometryRead(), 0));
		}

		public static Geometry Realize(Geometry g, int depth)
		{
			var parts = new List<Geometry> { new() { Mesh = g.Mesh?.Clone(), Points = g.Points?.Clone(), Curves = g.Curves?.Clone() } };
			parts[0].Colliders.AddRange(g.Colliders);
			parts[0].Lights.AddRange(g.Lights);
			var leftover = new InstanceData();
			if (g.Instances != null)
			{
				var colours = g.Instances.Attrs.Get("color")?.Colors();
				var ids = g.Instances.Attrs.Get("id")?.Ints();
				for (var i = 0; i < g.Instances.Count; i++)
				{
					var r = g.Instances.Refs[g.Instances.RefIndex[i]];
					var m = g.Instances.Transforms[i];
					Geometry part = null;
					if (r.Geometry != null) part = depth < 8 ? Realize(r.Geometry, depth + 1) : r.Geometry.Clone();
					else if (r.Mesh != null) part = new Geometry { Mesh = ObjectInfoNode.FromMesh(r.Mesh, Matrix4x4.identity) };
					if (part == null)
					{
						var k = leftover.AddRef(r);
						leftover.Add(k, m);
						continue;
					}

					part.Transform(m);
					// An instance's colour paints what it instanced, unless that already has its own
					if (colours != null && part.Mesh != null && !part.Mesh.FaceAttrs.Has("color") && !part.Mesh.PointAttrs.Has("color"))
					{
						var fa = new Color[part.Mesh.FaceCount];
						for (var f = 0; f < fa.Length; f++) fa[f] = colours[i];
						part.Mesh.FaceAttrs.Set("color", fa);
					}

					if (ids != null && part.Mesh != null)
					{
						var pa = new int[part.Mesh.PointCount];
						for (var p = 0; p < pa.Length; p++) pa[p] = ids[i];
						part.Mesh.PointAttrs.Set("id", pa);
					}

					parts.Add(part);
				}
			}

			var result = Geometry.Join(parts);
			if (leftover.Count > 0) result.Instances = leftover;
			return result;
		}
	}
}
