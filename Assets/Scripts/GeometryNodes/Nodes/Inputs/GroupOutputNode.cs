namespace GeometryNodes
{
	[GeoNode(Path)]
	public class GroupOutputNode : GeoNode
	{
		public const string Path = "Group/Group Output";
		public GeometryGraph Graph;

		public override void Define() => InGeometry();

		public override void Configure()
		{
			if (Graph == null)
			{
				return;
			}
			foreach (var p in Graph.outputs)
			{
				In(p.name, p.kind);
			}
		}

		public override void Run(NodeContext ctx)
		{
			ctx.Set("Geometry", ctx.GeometryRead());
			if (Graph == null)
			{
				return;
			}
			foreach (var p in Graph.outputs)
			{
				ctx.Set(p.name, ctx.Raw(p.name) ?? Field.Default(p.kind));
			}
		}
	}
}
