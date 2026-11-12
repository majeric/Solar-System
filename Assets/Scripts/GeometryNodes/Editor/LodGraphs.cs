using System.IO;

namespace GeometryNodes.Editor
{
	/// Graphs that give a shape levels of detail. TreeWithLevels wraps a tree species' graph (Assets/GeometryNodes/
	/// Trees, TreeGraphs: unit height, Seed and Colour inputs) in a Level of Detail node: the tree near, the tree
	/// simplified by vertex clustering from Middle Distance, a blob (or a cone, for conifers) on a stick in its colour
	/// from Far Distance. Saved beside the species as Trees/Levels/&lt;Species&gt;.asset, with the species' own inputs
	/// passed through, so a Node Group of it drops in wherever the species' graph was used. A species graph that also
	/// outputs its trunk and limbs as "Wood" and the rest as "Leaves" keeps its wood at every level (the Level of
	/// Detail node's All Levels): only the leaves are simplified and swapped for a crown.
	public static class LodGraphs
	{
		public const string Folder = "Assets/GeometryNodes/Trees/Levels";

		/// Defaults for a landscape a kilometre across: full trees within 80 m, simplified to 220 m (where the game's
		/// own tree stand-ins take over), stand-ins beyond, never culled
		public const float MiddleDistance = 80;
		public const float FarDistance = 220;
		public const float CullDistance = 0;

		/// The vertex-clustering grid for a unit-height tree (about eight cells tall): leaves the species 30-60% of
		/// their triangles (0.07 left 85-95%, 0.2 a blocky 15-30%)
		public const float SimplifyCell = 0.12f;

		private static readonly string[] Conifers = { "Pine", "Spruce", "Cypress" };

		/// Makes (or remakes in place, keeping its asset id) the levels graph for a species' graph and returns it
		public static GeometryGraph TreeWithLevels(GeometryGraph species, float middle = MiddleDistance, float far = FarDistance, float cull = CullDistance)
		{
			Directory.CreateDirectory(Folder);
			return GeometryNodesExamples.CreateGraphAt($"{Folder}/{species.name}.asset", b => BuildTreeWithLevels(b, species, middle, far, cull));
		}

		/// The same graph built into b (tests build it in memory with GraphBuilder.New)
		public static void BuildTreeWithLevels(GraphBuilder b, GeometryGraph species, float middle = MiddleDistance, float far = FarDistance, float cull = CullDistance)
		{
			var tree = b.Node("Group/Node Group").Set("Graph", species).Label(species.name);
			// The species' own inputs (Seed, Colour, Fruit Colour), passed straight through
			foreach (var input in species.inputs)
			{
				if (input.kind == ValueKind.Geometry)
				{
					continue;
				}

				b.Parameter(input.name, input.kind, input.defaultValue.Value, input.min, input.max, input.hasRange, input.tooltip);
				tree.FromInput(input.name, input.name);
			}

			b.Parameter("Middle Distance", ValueKind.Float, middle, 0, 1000, true, "Metres from the camera where the simplified tree takes over (0: never)")
				.Parameter("Far Distance", ValueKind.Float, far, 0, 2000, true, "Metres from the camera where the stand-in takes over (0: never)")
				.Parameter("Cull Distance", ValueKind.Float, cull, 0, 5000, true, "Metres from the camera past which the tree isn't drawn (0: never)");
			var colour = species.Input("Colour") != null ? "Colour" : null;
			var split = HasGeometryOutput(species, Wood) && HasGeometryOutput(species, Leaves);
			var leaves = split ? Leaves : "Geometry";
			var standIn = ExampleGraphs.StandIn(b, tree, "Geometry", TreeNode.DefaultColour(species.name), System.Array.IndexOf(Conifers, species.name) >= 0, colour, !split);
			var levels = ExampleGraphs.Levels(b, tree, leaves, ExampleGraphs.Simplified(b, tree, leaves, SimplifyCell), standIn)
				.FromInput("Middle Distance", "Middle Distance").FromInput("Far Distance", "Far Distance").FromInput("Cull Distance", "Cull Distance")
				.Label(species.name + " levels");
			if (split)
			{
				levels.From(tree, Wood, "All Levels");
			}

			b.Output(levels);
		}

		/// The species graph's outputs that split a tree for its levels: trunk and limbs, and the leaves
		public const string Wood = "Wood";
		public const string Leaves = "Leaves";

		private static bool HasGeometryOutput(GeometryGraph graph, string name) => graph.outputs.Exists(o => o.name == name && o.kind == ValueKind.Geometry);

