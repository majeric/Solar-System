using System.Collections.Generic;
using System.Linq;
using System.Text;
using Heliopause.GeometryNodes;
using UnityEngine;

namespace Layout
{
	/// Each kind of placed thing's way of meeting the ground (Heliopause.GeometryNodes.GroundMeeting), in one place: every CellFeatureKind
	/// must name one here (Of throws for a kind that doesn't, and the report lists it first), and the kits' own kinds come from
	/// GroundRule.KitKinds. See docs/props-ground-strategies.md
	public static class PropGround
	{
		/// Where the report goes, from the project's folder
		public const string ReportPath = "Temp/props-ground-report.txt";

		/// Kinds connected on less than this slope (degrees) are listed first
		public const float Worry = 15;

		/// A cell feature's kind (species where it matters) and its strategy
		public static GroundKind Of(CellFeatureKind kind, int species = 0)
		{
			switch (kind)
			{
				case CellFeatureKind.Tree:
					return new GroundKind("Street, lane and junction tree", GroundMeeting.Rooted, 0.3f, 0, "LayoutEdges.Sink only");
				case CellFeatureKind.Signpost:
					return new GroundKind("Fingerpost", GroundMeeting.Rooted, 0.15f, 0, "LayoutEdges.Sink only");
				case CellFeatureKind.SolarArray:
					return Kit("Ground solar array");
				case CellFeatureKind.SolarGarden:
				case CellFeatureKind.SolarStem:
				case CellFeatureKind.SolarHead:
				case CellFeatureKind.SolarPetal:
				case CellFeatureKind.SolarTruss:
					return new GroundKind("Solar flower (stem; base not established)", GroundMeeting.Rooted, 0.6f, 0, "EnergyPlanter, LayoutEdges.Moves");
				case CellFeatureKind.WindTurbine:
					return Kit("Wind turbine");
				case CellFeatureKind.Bench:
					return new GroundKind("Bench", GroundMeeting.Legs, 1.7f, 0, "Props/Bench, leg depth not established");
				case CellFeatureKind.FarmBuilding:
					return new GroundKind("Farm building and field greenhouse (yard bed + 3 m foundation)", GroundMeeting.ReservedBed, 20, VillageKit.FoundationDepth,
						"FarmPlanner.YardPads, FarmFormGraphs.Foundation");
				case CellFeatureKind.CropPatch:
					return new GroundKind("Crop plant, orchard tree", GroundMeeting.Rooted, 0.3f, 0, "each plant its own point");
				case CellFeatureKind.TownBuilding:
					return Kit("Trial town form (non-composed, largest)");
				case CellFeatureKind.VillageBuilding:
					return Kit("Village earth house");
				case CellFeatureKind.AncientSite:
					return new GroundKind("Ancient site (pad; Footing blocks see no ground)", GroundMeeting.ReservedBed, 26, 0.3f, "AncientSites pads, LandmarkGraphs Footing");
				case CellFeatureKind.WildPlant:
					return WildPlanting.GraphOf(species) == "Landscape/Graphs/Rock"
						? new GroundKind("Rock, boulder (largest 2.4 m)", GroundMeeting.None, 2.4f, 0, "WildPlanting Boulder, Rock graph depth not established")
						: new GroundKind("Wild plant", GroundMeeting.Rooted, 0.4f, 0, "WildPlanting");
				case CellFeatureKind.Hero:
					return new GroundKind("Hero building (pad + Foundation node)", GroundMeeting.ReservedBed, 43, HeroFooting, "Heroes.Pads, CivicGraphs Finish");
				default:
					throw new System.ArgumentException($"{kind} names no way of meeting the ground: add it to PropGround.Of");
			}
		}

		/// How far a civic hero's Foundation node reaches below its pad for its largest footprint (m)
		public static float HeroFooting => GroundRule.Depth(43, GroundRule.HeroSlope);

