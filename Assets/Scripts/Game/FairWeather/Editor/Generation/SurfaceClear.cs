using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Use = FairWeather.LandUse.Use;
using Way = FairWeather.Networks.Kind;

namespace FairWeather.Generation
{
	/// Clears what lies on Fair Weather's land, ahead of the new landscaping model (Majeric, 2026-10-31: "Keep the land
	/// and lakes for fairweather. Just the surface landscaping."). The height grid, lakes and falls, the tram, its
	/// stations and pads stay. A rewrite of the generator's output, not a change to the generator: running Networks or
	/// anything above it brings the old surface back. Goes when the old generator does.
	public static class SurfaceClear
	{
		public static string Run()
		{
			GenContext context = GenContext.Load();
			int ways = ClearWays(out int waysBefore);
			int props = ClearData();
			ClearInstances(context.Space);
			ClearGrids(context);
			GenGraph.Run(GenGraph.Get("Terrain.Surface"), GenScope.All(context.Space), false, context);
			Rebuild();
			return $"ways {waysBefore} to {ways}; {props} props gone; ground recoloured";
		}

		/// The tram's ways only: the line, the stations with their bridges and stairs, and the pads on their roofs
		private static int ClearWays(out int before)
		{
			Networks networks = NetworkNode.Load() ?? throw new InvalidOperationException("no networks.json");
			before = networks.routes.Count;
			List<string> stops = networks.routes.Where(r => r.kind is Way.StationDeck or Way.PadDeck).Select(r => r.name).ToList();
			networks.routes = networks.routes.Where(r => r.kind is Way.Monorail or Way.StationDeck or Way.StationBridge or Way.PadDeck
			                                             || r.stairs && stops.Any(r.name.StartsWith)).ToList();
			Write(NetworkNode.JsonPath, networks.ToJson());
			return networks.routes.Count;
		}

		/// No plots, no buildings, no props; the falls belong to the lakes and stay
		private static int ClearData()
		{
			Write(ParcelNode.JsonPath, new Parcels().ToJson());
			Write(BuildingNode.JsonPath, new Buildings().ToJson());
			Props props = Props.FromJson(File.ReadAllText(PropNode.JsonPath));
			int count = props.props.Count;
			props.props.Clear();
			Write(PropNode.JsonPath, props.ToJson());
			return count;
		}

		private static void ClearInstances(GroundSpace space)
		{
			foreach (string path in new[] { EcologyNode.TreesPath, EcologyNode.UndergrowthPath })
			{
				new InstanceData(space).Save(path);
				AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
			}
		}

		/// The grids the ground's colours read: no paving, no plots, and farmland no longer in crops
		private static void ClearGrids(GenContext context)
		{
			RingGrid paving = context.Store.Grid(NetworkNode.PavingGrid);
			RingGrid plots = context.Store.Grid(ParcelNode.PlotGrid);
			RingGrid use = context.Store.Grid("use");
			for (int chunk = 0; chunk < context.Space.Chunks; chunk++)
			{
				Array.Clear(paving.Chunk(chunk), 0, paving.Chunk(chunk).Length);
				Array.Clear(plots.Chunk(chunk), 0, plots.Chunk(chunk).Length);
				float[] uses = use.Chunk(chunk);
				for (int k = 0; k < uses.Length; k++)
				{
					if ((Use)uses[k] == Use.Farmland)
					{
						uses[k] = (float)Use.Rural;
					}
				}
			}

			context.Store.SaveGrid(NetworkNode.PavingGrid);
			context.Store.SaveGrid(ParcelNode.PlotGrid);
			context.Store.SaveGrid("use");
		}

		/// The loaded scene's ring, so the editor shows the cleared surface straight away
		private static void Rebuild()
		{
			foreach (FairWeatherTown town in UnityEngine.Object.FindObjectsByType<FairWeatherTown>(FindObjectsSortMode.None))
			{
				town.Build();
			}

			foreach (FairWeatherStructures structures in UnityEngine.Object.FindObjectsByType<FairWeatherStructures>(FindObjectsSortMode.None))
			{
				structures.Build();
			}

			foreach (FairWeatherPaths paths in UnityEngine.Object.FindObjectsByType<FairWeatherPaths>(FindObjectsSortMode.None))
			{
				paths.Build();
			}

			foreach (FairWeatherInstances instances in UnityEngine.Object.FindObjectsByType<FairWeatherInstances>(FindObjectsSortMode.None))
			{
				instances.Reload();
			}
		}

		private static void Write(string path, string json)
		{
			File.WriteAllText(path, json);
			AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
		}
	}
}
