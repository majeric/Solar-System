using System.Collections.Generic;
using UnityEngine;

namespace GeometryNodes
{
	/// Evaluates a field on the geometry now and hands back a field that reads the stored result, so a value
	/// computed before a change (a position before Set Position) survives the change
	[GeoNode("Attribute/Capture Attribute")]
	public class CaptureAttributeNode : GeoNode
	{
		public override void Define()
		{
			Setting("Type", "Float", "Float", "Int", "Bool", "Vector", "Color");
			SettingDomain();
			InGeometry();
			In("Value", ValueKind.Float);
			OutGeometry();
			Out("Attribute", ValueKind.Float);
		}

		public override void Configure()
		{
			var kind = NamedAttributeNode.Kind(Data?.GetSetting("Type", "Float") ?? "Float");
			Input("Value").Kind = kind;
			Input("Value").Default = Field.Default(kind).Constant;
			Output("Attribute").Kind = kind;
		}

		public override void Run(NodeContext ctx)
		{
			var g = ctx.Geometry();
			var domain = ctx.SettingDomain();
			var kind = NamedAttributeNode.Kind(ctx.Setting("Type"));
			var name = "_capture_" + (Data?.id ?? 0);
			var set = g.Attributes(domain);
			if (set != null) set.Set(name, ctx.Field("Value").ToAttribute(new FieldContext(g, domain, set.Count), kind));
			ctx.Set("Geometry", g);
			ctx.Set("Attribute", MeshOps.AttributeField(name, kind));
		}
	}
}
