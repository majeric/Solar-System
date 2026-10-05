using UnityEngine;

namespace GeometryNodes
{
	/// A random value per element, hashed from its ID and the Seed. A connected ID is each element's ID; unconnected,
	/// each element's own id (or index) is used, salted by an ID set on the node, so two Random Values with
	/// different IDs draw different numbers (a set ID was ignored: every draw of a plot moved together).
	[GeoNode("Input/Random Value")]
	public class RandomValueNode : GeoNode
	{
		public override void Define()
		{
			Setting("Type", "Float", "Float", "Int", "Vector", "Bool");
			InFloat("Min");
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
			// The editor stores 0 for an untouched ID, so 0 is no salt: graphs that never set one are unchanged
			var salt = idConnected ? 0 : idField.Int();
			var seedField = ctx.Field("Seed");
			var min = ctx.Field("Min");
			var max = ctx.Field("Max");
			var minV = ctx.Field("Min Vector");
			var maxV = ctx.Field("Max Vector");
			var prob = ctx.Field("Probability");
			int[] Ids(FieldContext c)
			{
				if (idConnected)
				{
					return idField.Ints(c);
				}

				var a = c.Geometry?.Attributes(c.Domain)?.Get("id");
				var own = a != null && a.Count == c.Count ? a.Ints() : null;
				if (own != null && salt == 0)
				{
					return own;
				}

				var r = new int[c.Count];
				for (var i = 0; i < r.Length; i++)
				{
					r[i] = own != null ? own[i] : i;
					if (salt != 0)
					{
						r[i] = unchecked((int)GeoRandom.Hash(r[i], salt));
					}
				}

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
						for (var i = 0; i < r.Length; i++)
						{
							r[i] = GeoRandom.Vector(ids[i], seeds[i], lo[i], hi[i]);
						}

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
						for (var i = 0; i < r.Length; i++)
						{
							r[i] = Mathf.FloorToInt(GeoRandom.Range(ids[i], seeds[i], lo[i], hi[i] + 1));
						}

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
						for (var i = 0; i < r.Length; i++)
						{
							r[i] = GeoRandom.Value(ids[i], seeds[i]) < p[i];
						}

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
						for (var i = 0; i < r.Length; i++)
						{
							r[i] = GeoRandom.Range(ids[i], seeds[i], lo[i], hi[i]);
						}

						return r;
					}));
					break;
			}
		}
	}
}
