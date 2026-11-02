using System.Linq;
using System.Text;
using UnityEngine;

namespace Layout
{
	/// Every step of a body's world layout baked again in order, from its heights down to the cell plans, with the
	/// layout asset's settings: the World Layout window's buttons one after another. For when the ground itself changes
	/// (the planet's shape), so everything planned on it is planned again. Long (minutes): run it from an update
	/// callback, not a 5 s eval (the unity-editor-ops skill)
	public static class WorldLayoutBakeAll
	{
		private static readonly string[] StepNames =
		{
			"heights", "cells", "shore", "climate", "rivers", "lakes", "regions", "settlements", "railways", "land use", "woods and wild", "special places",
			"clearing the old lanes and edits", "curves and crossings", "lanes", "ground edits", "streets and cell plans"
		};

		/// From a step on (by its name below, e.g. "cells"), or from the heights when none is given
		public static string All(string bodyName, string from = null)
		{
			BakeProgress.Begin(bodyName, string.IsNullOrEmpty(from) ? StepNames : StepNames.SkipWhile(name => name != from));
			try
			{
				string report = Bake(bodyName, from);
				BakeProgress.End(report);
				return report;
			}
			catch (System.Exception e)
			{
				BakeProgress.Fail(e.Message);
				throw;
			}
		}

		private static string Bake(string bodyName, string from)
		{
			LayoutSettings settings = LayoutSettingsAssets.For(bodyName);
			StringBuilder report = new StringBuilder();
			System.Diagnostics.Stopwatch watch = System.Diagnostics.Stopwatch.StartNew();
			bool started = string.IsNullOrEmpty(from);
			void Step(string name, System.Func<string> step)
			{
				started |= name == from;
				if (!started)
				{
					return;
				}
				System.Diagnostics.Stopwatch one = System.Diagnostics.Stopwatch.StartNew();
				BakeProgress.Started(name);
				string result = step();
				BakeProgress.Finished(name);
				report.AppendLine($"{name} ({one.Elapsed.TotalSeconds:F0} s): {result}");
				Debug.Log($"World layout bake, {name}: {result}");
			}

			Step("heights", () => WorldHeightsBaker.BakeAndSave(bodyName) + "\n" + WorldHeightsBaker.BakeHeightMap(bodyName, settings.mapWidth));
			Step("cells", () => WorldCellsBaker.MakeAndSave(bodyName, settings.cells));
			Step("shore", () => WorldShoreBaker.LabelAndSave(bodyName, settings.shore));
			Step("climate", () => WorldClimateBaker.WorkAndSave(bodyName));
			Step("rivers", () => WorldRiversBaker.WorkAndSave(bodyName, settings.rivers));
			Step("lakes", () => WorldLakesBaker.WorkAndSave(bodyName, settings.lakes, settings.rivers));
			Step("regions", () => WorldRegionsBaker.GrowAndSave(bodyName, settings.regions));
			Step("settlements", () => WorldSettlementsBaker.PlaceAndSave(bodyName, settings.settlements));
			Step("railways", () => WorldRoutesBaker.RouteAndSave(bodyName, settings.routes));
			Step("land use", () => WorldLandUseBaker.WorkAndSave(bodyName, settings.landUse));
			Step("woods and wild", () => WorldCoverBaker.WorkAndSave(bodyName, settings.cover));
			Step("special places", () => WorldSpecialPlacesBaker.FindAndSave(bodyName, settings.specialPlaces));
			// The lanes and edits of the last bake were made for the old cells, and gathering the claims reads them: gone
			// until they are made again below
			Step("clearing the old lanes and edits", () =>
			{
				System.IO.File.Delete(WorldLanesBaker.PathFor(bodyName));
				System.IO.File.Delete(WorldGroundEditsBaker.PathFor(bodyName));
				return "cleared";
			});
			Step("curves and crossings", () => WorldCorridorsBaker.ShapeAndSave(bodyName, settings.corridors) + "\n" + WorldClaimsBaker.GatherAndSave(bodyName, settings.claims));
			Step("lanes", () => WorldLanesBaker.LayAndSave(bodyName, settings.lanes) + "\n" + WorldClaimsBaker.GatherAndSave(bodyName, settings.claims));
			Step("ground edits", () => WorldGroundEditsBaker.WorkAndSave(bodyName, settings.groundEdits) + "\n" + WorldClaimsBaker.GatherAndSave(bodyName, settings.claims));
			Step("streets and cell plans", () => WorldStreetsBaker.LayAndSave(bodyName, settings.streets) + "\n" + CellPackBaker.CutAndSave(bodyName) + "\n" + WaySeatsBaker.WorkAndSave(bodyName));
			report.AppendLine($"All in {watch.Elapsed.TotalMinutes:F1} min");
			return report.ToString();
		}
	}
}
