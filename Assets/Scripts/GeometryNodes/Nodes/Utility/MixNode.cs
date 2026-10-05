using UnityEngine;

namespace GeometryNodes
{
	/// Mixes two values by a factor: floats, vectors or colours (the setting picks the kind)
	[GeoNode("Utility/Mix")]
	public class MixNode : GeoNode
	{
		public override void Define()
		{
			Setting("Type", "Float", "Float", "Vector", "Color");
			InFloat("Factor", 0.5f);
			In("A", ValueKind.Float);
			In("B", ValueKind.Float, 1f);
			Out("Result", ValueKind.Float);
		}

		public override void Configure()
		{
			var kind = NamedAttributeNode.Kind(Data?.GetSetting("Type", "Float") ?? "Float");
			Input("A").Kind = kind;
			Input("B").Kind = kind;
			Input("A").Default = kind == ValueKind.Color ? Color.black : Field.Default(kind).Constant;
			Input("B").Default = kind == ValueKind.Vector ? Vector3.one : kind == ValueKind.Color ? Color.white : 1f;
			Output("Result").Kind = kind;
		}

		public override void Run(NodeContext ctx)
		{
			var kind = NamedAttributeNode.Kind(ctx.Setting("Type"));
			var t = ctx.Field("Factor");
			var a = ctx.Field("A");
			var b = ctx.Field("B");
			switch (kind)
			{
				case ValueKind.Vector:
					ctx.Set("Result", Field.Of(c =>
					{
						var f = t.Floats(c);
						var x = a.Vectors(c);
						var y = b.Vectors(c);
						var r = new Vector3[c.Count];
						for (var i = 0; i < r.Length; i++)
						{
							r[i] = Vector3.LerpUnclamped(x[i], y[i], f[i]);
						}
						return r;
					}));
					break;
				case ValueKind.Color:
					ctx.Set("Result", Field.Of(c =>
					{
						var f = t.Floats(c);
						var x = a.Colors(c);
						var y = b.Colors(c);
						var r = new Color[c.Count];
						for (var i = 0; i < r.Length; i++)
						{
							r[i] = Color.LerpUnclamped(x[i], y[i], f[i]);
						}
						return r;
					}));
					break;
				default:
					ctx.Set("Result", Field.Map(t, a, b, (f, x, y) => x + (y - x) * f));
					break;
			}
		}
	}
}
