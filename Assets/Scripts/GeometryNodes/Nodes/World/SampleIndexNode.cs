using System;
using UnityEngine;

namespace GeometryNodes
{
	/// Reads a field on another geometry at given indices: Value is evaluated on the target's domain when the node
	/// runs, Index (defaulting to each element's own index) on the geometry doing the reading. Out-of-range indices
	/// are clamped to the ends.
	[GeoNode("Sample/Sample Index")]
	public class SampleIndexNode : GeoNode
	{
		public override void Define()
		{
			Setting("Data Type", "Float", "Float", "Int", "Bool", "Vector", "Color");
			SettingDomain();
			InGeometry();
			In("Value", ValueKind.Float);
			InInt("Index");
			Out("Value", ValueKind.Float);
		}

		public override void Configure()
		{
			var kind = NamedAttributeNode.Kind(Data?.GetSetting("Data Type", "Float") ?? "Float");
			Input("Value").Kind = kind;
			Input("Value").Default = Field.Default(kind).Constant;
			Output("Value").Kind = kind;
		}

		public override void Run(NodeContext ctx)
		{
			var target = ctx.GeometryRead();
			var domain = ctx.SettingDomain();
			var kind = NamedAttributeNode.Kind(ctx.Setting("Data Type"));
			var value = ctx.Field("Value");
			var indexConnected = ctx.IsConnected("Index");
			var index = ctx.Field("Index");

			Array values = null;
			T[] Pick<T>(FieldContext c)
			{
				values ??= Conv.To(kind, value.Eval(new FieldContext(target, domain)));
				var v = (T[])values;
				var r = new T[c.Count];
				if (v.Length == 0)
				{
					return r;
				}
				var idx = indexConnected ? index.Ints(c) : null;
				for (var i = 0; i < r.Length; i++)
				{
					var k = idx != null && i < idx.Length ? idx[i] : i;
					r[i] = v[Mathf.Clamp(k, 0, v.Length - 1)];
				}

				return r;
			}

			switch (kind)
			{
				case ValueKind.Int: ctx.Set("Value", Field.Of(c => Pick<int>(c))); break;
				case ValueKind.Bool: ctx.Set("Value", Field.Of(c => Pick<bool>(c))); break;
				case ValueKind.Vector: ctx.Set("Value", Field.Of(c => Pick<Vector3>(c))); break;
				case ValueKind.Color: ctx.Set("Value", Field.Of(c => Pick<Color>(c))); break;
				default: ctx.Set("Value", Field.Of(c => Pick<float>(c))); break;
			}
		}
	}
}
