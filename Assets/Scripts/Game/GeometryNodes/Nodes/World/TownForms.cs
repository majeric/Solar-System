using System.Collections.Generic;
using UnityEngine;
using GeometryNodes;
using static Heliopause.GeometryNodes.FormKitB;

namespace Heliopause.GeometryNodes
{
	/// One of a province's town buildings: a province form, stood on a stone plinth for sloping plots
	public sealed class TownForm
	{
		public string Province, Name;

		/// The blocks it's drawn at, smallest first (width, depth, storeys): few, so a town is few kits
		public (float Width, float Depth, int Storeys)[] Sizes;

		/// Whether the form's graph has no collider of its own
		public bool AddCollider;

		/// Whether it's put together from the kit of parts (TownComposer), or stands an older province form whole
		public bool Composed;

		/// The province form it stands, for the graph that wraps it
		public string Source => $"{TownForms.Root}/{Province}/{Name}.asset";

		/// The graph, for GameAssets.Load
		public string Path => $"{TownForms.Root}/{Province}/Town/{Name}.asset";

		/// The same, under Assets/GeometryNodes, as LayoutEdges names its graphs
		public string Graph => $"World/{Province}/Town/{Name}";
	}

	/// The town buildings of each province, its older core's form first (Majeric, 2026-11-03: settlements use their province's
	/// forms). Each graph takes Width, Depth, Storeys and Seed, stands on y = 0 and fronts +z, as the farm buildings do
	public static class TownForms
	{
		public const string Root = "Assets/GeometryNodes/World";

		public static readonly TownForm[] All =
		{
			new() { Province = "Dryfield", Name = "Courtyard House", Composed = true, Sizes = new[] { (8f, 8f, 1), (10f, 10f, 1), (12f, 12f, 1), (14f, 12f, 2), (16f, 14f, 2), (20f, 14f, 2) } },
			new() { Province = "Saltmere", Name = "Canal Row", Composed = true, Sizes = new[] { (6f, 8f, 3), (8f, 9f, 3), (10f, 11f, 3), (14f, 11f, 3), (18f, 12f, 4), (24f, 14f, 4) } },
			new() { Province = "Saltmere", Name = "Stilt House", Composed = true, Sizes = new[] { (12f, 11f, 1), (16f, 12f, 2), (18f, 14f, 2) } },
			new() { Province = "Thwaite", Name = "Stilted Saddle House", AddCollider = true, Sizes = new[] { (9f, 7f, 1), (12f, 9f, 1), (18f, 12f, 2) } },
			new() { Province = "Carrowmoor", Name = "Turf House", Sizes = new[] { (9f, 8f, 2), (14f, 11f, 2), (20f, 14f, 3) } },
			new() { Province = "Carrowmoor", Name = "Hill House", Sizes = new[] { (4.5f, 8f, 3), (5.5f, 10f, 4), (8f, 14f, 5) } },
			new() { Province = "Appleforth", Name = "Cottage Pair", Sizes = new[] { (10f, 12f, 2), (14f, 15f, 2), (20f, 18f, 3) } },
			new() { Province = "Appleforth", Name = "Engawa House", Sizes = new[] { (11f, 10f, 1), (16f, 13f, 1), (24f, 18f, 2) } },
			new() { Province = "Wintermarch", Name = "Long Hall", AddCollider = true, Sizes = new[] { (10f, 8f, 1), (14f, 9f, 1), (22f, 11f, 2) } },
			new() { Province = "Wintermarch", Name = "Glasshouse", AddCollider = true, Sizes = new[] { (10f, 10f, 1), (16f, 12f, 1) } },
		};

		/// A province's forms, as numbers into All, in order
		public static List<int> Of(string province)
		{
			List<int> found = new List<int>();
			for (int i = 0; i < All.Length; i++)
			{
				if (All[i].Province == province)
				{
					found.Add(i);
				}
			}

			return found;
		}
	}

	/// A stone foot under a town building, reaching down past the fall of a sloping plot, so nothing floats and the ground isn't cut
	/// into terraces. Set a little in from the walls, it shows only where the ground drops away
	[GeoNode("World/Town Plinth")]
	public class TownPlinthNode : GeoNode
	{
		private const float Inset = 0.1f, Top = -0.02f;

		public override void Define()
		{
			InFloat("Width", 12);
			InFloat("Depth", 12);
			InFloat("Drop", 3);
			OutGeometry("Mesh");
		}

		/// How far the plinth reaches down for a block w by d (m), never less than drop
		public static float DropFor(float w, float d, float drop) => Mathf.Max(drop, GroundRule.Depth(Mathf.Max(w, d), GroundRule.BuildingSlope));

		public override void Run(NodeContext ctx)
		{
			float hx = ctx.Float("Width") / 2 - Inset, hz = ctx.Float("Depth") / 2 - Inset;
			PrismWriter w = new PrismWriter();
			Box(w, -hx, hx, -DropFor(ctx.Float("Width"), ctx.Float("Depth"), ctx.Float("Drop")), Top, -hz, hz, DarkStone, BoxSides.Walls);
			w.CloseHoles();
			ctx.Set("Mesh", new Geometry { Mesh = w.Finish(null) });
		}
	}
}
