using System;
using UnityEngine;

namespace GeometryNodes
{
	/// Picks one of two inputs per element (any kind: the setting picks the port type)
	[GeoNode("Utility/Switch")]
	public class SwitchNode : GeoNode
	{
		public override void Define()
		{
			Setting("Type", "Float", "Float", "Int", "Bool", "Vector", "Color", "String", "Geometry", "Object");
			InBool("Switch");
			In("False", ValueKind.Float);
			In("True", ValueKind.Float);
			Out("Output", ValueKind.Float);
		}

		public override void Configure()
		{
			var kind = NamedAttributeNode.Kind(Data?.GetSetting("Type", "Float") ?? "Float");
			Input("False").Kind = kind;
			Input("True").Kind = kind;
			Input("False").Default = Field.Default(kind).Constant;
			Input("True").Default = Field.Default(kind).Constant;
			Output("Output").Kind = kind;
		}

		public override void Run(NodeContext ctx)
		{
			var kind = NamedAttributeNode.Kind(ctx.Setting("Type"));
			var sw = ctx.Field("Switch");
			if (kind == ValueKind.Geometry || kind == ValueKind.Object || kind == ValueKind.String || sw.IsConstant)
			{
				var on = sw.Bool();
				ctx.Set("Output", kind == ValueKind.Geometry ? (object)ctx.GeometryRead(on ? "True" : "False") : ctx.Field(on ? "True" : "False"));
				return;
			}

			var a = ctx.Field("False");
			var b = ctx.Field("True");
			ctx.Set("Output", new Field[] { a, b }.Length > 0 ? Pick(kind, sw, a, b) : a);
		}

		private static Field Pick(ValueKind kind, Field sw, Field a, Field b)
		{
			switch (kind)
			{
				case ValueKind.Vector: return Field.Of(c => Choose(sw.Bools(c), a.Vectors(c), b.Vectors(c)));
				case ValueKind.Color: return Field.Of(c => Choose(sw.Bools(c), a.Colors(c), b.Colors(c)));
				case ValueKind.Int: return Field.Of(c => Choose(sw.Bools(c), a.Ints(c), b.Ints(c)));
				case ValueKind.Bool: return Field.Of(c => Choose(sw.Bools(c), a.Bools(c), b.Bools(c)));
				default: return Field.Of(c => Choose(sw.Bools(c), a.Floats(c), b.Floats(c)));
			}
		}

		private static T[] Choose<T>(bool[] s, T[] a, T[] b)
		{
			var r = new T[s.Length];
			for (var i = 0; i < r.Length; i++) r[i] = s[i] ? b[i] : a[i];
			return r;
		}
	}
}
