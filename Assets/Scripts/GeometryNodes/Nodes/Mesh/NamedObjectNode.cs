namespace GeometryNodes
{
	/// Makes the incoming mesh its own object with this name in the output (the ship's Front Window, which the game
	/// hides while piloting), instead of merging it with everything else
	[GeoNode("Geometry/Named Object")]
	public class NamedObjectNode : GeoNode
	{
		public override void Define()
		{
			InGeometry();
			InString("Name", "Object");
			OutGeometry();
		}

		public override void Run(NodeContext ctx)
		{
			var g = ctx.Geometry();
			var name = ctx.String("Name");
			var m = g.Mesh;
			if (m != null && m.FaceCount > 0 && !string.IsNullOrEmpty(name))
			{
				var key = PieceTracking.StableId("object:" + name);
				var keys = new int[m.FaceCount];
				for (var f = 0; f < keys.Length; f++)
				{
					keys[f] = key;
				}
				m.FaceAttrs.Set(Geometry.ObjectAttribute, keys);
				g.ObjectNames ??= new System.Collections.Generic.Dictionary<int, string>();
				g.ObjectNames[key] = name;
				var source = ctx.Evaluator?.Graph;
				if (source != null)
				{
					g.ObjectSources ??= new System.Collections.Generic.Dictionary<int, GeometryGraph>();
					g.ObjectSources[key] = source;
				}
			}

			ctx.Set("Geometry", g);
		}
	}
}
