using System.Collections.Generic;
using UnityEngine;

namespace GeometryNodes
{
	/// Splits a mesh's faces (or a point cloud's points) into one instance per Group ID, as Blender's Split to Instances:
	/// each group's geometry stays where it was and its instance sits at the origin. With Reset to Origin on, each piece
	/// is moved so the middle of its points (their mean) is at the origin instead: what separating the pieces into
	/// objects, setting each origin to its geometry and reading them with Collection Info's Reset Children gives in
	/// Blender, for a stack of generated variants to pick from. Group ID out is each instance's group.
	[GeoNode("Geometry/Split to Instances")]
	public class SplitToInstancesNode : GeoNode
	{
		public override void Define()
		{
			Setting("Domain", "Face", "Face", "Point");
			SettingToggle("Reset to Origin", false);
			InGeometry();
			InSelection();
			InInt("Group ID");
			OutGeometry("Instances");
			Out("Group ID", ValueKind.Int);
		}

		public override void Run(NodeContext ctx)
		{
			var g = ctx.GeometryRead();
			var faces = ctx.Setting("Domain") != "Point";
			var reset = ctx.Setting("Reset to Origin") == "true";
			var count = faces ? g.Mesh?.FaceCount ?? 0 : g.Points?.Count ?? 0;
			var fc = new FieldContext(g, faces ? Domain.Face : Domain.Point, count);
			var sel = ctx.Field("Selection").Bools(fc);
			var ids = ctx.Field("Group ID").Ints(fc);
			var groups = new SortedDictionary<int, List<int>>();
			for (var i = 0; i < count; i++)
			{
				if (!sel[i])
				{
					continue;
				}
				if (!groups.TryGetValue(ids[i], out var list))
				{
					groups[ids[i]] = list = new List<int>();
				}
				list.Add(i);
			}

			var result = new InstanceData();
			var groupIds = new List<int>();
			foreach (var kv in groups)
			{
				var piece = new Geometry();
				if (faces)
				{
					var keep = new bool[count];
					foreach (var f in kv.Value)
					{
						keep[f] = true;
					}
					piece.Mesh = g.Mesh.KeepFaces(keep);
				}
				else
				{
					piece.Points = new PointCloud();
					foreach (var p in kv.Value)
					{
						piece.Points.Add(g.Points.Positions[p]);
					}
					piece.Points.Attrs.CopyFrom(g.Points.Attrs, kv.Value);
				}

				if (reset)
				{
					var positions = MeshOps.PointList(piece);
					var mean = Vector3.zero;
					foreach (var p in positions)
					{
						mean += p;
					}
					if (positions.Count > 0)
					{
						piece.Transform(Matrix4x4.Translate(-mean / positions.Count));
					}
				}

				result.Add(result.AddRef(new InstanceRef { Geometry = piece, Name = "Piece " + kv.Key }), Matrix4x4.identity);
				groupIds.Add(kv.Key);
			}

			result.Attrs.Set("_group_" + Data.id, groupIds.ToArray());
			ctx.Set("Instances", new Geometry { Instances = result });
			ctx.Set("Group ID", MeshOps.AttributeField("_group_" + Data.id, ValueKind.Int));
		}
	}
}
