using System.Collections.Generic;
using System.IO;
using FairWeather;
using FairWeather.Generation;
using UnityEngine;
using Kind = FairWeather.Networks.Kind;

namespace Layout
{
	/// Writes the ring's planned paths into the data its own builders read when the scene loads: networks.json and the paving
	/// grid for FairWeatherPaths and FairWeatherTerrain, until LayoutEdges reaches the ring (docs/shared-builder-plan.md)
	public static class StripWorldBaker
	{
		private static StripPlaces Places(string bodyName, LayoutSettings settings, WorldCells cells, WorldShore shore, RingStrip space, Networks networks)
		{
			return StripPlaces.Plan(cells, shore, space, StripPlaces.StopsOf(space, networks), settings.regions, settings.settlements, settings.landUse);
		}

		/// Lay the paths, save and refresh the ring; returns a line for the log
		public static string PathsAndSave(string bodyName, LayoutSettings settings)
		{
			System.Diagnostics.Stopwatch timer = System.Diagnostics.Stopwatch.StartNew();
			WorldCells cells = WorldCellsBaker.Load(bodyName);
			WorldShore shore = WorldShoreBaker.Load(bodyName);
			if (cells == null || cells.Mean == null || shore == null)
			{
				return "Make the cells and label them first";
			}
			WorldHeights heights = WorldHeightsBaker.Load(bodyName);
			RingStrip space = ((StripGrid)heights.Grid).Space;
			Networks networks = Networks.FromJson(File.ReadAllText(NetworkNode.JsonPath));
			StripPlaces places = Places(bodyName, settings, cells, shore, space, networks);
			WorldLanes lanes = WorldLanes.Lay(cells, shore, places.Climate, places.Settlements, places.LandUse, null, settings.lanes);
			System.IO.File.WriteAllBytes(WorldLanesBaker.PathFor(bodyName), lanes.ToBytes());
			List<Networks.Route> routes = StripPaths.Plan(cells, places, lanes, networks, settings.claims.RailwayMargin);
			int tram = networks.routes.FindAll(r => r.elevated).Count;
			networks.routes = routes;
			File.WriteAllText(NetworkNode.JsonPath, networks.ToJson());
			UnityEditor.AssetDatabase.ImportAsset(NetworkNode.JsonPath, UnityEditor.ImportAssetOptions.ForceUpdate);
			GenContext context = GenContext.Load(space);
			Pave(context, networks);
			GenGraph.Run(GenGraph.Get("Terrain.Surface"), GenScope.All(space), false, context);
			foreach (FairWeatherPaths paths in Object.FindObjectsByType<FairWeatherPaths>(FindObjectsSortMode.None))
			{
				paths.Build();
			}
			foreach (FairWeatherStructures structures in Object.FindObjectsByType<FairWeatherStructures>(FindObjectsSortMode.None))
			{
				structures.Build();
			}
			return $"{bodyName}: {routes.Count - tram} ways on foot beside the tram's {tram}, in {timer.ElapsedMilliseconds} ms";
		}

		/// The paving grid from the ways on foot, for the ground's far paint (the near decks need no grid)
		public static void Pave(GenContext context, Networks networks)
		{
			RingGrid paving = context.Store.Grid(NetworkNode.PavingGrid);
			RingStrip space = (RingStrip)context.Space;
			for (int c = 0; c < space.Chunks; c++)
			{
				System.Array.Clear(paving.Chunk(c), 0, paving.Chunk(c).Length);
			}
			foreach (Networks.Route route in networks.routes)
			{
				if (route.elevated || !Networks.Paved(route.kind) || route.points.Count < 2)
				{
					continue;
				}
				Vector3 from = route.points[0];
				Vector3 to = route.points[1];
				float length = space.Distance(from.x, from.y, to.x, to.y);
				float half = route.width / 2;
				int steps = Mathf.CeilToInt(length / paving.CellAlong) + 1;
				for (int k = 0; k <= steps; k++)
				{
					float t = k / (float)steps;
					float s = space.Wrap(from.x + space.Delta(from.x, to.x) * t);
					float a = Mathf.Lerp(from.y, to.y, t);
					Stamp(paving, space, s, a, half, route.kind);
				}
			}
			context.Store.SaveGrid(NetworkNode.PavingGrid);
		}

		private static void Stamp(RingGrid paving, RingStrip space, float s, float a, float half, Kind kind)
		{
			int reach = Mathf.CeilToInt(half / paving.CellAlong);
			int total = space.Chunks * RingGrid.CellsAlong;
			int centre = Mathf.RoundToInt(s / paving.CellAlong);
			int row = Mathf.RoundToInt((a + space.HalfWidth) / paving.CellAcross);
			for (int i = -reach; i <= reach; i++)
			{
				int along = ((centre + i) % total + total) % total;
				for (int j = Mathf.Max(0, row - reach); j <= Mathf.Min(RingGrid.CellsAcross, row + reach); j++)
				{
					float ds = i * paving.CellAlong;
					float da = paving.A(j) - a;
					if (ds * ds + da * da <= half * half)
					{
						paving.Set(along / RingGrid.CellsAlong, along % RingGrid.CellsAlong, j, (int)kind + 1);
					}
				}
			}
		}
	}
}