		public const string BuildingFolder = "Assets/GeometryNodes/Buildings/Levels";

		/// Buildings' defaults: full detail within 120 m, a simplified shell to 300 m, a massing block beyond
		public const float BuildingMiddleDistance = 120;
		public const float BuildingFarDistance = 300;

		/// The clustering grids (metres) for a building's middle and far levels: 0.5 m loses railings, planting and
		/// trim but keeps windows and floors; 2 m leaves the massing (a floor band or two, the roof line)
		public const float BuildingMiddleCell = 0.5f;
		public const float BuildingFarCell = 2f;

		/// Makes (or remakes in place) a building graph with levels of detail, saved as Buildings/Levels/&lt;name&gt;.asset,
		/// with the building's inputs and outputs passed through so it drops in wherever the building's graph was used
		/// (a Node Group, a For Each Region body)
		public static GeometryGraph BuildingWithLevels(GeometryGraph building, float middle = BuildingMiddleDistance, float far = BuildingFarDistance, float cull = 0)
		{
			Directory.CreateDirectory(BuildingFolder);
			return GeometryNodesExamples.CreateGraphAt($"{BuildingFolder}/{building.name}.asset", b => BuildBuildingWithLevels(b, building, middle, far, cull));
		}

		/// Any building graph's levels, built into b: the building near; from Middle Distance the same simplified by
		/// vertex clustering on a fine grid (thin parts, railings, planting and small fittings collapse and go); from
		/// Far Distance on a coarse grid. Lights, colliders and the building's other outputs come from the full building. fit: a kit
		/// part's bounds when it is stacked or stretched where it is used (a storey, a terrace bay), so both grids are fitted to it and
		/// its outer faces stay put (ExampleGraphs.Simplified): a 2 m grid made a 3.4 m storey 4 m, overlapping the one above
		public static void BuildBuildingWithLevels(GraphBuilder b, GeometryGraph building, float middle = BuildingMiddleDistance, float far = BuildingFarDistance,
			float cull = 0, float middleCell = BuildingMiddleCell, float farCell = BuildingFarCell, UnityEngine.Bounds? fit = null)
		{
			var near = b.Node("Group/Node Group").Set("Graph", building).Label(building.name);
			foreach (var input in building.inputs)
			{
				b.Parameter(input.name, input.kind, input.kind == ValueKind.Geometry ? null : input.defaultValue.Value, input.min, input.max, input.hasRange, input.tooltip);
				near.FromInput(input.name, input.name);
			}

			string Distance(string name, float value, string tooltip)
			{
				// A building with an input of the same name keeps its own; the levels then use the default
				if (building.Input(name) == null)
				{
					b.Parameter(name, ValueKind.Float, value, 0, 2000, true, tooltip);
				}

				return building.Input(name) == null ? name : null;
			}

			var middleInput = Distance("Middle Distance", middle, "Metres from the camera where the simplified building takes over (0: never)");
			var farInput = Distance("Far Distance", far, "Metres from the camera where the massing block takes over (0: never)");
			var cullInput = Distance("Cull Distance", cull, "Metres from the camera past which the building isn't drawn (0: never)");
			// Copies inside the building (window boxes, lamps) are simplified with it, so realised first
			var whole = b.Node("Point/Realize Instances").From(near, "Geometry", "Geometry");
			var levels = ExampleGraphs.Levels(b, near, "Geometry",
					fit.HasValue ? ExampleGraphs.Simplified(b, whole, "Geometry", middleCell, fit.Value) : ExampleGraphs.Simplified(b, whole, "Geometry", middleCell, true),
					fit.HasValue ? ExampleGraphs.Simplified(b, whole, "Geometry", farCell, fit.Value) : ExampleGraphs.Simplified(b, whole, "Geometry", farCell, true))
				.Set("Middle Distance", middle).Set("Far Distance", far).Set("Cull Distance", cull).Label(building.name + " levels");
			if (middleInput != null)
			{
				levels.FromInput(middleInput, "Middle Distance");
			}

			if (farInput != null)
			{
				levels.FromInput(farInput, "Far Distance");
			}

			if (cullInput != null)
			{
				levels.FromInput(cullInput, "Cull Distance");
			}

			b.Output(levels);
			foreach (var output in building.outputs)
			{
				b.Graph.AddOutput(output.name, output.kind);
				b.Output(near, output.name, output.name);
			}
		}
	}
}
