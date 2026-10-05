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

		/// Attributes the scatter and the placing node own, which mean something else on what was placed (the ground's
		/// material, the points' facing), and the ones handled above: not carried down
		private static readonly HashSet<string> NotCarried = new() { "color", "id", "material", "normal", "rotation", "uv", "radius" };

		/// An instance's own attributes (Store Named Attribute on instances: an index, a position) onto the points of what
		/// it places, as Blender's Realize Instances does, unless that already has one of the name; internal ones
		/// ("_top_3") stay behind
		private static void CarryAttributes(AttributeSet attrs, int i, Geometry part)
		{
			foreach (var name in attrs.Names)
			{
				if (NotCarried.Contains(name) || name.StartsWith("_"))
				{
					continue;
				}
				var a = attrs.Get(name);
				void Carry(AttributeSet to, int count, params AttributeSet[] others)
				{
					if (count == 0 || to.Has(name))
					{
						return;
					}
					foreach (var o in others)
					{
						if (o.Has(name))
						{
							return;
						}
					}
					var v = Attribute.Blank(a.Kind, count);
					var x = a.Data.GetValue(i);
					for (var k = 0; k < count; k++)
					{
						v.Data.SetValue(x, k);
					}
					to.Set(name, v);
				}

				if (part.Mesh != null)
				{
					Carry(part.Mesh.PointAttrs, part.Mesh.PointCount, part.Mesh.FaceAttrs, part.Mesh.CornerAttrs);
				}
				if (part.Curves != null)
				{
					Carry(part.Curves.PointAttrs, part.Curves.PointCount, part.Curves.SplineAttrs);
				}
				if (part.Points != null)
				{
					Carry(part.Points.Attrs, part.Points.Count);
				}
			}
		}

		public static Geometry Realize(Geometry g, int depth)
		{
			var parts = new List<Geometry> { new() { Mesh = g.Mesh?.Clone(), Points = g.Points?.Clone(), Curves = g.Curves?.Clone() } };
			parts[0].Colliders.AddRange(g.Colliders);
			parts[0].Lights.AddRange(g.Lights);
			parts[0].Anchors.AddRange(g.Anchors);
			if (g.ObjectNames != null)
			{
				parts[0].ObjectNames = new Dictionary<int, string>(g.ObjectNames);
			}
			if (g.ObjectSources != null)
			{
				parts[0].ObjectSources = new Dictionary<int, GeometryGraph>(g.ObjectSources);
			}
			if (g.LodSets != null)
			{
				parts[0].LodSets = new Dictionary<int, LodDistances>(g.LodSets);
			}
			if (g.PartNames != null)
			{
				parts[0].PartNames = new Dictionary<int, string>(g.PartNames);
			}
			var leftover = new InstanceData();
			if (g.Instances != null)
			{
				var colours = g.Instances.Attrs.Get("color")?.Colors();
				var ids = g.Instances.Attrs.Get("id")?.Ints();
				// Each thing instanced is realised once, then copied for each instance (it was realised again for every
				// copy: 1,400 trees, 1,400 times)
				var realised = new Dictionary<int, Geometry>();
				for (var i = 0; i < g.Instances.Count; i++)
				{
					var refIndex = g.Instances.RefIndex[i];
					var r = g.Instances.Refs[refIndex];
					var m = g.Instances.Transforms[i];
					if (!realised.TryGetValue(refIndex, out var source))
					{
						if (r.Geometry != null)
						{
							source = depth < 8 ? Realize(r.Geometry, depth + 1) : r.Geometry;
						}
						else if (r.Mesh != null)
						{
							source = new Geometry { Mesh = ObjectInfoNode.FromMesh(r.Mesh, Matrix4x4.identity) };
						}
						realised[refIndex] = source;
					}

					var part = source?.Clone();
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
						for (var f = 0; f < fa.Length; f++)
						{
							fa[f] = colours[i];
						}
						part.Mesh.FaceAttrs.Set("color", fa);
					}

					if (ids != null && part.Mesh != null)
					{
						var pa = new int[part.Mesh.PointCount];
						for (var p = 0; p < pa.Length; p++)
						{
							pa[p] = ids[i];
						}
						part.Mesh.PointAttrs.Set("id", pa);
					}

					CarryAttributes(g.Instances.Attrs, i, part);
					parts.Add(part);
				}
			}

			var result = Geometry.Join(parts);
			if (leftover.Count > 0)
			{
				result.Instances = leftover;
			}
			return result;
		}
	}
}
