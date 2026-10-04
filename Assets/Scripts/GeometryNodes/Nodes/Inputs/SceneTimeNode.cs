namespace GeometryNodes
{
	/// The scene's clock in seconds, for a graph that moves its own pieces (a tram on its track, a turbine turning).
	/// Its value is Live: a renderer bakes what it moves into pieces and each frame only sets their transforms from
	/// the game clock (GeometryGraphRenderer.SceneClock), with no evaluation. From code, pass the time as the Key
	/// parameter (0 without it).
	[GeoNode(Path)]
	public class SceneTimeNode : GeoNode
	{
		public const string Path = "Input/Scene Time";
		/// The parameter the time is passed in (not a graph input, so no input's name can clash with it)
		public const string Key = "@Scene Time";

		public override void Define()
		{
			Out("Seconds", ValueKind.Float);
		}

		public override void Run(NodeContext ctx) => ctx.Set("Seconds", (float)ctx.Evaluator.SceneTime);

		/// A time passed in (double, float, int or a constant field) as seconds
		public static double Seconds(object v) => v switch
		{
			double d => d,
			Field f => f.Float(),
			null => 0,
			_ => Conv.ToFloat(v),
		};
	}
}