		/// The layout's own kinds that are not cell features: what stands along the ways and the railway (read, not owned, here)
		private static IEnumerable<GroundKind> LayoutKinds()
		{
			yield return new GroundKind("Woods", GroundMeeting.Rooted, 0.4f, 0.3f, "LayoutWoods sink + slope term");
			yield return new GroundKind("Field wall", GroundMeeting.FoundationBase, 4, 0.5f, "BoundaryGraphs, foot 0.5 under a 4 m step");
			yield return new GroundKind("Garden wall, fence", GroundMeeting.FoundationBase, 4, 0.4f, "BoundaryGraphs");
			yield return new GroundKind("Hedge", GroundMeeting.Rooted, 4, 0.15f, "BoundaryGraphs Hedge Line foot");
			yield return new GroundKind("Paths, lanes, verges", GroundMeeting.FollowsGround, 0, 0, "LaidStrip");
			yield return new GroundKind("Join tiles", GroundMeeting.ReservedBed, 0, 0, "WaySeats");
			yield return new GroundKind("Railway track, turnouts", GroundMeeting.ReservedBed, 0, 0, "WorldGroundEdits");
			yield return new GroundKind("Viaduct stone pier", GroundMeeting.Legs, 6, 1.5f, "LayoutEdges.Piers PierSink");
			yield return new GroundKind("Lane-bridge pier", GroundMeeting.Legs, 6, 1.5f, "LayoutEdges PierSink");
			yield return new GroundKind("Station (bench + 0.4 m plinth foot)", GroundMeeting.ReservedBed, 34, 0.4f, "WorldStreets bench, RailGraphs.Stations PlinthFoot");
			yield return new GroundKind("Tunnel portal", GroundMeeting.ReservedBed, 0, 6, "WorldTunnels.Ground, wall foot -6 m");
			yield return new GroundKind("Bank face, culvert", GroundMeeting.ReservedBed, 0, 0.6f, "BankFaceKit Footing + edit");
		}

		/// Every kind: each cell feature kind once (by name), the kits' kinds, the layout's own
		public static List<GroundKind> All(List<string> unnamed)
		{
			Dictionary<string, GroundKind> found = new Dictionary<string, GroundKind>();
			foreach (CellFeatureKind kind in System.Enum.GetValues(typeof(CellFeatureKind)))
			{
				int species = kind == CellFeatureKind.WildPlant ? 19 : 0;
				try
				{
					GroundKind k = Of(kind, species);
					found[k.Name] = k;
					if (kind == CellFeatureKind.WildPlant)
					{
						GroundKind plant = Of(kind, 0);
						found[plant.Name] = plant;
					}
				}
				catch (System.ArgumentException)
				{
					unnamed.Add(kind.ToString());
				}
			}
			foreach (GroundKind k in GroundRule.KitKinds().Concat(LayoutKinds()))
			{
				found[k.Name] = k;
			}
			return found.Values.ToList();
		}

		/// Writes the report (Temp/props-ground-report.txt): kinds with no strategy or connected on less than Worry degrees first; returns
		/// its summary line
		public static string Report()
		{
			List<string> unnamed = new List<string>();
			List<GroundKind> kinds = All(unnamed);
			List<GroundKind> worry = kinds.Where(k => k.Meeting == GroundMeeting.None || k.Steepest < Worry).OrderBy(k => k.Steepest).ToList();
			List<GroundKind> fine = kinds.Except(worry).OrderBy(k => k.Name).ToList();
			StringBuilder s = new StringBuilder();
			string summary = $"{kinds.Count} kinds: {kinds.Count(k => k.Meeting == GroundMeeting.None)} with no strategy, {worry.Count} under {Worry} degrees or none, " +
			                 $"{unnamed.Count} feature kinds unnamed{(unnamed.Count > 0 ? " (" + string.Join(", ", unnamed) + ")" : "")}";
			s.AppendLine("Props and the ground (Layout.PropGround.Report), " + System.DateTime.Now.ToString("yyyy-MM-dd HH:mm"));
			s.AppendLine(summary);
			s.AppendLine();
			s.AppendLine("kind | strategy | footprint m | depth below ground m | steepest connected (deg) | evidence");
			foreach (GroundKind k in worry.Concat(fine))
			{
				if (k.Equals(fine.FirstOrDefault()) && worry.Count > 0)
				{
					s.AppendLine("---- the rest");
				}
				s.AppendLine($"{k.Name} | {k.Meeting} | {k.Footprint:0.#} | {k.Depth:0.##} | {k.Steepest:0.#} | {k.Evidence}");
			}
			System.IO.File.WriteAllText(ReportPath, s.ToString());
			return summary;
		}

		private static GroundKind Kit(string name) => GroundRule.KitKinds().First(k => k.Name == name);
	}
}
