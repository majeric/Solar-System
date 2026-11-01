using System.Collections.Generic;
using FairWeather;
using UnityEngine;

namespace Layout
{
	/// The ring's woods: each wooded cell planned by the same recipes and stands as the planet's (WoodStands), in chart metres
	/// from the cell's seed, and written as instances for FairWeatherInstances to draw from the shared plant library. The
	/// planet plans its woods while the game runs, because it has thousands of cells; the ring has few enough to bake
	public static class StripWoods
	{
		/// How far a plant is sunk into the ground (m), as the planet's are
		private const float Sink = 0.3f;

		/// How near a line must pass to be asked about (m)
		private const float PieceReach = 150;

		/// The bamboo's name in the library. The planet's woods make theirs from WoodKit under WoodKit.Bamboo and never look it
		/// up, so the ring's has a name of its own
		public const string BambooPrototype = "Ring_Bamboo";

		public class Result
		{
			public InstanceData Trees, Undergrowth;
			public int Cells, Plants;
			public readonly HashSet<string> Missing = new HashSet<string>();
		}

		public static Result Plan(WorldCells cells, WorldShore shore, StripPlaces places, WorldCover cover, WorldClaims claims, List<Networks.Route> routes, RingGrid heights,
			InstancePrototypes library, ClaimRules rules)
		{
			RingStrip space = places.Space;
			Result result = new Result { Trees = new InstanceData(space), Undergrowth = new InstanceData(space) };
			for (int c = 0; c < cells.Count; c++)
			{
				if (!WoodRecipes.Holds(places.LandUse.Uses[c], cover.Covers[c]))
				{
					continue;
				}
				WoodRecipe recipe = WoodRecipes.For(cover.Covers[c], places.Climate.Bands[c], places.LandUse.Reach[c]);
				if (recipe == null)
				{
					continue;
				}
				CellPlan plan = PlanOf(cells, shore, places, cover, claims, routes, c);
				WoodGround ground = WoodGround.Over(plan);
				float[] metres = new float[ground.Points.Count];
				for (int i = 0; i < metres.Length; i++)
				{
					metres[i] = heights.Sample(space.Wrap(places.S[c] + ground.Points[i].x), places.Across[c] + ground.Points[i].y);
				}
				ground.Metres = metres;
				int wooded = 0;
				int neighbours = cells.CornerCount(c);
				for (int k = 0; k < neighbours; k++)
				{
					wooded += WoodRecipes.Wooded(cover.Covers[cells.Neighbour(c, k)]) ? 1 : 0;
				}
				float half = places.LandUse.Uses[c] == LandUse.Wild ? 0.5f : 1;
				foreach (WoodPlant plant in WoodStands.Plan(plan, ground, recipe, rules, space.WaterLevel, wooded, neighbours, half))
				{
					Add(result, space, places, c, plant, ground, library);
				}
				result.Cells++;
			}
			return result;
		}

		private static void Add(Result result, RingStrip space, StripPlaces places, int cell, WoodPlant plant, WoodGround ground, InstancePrototypes library)
		{
			int prototype = library.IndexOf(plant.model == WoodKit.Bamboo ? BambooPrototype : plant.model);
			if (prototype < 0)
			{
				result.Missing.Add(plant.model);
				return;
			}
			float height = ground.At(plant.at);
			if (float.IsNaN(height))
			{
				return;
			}
			float s = space.Wrap(places.S[cell] + plant.at.x);
			Instance instance = new Instance
			{
				prototype = (ushort)prototype, s = s, a = places.Across[cell] + plant.at.y, h = height - Sink - ground.Slope(plant.at) * 0.4f, yaw = plant.yaw,
				scale = plant.height / library.prototypes[prototype].height,
			};
			(plant.solid ? result.Trees : result.Undergrowth).Chunk(space.ChunkOf(s)).Add(instance);
			result.Plants++;
		}

		/// A cell's plan as the stands read it: its outline and what stands on it, in chart metres from its seed. Nothing here
		/// is on the planet's tangent plane, so it needs no sphere
		private static CellPlan PlanOf(WorldCells cells, WorldShore shore, StripPlaces places, WorldCover cover, WorldClaims claims, List<Networks.Route> routes, int c)
		{
			int count = cells.CornerCount(c);
			Vector2[] corners = new Vector2[count];
			int[] neighbours = new int[count];
			for (int k = 0; k < count; k++)
			{
				corners[k] = Local(places, c, places.Space.FromLocal(cells.Corner(c, k)));
				neighbours[k] = cells.Neighbour(c, k);
			}
			CellPlan plan = new CellPlan
			{
				cell = c, seed = cells.Seeds[c], corners = corners, neighbours = neighbours, edges = new EdgeKind[count], use = places.LandUse.Uses[c], cover = cover.Covers[c],
				shore = shore.Kinds[c], band = places.Climate.Bands[c], wetness = places.Climate.Wetness[c], usable = claims.Usable[c], region = places.Regions.Region[c], settlement = -1, ring = -1,
			};
			foreach (LineClaim line in claims.Lines)
			{
				for (int i = 0; i + 1 < line.points.Length; i++)
				{
					Vector2 a = Local(places, c, places.Space.FromLocal(line.points[i]));
					Vector2 b = Local(places, c, places.Space.FromLocal(line.points[i + 1]));
					if (a.sqrMagnitude < PieceReach * PieceReach || b.sqrMagnitude < PieceReach * PieceReach)
					{
						plan.pieces.Add(Piece(line.kind, a, b, line.widths[i], line.margin));
					}
				}
			}
			foreach (Networks.Route route in routes)
			{
				if (route.elevated || route.points.Count < 2)
				{
					continue;
				}
				Vector2 a = Local(places, c, route.points[0]);
				Vector2 b = Local(places, c, route.points[1]);
				if (a.sqrMagnitude < PieceReach * PieceReach || b.sqrMagnitude < PieceReach * PieceReach)
				{
					plan.pieces.Add(Piece(ClaimKind.TownPath, a, b, route.width, ClaimRules.TownVerge));
				}
			}
			return plan;
		}

		private static CellPiece Piece(ClaimKind kind, Vector2 a, Vector2 b, float width, float margin)
		{
			return new CellPiece { kind = kind, points = new[] { a, b }, widths = new[] { width, width }, margin = margin };
		}

		/// A point on the chart (s, a) in metres from a cell's seed
		private static Vector2 Local(StripPlaces places, int cell, Vector2 chart)
		{
			return new Vector2(places.Space.Delta(places.S[cell], chart.x), chart.y - places.Across[cell]);
		}
	}
}
