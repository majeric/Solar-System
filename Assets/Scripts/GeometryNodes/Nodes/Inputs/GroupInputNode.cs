namespace GeometryNodes
{
	/// The graph's exposed parameters as outputs; the ports come from the graph, so it configures itself
	[GeoNode(Path)]
	public class GroupInputNode : GeoNode
	{
		public const string Path = "Group/Group Input";
		public GeometryGraph Graph;

		public override void Define() { }

		public override void Configure()
		{
			if (Graph == null)
			{
				return;
			}
			foreach (var p in Graph.inputs)
			{
				Out(p.name, p.kind);
			}
		}

		public override void Run(NodeContext ctx)
		{
			if (Graph == null)
			{
				return;
			}
			foreach (var p in Graph.inputs)
			{
				ctx.Set(p.name, ctx.Evaluator.Parameter(p));
			}
		}
	}
}
