using System.Collections.Generic;
using UnityEngine;

namespace GeometryNodes
{
	[GeoNode("Input/Random Value")]
	public class RandomValueNode : GeoNode
	{
		public override void Define()
		{
			Setting("Type", "Float", "Float", "Int", "Vector", "Bool");
			InFloat("Min", 0);
			InFloat("Max", 1);
			InVector("Min Vector", Vector3.zero);
			InVector("Max Vector", Vector3.one);
			InFloat("Probability", 0.5f);
			InInt("ID");
			InInt("Seed");
			Out("Value", ValueKind.Float);
		}

		public override void Configure()
		{
			var type = Data?.GetSetting("Type", "Float") ?? "Float";
			Output("Value").Kind = type == "Vector" ? ValueKind.Vector : type == "Int" ? ValueKind.Int : type == "Bool" ? ValueKind.Bool : ValueKind.Float;
		}

		public override void Run(NodeContext ctx)
		{
			var type = ctx.Setting("Type");
			var idConnected = ctx.IsConnected("ID");
			var idField = ctx.Field("ID");
			var seedField = ctx.Field("Seed");
			var min = ctx.Field("Min");
			var max = ctx.Field("Max");
			var minV = ctx.Field("Min Vector");
			var maxV = ctx.Field("Max Vector");
			var prob = ctx.Field("Probability");
			int[] Ids(FieldContext c)
			{
				if (idConnected) return idField.Ints(c);
				var a = c.Geometry?.Attributes(c.Domain)?.Get("id");
				if (a != null && a.Count == c.Count) return a.Ints();
				var r = new int[c.Count];
				for (var i = 0; i < r.Length; i++) r[i] = i;
				return r;
			}

			switch (type)
			{
				case "Vector":
					ctx.Set("Value", Field.Of(c =>
					{
						var ids = Ids(c);
						var seeds = seedField.Ints(c);
						var lo = minV.Vectors(c);
						var hi = maxV.Vectors(c);
						var r = new Vector3[c.Count];
						for (var i = 0; i < r.Length; i++) r[i] = GeoRandom.Vector(ids[i], seeds[i], lo[i], hi[i]);
						return r;
					}));
					break;
				case "Int":
					ctx.Set("Value", Field.Of(c =>
					{
						var ids = Ids(c);
						var seeds = seedField.Ints(c);
						var lo = min.Floats(c);
						var hi = max.Floats(c);
						var r = new int[c.Count];
						for (var i = 0; i < r.Length; i++) r[i] = Mathf.FloorToInt(GeoRandom.Range(ids[i], seeds[i], lo[i], hi[i] + 1));
						return r;
					}));
					break;
				case "Bool":
					ctx.Set("Value", Field.Of(c =>
					{
						var ids = Ids(c);
						var seeds = seedField.Ints(c);
						var p = prob.Floats(c);
						var r = new bool[c.Count];
						for (var i = 0; i < r.Length; i++) r[i] = GeoRandom.Value(ids[i], seeds[i]) < p[i];
						return r;
					}));
					break;
				default:
					ctx.Set("Value", Field.Of(c =>
					{
						var ids = Ids(c);
						var seeds = seedField.Ints(c);
						var lo = min.Floats(c);
						var hi = max.Floats(c);
						var r = new float[c.Count];
						for (var i = 0; i < r.Length; i++) r[i] = GeoRandom.Range(ids[i], seeds[i], lo[i], hi[i]);
						return r;
					}));
					break;
			}
		}
	}
}
