namespace GeometryNodes
{
	/// A dot on a wire whose only job is tidying the wiring (Shader Graph's Redirect, Blender's Reroute): it passes
	/// its input through untouched. Its Type follows the wire it was put on, so it carries any kind of value.
	[GeoNode("Utility/Reroute")]
	public class RerouteNode : GeoNode
	{
		public const string Path = "Utility/Reroute";

		public override void Define()
		{
			Setting("Type", "Float", "Float", "Int", "Bool", "Vector", "Color", "String", "Geometry", "Object");
			In("Input", ValueKind.Float);
			Out("Output", ValueKind.Float);
		}

		public override void Configure()
		{
			var kind = NamedAttributeNode.Kind(Data?.GetSetting("Type", "Float") ?? "Float");
			Input("Input").Kind = kind;
			Input("Input").Default = Field.Default(kind).Constant;
			Output("Output").Kind = kind;
		}

		public override void Run(NodeContext ctx)
		{
			var kind = NamedAttributeNode.Kind(ctx.Setting("Type"));
			ctx.Set("Output", kind == ValueKind.Geometry ? ctx.GeometryRead("Input") : ctx.Field("Input"));
		}
	}
}
