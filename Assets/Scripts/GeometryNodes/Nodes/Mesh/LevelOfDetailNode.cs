using System.Collections.Generic;

namespace GeometryNodes
{
	/// Levels of detail: Near close to the camera, Middle from Middle Distance, Far from Far Distance, nothing past Cull
	/// Distance (metres; 0 never). The levels travel as face tags (Geometry.LevelAttribute) through Transform, Join,
	/// instancing and realising; the output builds a LODGroup for objects and picks a level per copy for GPU-instanced
	/// ones. Instances inside a level are realised, since the levels are tagged faces. Colliders, lights, anchors,
	/// points and curves come from Near only, so the far levels never add a second set. All Levels is geometry every
	/// level shares (a tree's trunk and limbs, a building's shell): it goes into each level that's given, so it needn't
	/// be wired into Near, Middle and Far through a Join each.
	[GeoNode("Geometry/Level of Detail")]
	public class LevelOfDetailNode : GeoNode
	{
		/// The context (GraphContext) in which the middle level is left out: its input isn't evaluated and it has no faces,
		/// while Middle Distance stays as it would have been, for what ends its near level there. For the game's tiles,
		/// which never draw a middle level (LayoutTiles)
		public const string NoMiddle = "Levels: no middle";

		/// scope (may be null) with the middle level left out, to start an evaluation in
		public static GraphContext WithoutMiddle(GraphContext scope = null) => GraphContext.With(scope, NoMiddle, true);

		public override bool Skips(string input, NodeContext ctx)
		{
			if (input != "Middle")
			{
				return false;
			}

			ctx.ReadContext(NoMiddle, out var without);
			return without;
		}

		public override void Define()
		{
			InGeometry("Near");
			InGeometry("Middle");
			InGeometry("Far");
			InGeometry("All Levels");
			InFloat("Middle Distance", 60);
			InFloat("Far Distance", 150);
			InFloat("Cull Distance");
			OutGeometry();
		}

		public override void Run(NodeContext ctx)
		{
			var near = Realised(ctx.GeometryRead("Near"));
			var middle = Realised(ctx.GeometryRead("Middle"));
			var far = Realised(ctx.GeometryRead("Far"));
			var all = Realised(ctx.GeometryRead("All Levels"));
			// A level not given never shows: its distance is 0, so the one before it carries on. With All Levels, a level
			// linked to nothing but empty geometry is given: it is the shared part alone (a building's bare shell)
			var shared = HasFaces(all);
			// Left out (NoMiddle): a linked middle level keeps its distance, as one with faces does
			ctx.ReadContext(NoMiddle, out var without);
			without = without && ctx.IsConnected("Middle");
			var lod = new LodDistances(HasFaces(middle) || without || shared && ctx.IsConnected("Middle") ? System.Math.Max(0, ctx.Float("Middle Distance")) : 0,
				HasFaces(far) || shared && ctx.IsConnected("Far") ? System.Math.Max(0, ctx.Float("Far Distance")) : 0, System.Math.Max(0, ctx.Float("Cull Distance")));
			ctx.Set("Geometry", Combine(near, middle, far, lod, all, !without));
		}

		/// The three levels as one geometry, their faces tagged with their level and lod's key (near unchanged when
		/// lod has nothing to do). Shared with code that builds levels without a graph (tests, LodGraphs).
		/// all (may be null) is joined into Near and into each level lod uses. middleFaces false: the middle level keeps
		/// its distance and gets no faces.
		public static Geometry Combine(Geometry near, Geometry middle, Geometry far, LodDistances lod, Geometry all = null, bool middleFaces = true)
		{
			if (all != null && !all.IsEmpty)
			{
				// Near takes all of it (colliders, lights and anchors too); the other levels only its faces
				near = Geometry.Join(new[] { near, all });
				var shared = new Geometry { Mesh = all.Mesh };
				if (lod.middle > 0 && middleFaces)
				{
					middle = Geometry.Join(new[] { new Geometry { Mesh = middle.Mesh }, shared });
				}

				if (lod.far > 0)
				{
					far = Geometry.Join(new[] { new Geometry { Mesh = far.Mesh }, shared });
				}
			}

			if (!lod.Has)
			{
				return near.Clone();
			}

			var key = lod.Key;
			var parts = new List<Geometry> { Tagged(near.Clone(), 0, key) };
			if (lod.middle > 0 && middleFaces)
			{
				parts.Add(Tagged(new Geometry { Mesh = Simplified(middle.Mesh) }, 1, key));
			}

			if (lod.far > 0)
			{
				parts.Add(Tagged(new Geometry { Mesh = Simplified(far.Mesh) }, 2, key));
			}

			var g = Geometry.Join(parts);
			g.LodSets ??= new Dictionary<int, LodDistances>();
			g.LodSets[key] = lod;
			return g;
		}

		/// A copy of a distant level's mesh with the details that simplifying laid flat in their walls stood off them
		/// again (CoplanarSeparation.LiftDetails): windows in walls flickered from the distance the level took over
		private static MeshData Simplified(MeshData mesh)
		{
			MeshData copy = mesh?.Clone();
			if (copy != null)
			{
				CoplanarSeparation.LiftDetails(copy);
			}

			return copy;
		}

		private static Geometry Tagged(Geometry g, int level, int key)
		{
			var m = g.Mesh;
			if (m == null || m.FaceCount == 0)
			{
				return g;
			}

			var levels = new int[m.FaceCount];
			var keys = new int[m.FaceCount];
			for (var f = 0; f < levels.Length; f++)
			{
				levels[f] = level;
				keys[f] = key;
			}

			m.FaceAttrs.Set(Geometry.LevelAttribute, levels);
			m.FaceAttrs.Set(Geometry.LevelSetAttribute, keys);
			return g;
		}

		private static Geometry Realised(Geometry g) => g.Instances != null && g.Instances.Count > 0 ? RealizeInstancesNode.Realize(g, 0) : g;

		private static bool HasFaces(Geometry g) => g.Mesh != null && g.Mesh.FaceCount > 0;
	}
}
