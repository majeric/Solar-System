using System.Collections.Generic;
using UnityEngine;

namespace GeometryNodes
{
	/// Extrudes edges into walls, as Blender's Extrude Mesh in Edges mode: each edge whose two points are selected
	/// gets a quad down to copies of its points moved by Offset x Offset Scale (fields on the points, so neighbouring
	/// walls share their bottom points). Boundary Only takes just the open rim (edges with one face), which hangs a
	/// skirt or cliff under a surface. Walls take the attributes of the face beside them and face the same way. Top
	/// marks the new points, Side the new faces.
	[GeoNode("Mesh/Extrude Edges")]
	public class ExtrudeEdgesNode : GeoNode
	{
		public override void Define()
		{
			SettingToggle("Boundary Only", true);
			InGeometry("Mesh");
			InSelection();
			InVector("Offset", new Vector3(0, 1, 0));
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
				var pc = new FieldContext(g, Domain.Point);
				var sel = ctx.Field("Selection").Bools(pc);
				var offset = ctx.Field("Offset").Vectors(pc);
				var scale = ctx.Field("Offset Scale").Floats(pc);
				var moved = new Vector3[m.PointCount];
				for (var p = 0; p < moved.Length; p++)
				{
					moved[p] = offset[p] * scale[p];
				}
				Extrude(m, sel, moved, ctx.SettingBool("Boundary Only"), out var top, out var side);
				var tag = "_" + (Data?.id ?? 0);
				m.PointAttrs.Set("_top" + tag, top);
				m.FaceAttrs.Set("_side" + tag, side);
				ctx.Set("Top", MeshOps.AttributeField("_top" + tag, ValueKind.Bool));
				ctx.Set("Side", MeshOps.AttributeField("_side" + tag, ValueKind.Bool));
			}

			ctx.Set("Mesh", g);
		}

		public static void Extrude(MeshData m, bool[] selected, Vector3[] offset, bool boundaryOnly, out bool[] top, out bool[] side)
		{
			var edges = m.Edges();
			var map = new Dictionary<int, int>();
			var walls = new List<int>();
			foreach (var e in edges)
			{
				var (a, b) = e.Key;
				if (!selected[a] || !selected[b] || (boundaryOnly && e.Value.Count != 1))
				{
					continue;
				}
				var f = e.Value[0];

				// The face runs a -> b or b -> a; the wall runs the other way along it so it faces the same side
				var n = m.FaceSize[f];
				var from = a;
				var to = b;
				for (var i = 0; i < n; i++)
				{
					if (m.Corner(f, i) == b && m.Corner(f, (i + 1) % n) == a)
					{
						from = b;
						to = a;
						break;
					}
				}

				var q = m.AddFace(to, from, Moved(m, map, from, offset), Moved(m, map, to, offset));
				MeshOps.CopyFaceAttrs(m, f, q);
				walls.Add(q);
			}

			top = new bool[m.PointCount];
			foreach (var p in map.Values)
			{
				top[p] = true;
			}
			side = new bool[m.FaceCount];
			foreach (var f in walls)
			{
				side[f] = true;
			}
		}

		private static int Moved(MeshData m, Dictionary<int, int> map, int p, Vector3[] offset)
		{
			if (map.TryGetValue(p, out var q))
			{
				return q;
			}
			q = m.AddPoint(m.Positions[p] + offset[p]);
			MeshOps.CopyPointAttrs(m, p, q);
			map[p] = q;
			return q;
		}
	}
}
