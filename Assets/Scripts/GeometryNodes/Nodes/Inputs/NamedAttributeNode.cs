using System.Collections.Generic;
using UnityEngine;

namespace GeometryNodes
{
	[GeoNode("Input/Named Attribute")]
	public class NamedAttributeNode : GeoNode
	{
		public override void Define()
		{
			Setting("Type", "Float", "Float", "Int", "Bool", "Vector", "Color");
			InString("Name");
			Out("Attribute", ValueKind.Float);
			Out("Exists", ValueKind.Bool);
		}

		public override void Configure()
		{
			var kind = Kind(Data?.GetSetting("Type", "Float") ?? "Float");
			Output("Attribute").Kind = kind;
		}

		public static ValueKind Kind(string s) => System.Enum.TryParse<ValueKind>(s, out var k) ? k : ValueKind.Float;

		public override void Run(NodeContext ctx)
		{
			var name = ctx.String("Name");
			var kind = Kind(ctx.Setting("Type"));
			ctx.Set("Attribute", MeshOps.AttributeField(name, kind));
			ctx.Set("Exists", Field.Of(c =>
			{
				var has = c.Geometry?.Attributes(c.Domain)?.Has(name) ?? false;
				var r = new bool[c.Count];
				for (var i = 0; i < r.Length; i++) r[i] = has;
				return r;
			}));
		}
	}
}
