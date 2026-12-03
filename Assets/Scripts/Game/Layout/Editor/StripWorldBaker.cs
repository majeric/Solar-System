using System.IO;
using FairWeather;
using FairWeather.Generation;
using UnityEngine;
using Kind = FairWeather.Networks.Kind;

namespace Layout
{
	/// Paints a ring's ways into its ground, for where LayoutEdges doesn't reach: a ring has no horizon, so the far side is
	/// always in view, and FairWeatherTerrain carries the far ways as the planet's far ground carries nothing. The lanes and
	/// streets come from the shared plan; networks.json keeps only the tram's routes (docs/shared-builder-plan.md)
	public static class StripWorldBaker
	{
		/// Paint the ways, save and refresh the ring; returns a line for the log
		public static string PaintWays(string bodyName, LayoutSettings settings)
		{
			System.Diagnostics.Stopwatch timer = System.Diagnostics.Stopwatch.StartNew();
			WorldCells cells = WorldCellsBaker.Load(bodyName);
			WorldLanes lanes = WorldLanesBaker.Load(bodyName);
			WorldStreets streets = WorldStreetsBaker.Load(bodyName);
			if (cells == null || lanes == null || streets == null)
			{
				return "Cut the cell plans first";
			}
			RingStrip space = ((StripGrid)WorldHeightsBaker.Load(bodyName).Grid).Space;
			Networks networks = Networks.FromJson(File.ReadAllText(NetworkNode.JsonPath));
			// (the old cities' skywalks and their stairs go too: nothing of the shared plan meets them; Majeric, 2026-12-03:
			// "The elevated walkways were left in. They aren't integrated. Remove them.")
			int had = networks.routes.Count;
			networks.routes = networks.routes.FindAll(route => route.elevated && !CitySkywalk(route));
			// (written only when something went: a second paint straight after the first found the file still held by its import)
			if (networks.routes.Count != had)
			{
				File.WriteAllText(NetworkNode.JsonPath, networks.ToJson());
				UnityEditor.AssetDatabase.ImportAsset(NetworkNode.JsonPath, UnityEditor.ImportAssetOptions.ForceUpdate);
			}

			GenContext context = GenContext.Load(space);
			RingGrid paving = context.Store.Grid(NetworkNode.PavingGrid);
			for (int c = 0; c < space.Chunks; c++)
			{
				System.Array.Clear(paving.Chunk(c), 0, paving.Chunk(c).Length);
			}
			int ways = 0;
			foreach (CellEdge edge in lanes.Edges)
			{
				if (edge.kind == EdgeKind.Lane && !lanes.Collapsed(edge))
				{
					Pave(paving, space, lanes.NodeAt(cells, edge.from), lanes.NodeAt(cells, edge.to), settings.lanes.LaneWidth, Kind.Path);
					ways++;
				}
			}
			foreach (StreetPath path in streets.Paths)
			{
				Pave(paving, space, path.a, path.b, path.width, Kind.Walkway);
				ways++;
			}
			context.Store.SaveGrid(NetworkNode.PavingGrid);
			GenGraph.Run(GenGraph.Get("Terrain.Surface"), GenScope.All(space), false, context);
			foreach (FairWeatherStructures structures in Object.FindObjectsByType<FairWeatherStructures>(FindObjectsSortMode.None))
			{
				structures.Build();
			}
			return $"{bodyName}: {ways} ways painted, the tram's {networks.routes.Count} routes kept, in {timer.ElapsedMilliseconds} ms";
		}

		/// A city's skywalk, its link or its stairs, named after it; the stations' and pads' stairs are named after those
		private static bool CitySkywalk(Networks.Route route)
		{
			return route.kind == Kind.Skywalk && route.name.Contains("Skywalk");
		}

		private static void Pave(RingGrid paving, RingStrip space, Vector3 fromPoint, Vector3 toPoint, float width, Kind kind)
		{
			Vector3 from = space.FromLocal(fromPoint);
			Vector3 to = space.FromLocal(toPoint);
			int steps = Mathf.CeilToInt(space.Distance(from.x, from.y, to.x, to.y) / paving.CellAlong) + 1;
			for (int k = 0; k <= steps; k++)
			{
				float t = k / (float)steps;
				Stamp(paving, space, space.Wrap(from.x + space.Delta(from.x, to.x) * t), Mathf.Lerp(from.y, to.y, t), width / 2, kind);
			}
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
