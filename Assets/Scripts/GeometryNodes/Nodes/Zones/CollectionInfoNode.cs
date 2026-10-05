using System.Collections.Generic;
using UnityEngine;

namespace GeometryNodes
{
	/// A small collection of project meshes or prefabs as instances (one per object set, at the origin), and Pick:
	/// a weighted random index per element for Instance on Points' Instance Index with Pick Instance on. The
	/// index counts only the objects set, in order, so it matches the instances.
	[GeoNode("Input/Collection Info")]
	public class CollectionInfoNode : GeoNode
	{
		public override void Define()
		{
			Setting("Count", "2", "1", "2", "3", "4", "5", "6", "7", "8");
			InInt("ID");
			InInt("Seed");
			OutGeometry("Instances");
			Out("Pick", ValueKind.Int);
		}

		public override void Configure()
		{
			var count = Count(Data?.GetSetting("Count", "2") ?? "2");
			for (var i = 1; i <= count; i++)
			{
				InObject("Object " + i);
			}
			for (var i = 1; i <= count; i++)
			{
				InFloat("Weight " + i, 1);
			}
		}

		private static int Count(string s) => int.TryParse(s, out var n) ? Mathf.Clamp(n, 1, 8) : 2;

		public override void Run(NodeContext ctx)
		{
			var count = Count(ctx.Setting("Count"));
			var instances = new InstanceData();
			var weights = new List<float>();
			for (var i = 1; i <= count; i++)
			{
				InstanceRef r = null;
				var o = ctx.Object("Object " + i);
				if (o is Mesh mesh)
				{
					r = new InstanceRef { Mesh = mesh };
				}
				else if (o is GameObject go)
				{
					r = new InstanceRef { Prefab = go };
				}
				if (r == null)
				{
					continue;
				}
				instances.Add(instances.AddRef(r), Matrix4x4.identity);
				weights.Add(Mathf.Max(0, ctx.Float("Weight " + i)));
			}

			ctx.Set("Instances", instances.Count > 0 ? new Geometry { Instances = instances } : Geometry.Empty);

			// Cumulative weights; all zero picks evenly
			var total = 0f;
			foreach (var w in weights)
			{
				total += w;
			}
			var cumulative = new float[weights.Count];
			var sum = 0f;
			for (var k = 0; k < cumulative.Length; k++)
			{
				sum += total > 0 ? weights[k] : 1;
				cumulative[k] = sum;
			}

			var idConnected = ctx.IsConnected("ID");
			var idField = ctx.Field("ID");
			var seedField = ctx.Field("Seed");
			ctx.Set("Pick", Field.Of(c =>
			{
				var r = new int[c.Count];
				if (cumulative.Length < 2)
				{
					return r;
				}
				var ids = idConnected ? idField.Ints(c) : null;
				if (ids == null)
				{
					var a = c.Geometry?.Attributes(c.Domain)?.Get("id");
					if (a != null && a.Count == c.Count)
					{
						ids = a.Ints();
					}
				}

				var seeds = seedField.Ints(c);
				var span = cumulative[cumulative.Length - 1];
				for (var i = 0; i < r.Length; i++)
				{
					var x = GeoRandom.Value(ids != null ? ids[i] : i, seeds[i], 11) * span;
					var k = 0;
					while (k < cumulative.Length - 1 && x >= cumulative[k])
					{
						k++;
					}
					r[i] = k;
				}

				return r;
			}));
		}
	}
}
