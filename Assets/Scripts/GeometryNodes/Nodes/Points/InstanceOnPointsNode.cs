using System.Collections.Generic;
using UnityEngine;

namespace GeometryNodes
{
	/// An instance of the Instance geometry (or a project mesh or prefab) at every point. Rotation is Euler
	/// degrees; with Pick Instance the Instance geometry's own instances are picked by Instance Index.
	[GeoNode("Point/Instance on Points")]
	public class InstanceOnPointsNode : GeoNode
	{
		public override void Define()
		{
			InGeometry("Points");
			InSelection();
			InGeometry("Instance");
			InObject("Object");
			InBool("Pick Instance");
			InInt("Instance Index");
			InVector("Rotation");
			InVector("Scale", Vector3.one);
			OutGeometry("Instances");
		}

		public override void Run(NodeContext ctx)
		{
			var points = ctx.GeometryRead("Points");
			var instance = ctx.GeometryRead("Instance");
			var obj = ctx.Object("Object");
			var result = new InstanceData();
			var list = MeshOps.PointList(points);
			var fromInstances = list == null && points.Instances != null && points.Instances.Count > 0;
			var count = list?.Count ?? (fromInstances ? points.Instances.Count : 0);
			var domain = fromInstances ? Domain.Instance : Domain.Point;
			var fc = new FieldContext(points, domain, count);
			var sel = ctx.Field("Selection").Bools(fc);
			var rotConnected = ctx.IsConnected("Rotation");
			var rot = ctx.Field("Rotation").Vectors(fc);
			var scale = ctx.Field("Scale").Vectors(fc);
			var pick = ctx.Bool("Pick Instance") && instance.Instances != null && instance.Instances.Count > 0;
			var index = pick ? ctx.Field("Instance Index").Ints(fc) : null;
			var pointRotation = !rotConnected ? points.Attributes(domain)?.Get("rotation")?.Vectors() : null;
			var sourceAttrs = points.Attributes(domain);

			var refIndex = -1;
			if (!pick)
			{
				InstanceRef r = null;
				if (obj is Mesh mesh) r = new InstanceRef { Mesh = mesh };
				else if (obj is GameObject go) r = new InstanceRef { Prefab = go };
				else if (!instance.IsEmpty) r = new InstanceRef { Geometry = instance };
				if (r != null) refIndex = result.AddRef(r);
			}

			var kept = new List<int>();
			for (var i = 0; i < count; i++)
			{
				if (!sel[i]) continue;
				var position = fromInstances ? (Vector3)points.Instances.Transforms[i].GetColumn(3) : list[i];
				var euler = rot[i] + (pointRotation != null ? pointRotation[i] : Vector3.zero);
				var m = Matrix4x4.TRS(position, Quaternion.Euler(euler), scale[i]);
				if (pick)
				{
					var src = instance.Instances;
					var k = ((index[i] % src.Count) + src.Count) % src.Count;
					var r = result.AddRef(src.Refs[src.RefIndex[k]]);
					result.Add(r, m * src.Transforms[k]);
				}
				else if (refIndex >= 0)
				{
					result.Add(refIndex, m);
				}
				else continue;

				kept.Add(i);
			}

			if (sourceAttrs != null) result.Attrs.CopyFrom(sourceAttrs, kept);
			ctx.Set("Instances", new Geometry { Instances = result });
		}
	}
}
