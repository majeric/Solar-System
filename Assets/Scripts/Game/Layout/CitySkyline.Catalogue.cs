using System.Collections.Generic;
using UnityEngine;

namespace Layout
{
	/// The stand-ins' catalogue: which cells hold a tall thing, read once from the baked plan on a worker as the layout starts.
	/// Only the cells that can hold one are read: the cities' tower cells (CityRoles), the special places' cells (the heroes and
	/// landmarks), the energy gardens' cells (their turbines) and the cells the railways run through (WorldCorridors). Nothing
	/// is built and no graph is run: heights come from the composer, the bakes' measured bounds (HeightTable) and the baked heights
	public partial class CitySkyline
	{
		/// What is catalogued at all: a thing whose own range, at two pixels tall, passes the tiles' reach (m). What is drawn of
		/// it is decided by LeastHeight, which may be set in play
		private static float Floor => LayoutTiles.FarReach / LayoutTiles.RangePerMetre;

		/// A thing nothing has measured (HeightTable.Unknown) is taken as this tall for its place in the order and its horizon (m)
		private const float UnknownHeight = 30;

		/// A cell's sites by its number, as they are found
		private sealed class Found
		{
			public readonly Dictionary<int, Site> sites = new Dictionary<int, Site>();

			public Site Of(int cell)
			{
				if (!sites.TryGetValue(cell, out Site site))
				{
					sites[cell] = site = new Site { cell = cell };
				}
				return site;
			}
		}

		/// On a worker: every cell with a tall thing, with what it holds. Each kind in its own try, so one that can't be read
		/// leaves the others standing
		private static List<Site> Catalogue(string folder, string name, ISurface surface, WorldCells cells, List<int> towerCells)
		{
			string packPath = $"{folder}/{name} Cells Plan.pack";
			if (!System.IO.File.Exists(packPath))
			{
				return new List<Site>();
			}
			Found found = new Found();
			using CellPack.Reader pack = new CellPack.Reader(packPath, surface);
			Try("sky towers", name, () => Towers(pack, towerCells, found));
			Try("heroes", name, () => HeroesOf(pack, $"{folder}/{name} Special Places.bytes", found));
			Try("turbines", name, () => Turbines(pack, $"{folder}/{name} Land Use.bytes", found));
			Try("viaducts", name, () => Viaducts(pack, $"{folder}/{name} Corridors.bytes", surface, cells, found));
			List<Site> sites = new List<Site>();
			foreach (KeyValuePair<int, Site> entry in found.sites)
			{
				Site site = entry.Value;
				foreach (Tall thing in site.things)
				{
					site.tallest = Mathf.Max(site.tallest, thing.height);
				}
				foreach (Run run in site.runs)
				{
					site.tallest = Mathf.Max(site.tallest, run.tallest);
				}
				if (site.things.Count + site.runs.Count > 0)
				{
					sites.Add(site);
				}
			}
			sites.Sort((a, b) => a.cell.CompareTo(b.cell));
			return sites;
		}

		private static void Try(string what, string body, System.Action read)
		{
			try
			{
				read();
			}
			catch (System.Exception problem)
			{
				Debug.LogWarning($"Stand-ins: {body}'s {what} couldn't be catalogued, so they have none ({problem.Message})");
			}
		}

		private static Tall Thing(CellPlan plan, CellFeature feature, Kind kind, float height, string name)
		{
			Vector2 facing = new Vector2(Mathf.Cos(feature.facing), Mathf.Sin(feature.facing));
			Vector3 at = plan.ToWorld(feature.at);
			return new Tall { kind = kind, feature = feature, foot = plan.surface.Foot(at), ahead = plan.ToWorld(feature.at + facing) - at, height = height, name = name };
		}

		/// The cities' sky towers (CityPlanner), each as tall as its composer makes it
		private static void Towers(CellPack.Reader pack, List<int> towerCells, Found found)
		{
			List<Heliopause.GeometryNodes.TownPiece> scratch = new List<Heliopause.GeometryNodes.TownPiece>();
			foreach (int cell in towerCells)
			{
				if (cell < 0 || cell >= pack.Count)
				{
					continue;
				}
				CellPlan plan = pack.Read(cell);
				CityPlanner.Gather(plan);
				int number = 0;
				foreach (CellFeature feature in plan.features)
				{
					if (feature.kind != CellFeatureKind.VillageBuilding || (int)feature.size.y - 2 != (int)Heliopause.GeometryNodes.CityComposer.Form.SkyTower)
					{
						continue;
					}
					scratch.Clear();
					float height = Heliopause.GeometryNodes.CityComposer.Compose(Heliopause.GeometryNodes.Provinces.Names[feature.species], Heliopause.GeometryNodes.CityComposer.Form.SkyTower,
						feature.size.x, feature.size.z, feature.seed, feature.warmth, feature.wetness, scratch, feature.scale);
					found.Of(cell).things.Add(Thing(plan, feature, Kind.SkyTower, height, $"Sky Tower {++number} in cell {cell}"));
				}
			}
		}

		/// The settlements' heroes and the landmarks (Heroes), each as tall as its bake measures: a village's mill, a wind
		/// turbine, among the turbines
		private static void HeroesOf(CellPack.Reader pack, string placesPath, Found found)
		{
			if (!System.IO.File.Exists(placesPath))
			{
				return;
			}
			WorldSpecialPlaces places = WorldSpecialPlaces.FromBytes(System.IO.File.ReadAllBytes(placesPath));
			HashSet<int> read = new HashSet<int>();
			foreach (SpecialPlace place in places.Places)
			{
				if (!Heroes.Built(place.kind) || place.cell < 0 || place.cell >= pack.Count || !read.Add(place.cell))
				{
					continue;
				}
				CellPlan plan = pack.Read(place.cell);
				Heroes.Gather(plan);
				foreach (CellFeature feature in plan.features)
				{
					if (feature.kind == CellFeatureKind.Hero)
					{
						Add(plan, feature, (HeroForm)feature.species == HeroForm.WindTurbine ? Kind.Turbine : Kind.Hero, $"{Heroes.Name(feature)} in cell {place.cell}", found);
					}
				}
			}
		}

		/// The energy gardens' wind turbines, which the plan holds as they are, and the meadows' (EnergyGardens.Meadow), planned as the
		/// cell is read: only the third of the cells whose number may carry them are read
		private static void Turbines(CellPack.Reader pack, string usesPath, Found found)
		{
			if (!System.IO.File.Exists(usesPath))
			{
				return;
			}
			LandUse[] uses = WorldLandUse.FromBytes(System.IO.File.ReadAllBytes(usesPath)).Uses;
			for (int cell = 0; cell < uses.Length && cell < pack.Count; cell++)
			{
				bool garden = uses[cell] == LandUse.EnergyGardens;
				if (!garden && !(uses[cell] is LandUse.Meadow or LandUse.Wild && EnergyGardens.MeadowDrawn(cell)))
				{
					continue;
				}
				CellPlan plan = pack.Read(cell);
				if (!garden)
				{
					EnergyGardens.Gather(plan);
				}
				int number = 0;
				foreach (CellFeature feature in plan.features)
				{
					if (feature.kind == CellFeatureKind.WindTurbine)
					{
						Add(plan, feature, Kind.Turbine, $"Wind Turbine {++number} in cell {cell}", found);
					}
				}
			}
		}

		/// A feature drawn from its graph's bake, if it stands tall enough to be seen past the tiles' reach: its height as the
		/// cell's index has it (LayoutEdges.Index), so the hand-over asks for the very entry
		private static void Add(CellPlan plan, CellFeature feature, Kind kind, string name, Found found)
		{
			string key = LayoutEdges.FeatureKey(feature, "", out string graph, out int _);
			float height = HeightTable.Top(graph, key) * feature.scale;
			if (height < Floor)
			{
				return;
			}
			Tall thing = Thing(plan, feature, kind, height, name);
			thing.graph = graph;
			thing.key = key;
			found.Of(plan.cell).things.Add(thing);
		}

		/// A cell's stretch of raised track, before the whole viaduct's height is known
		private sealed class Stretch
		{
			public int cell;
			public Run run;
		}

		/// The railways' viaducts. A line's points are raised where the plan's ground edit leaves the ground alone under them
		/// and they are in no bore (as LayoutEdges.Prepare tells a viaduct), which only the cells' own pieces say; the pieces of
		/// neighbouring cells overlap, so each point, and the deck from it to the next, is the cell's it stands in. A viaduct is
		/// as tall as its tallest point over the baked ground, the whole of it across its cells, so it is drawn whole or not at all
		private static void Viaducts(CellPack.Reader pack, string corridorsPath, ISurface surface, WorldCells cells, Found found)
		{
			if (!System.IO.File.Exists(corridorsPath))
			{
				return;
			}
			WorldCorridors corridors = WorldCorridors.FromBytes(System.IO.File.ReadAllBytes(corridorsPath));
			Dictionary<int, List<int>> linesIn = new Dictionary<int, List<int>>();
			float[][] over = new float[corridors.Corridors.Length][];
			for (int l = 0; l < corridors.Corridors.Length; l++)
			{
				Corridor corridor = corridors.Corridors[l];
				if (!WorldCorridors.IsRailway(corridor.kind) || corridor.track == null)
				{
					continue;
				}
				over[l] = new float[corridor.points.Length];
				System.Array.Fill(over[l], float.NaN);
				int last = -1;
				foreach (Vector3 point in corridor.points)
				{
					int cell = cells.CellAt(point);
					if (cell == last || cell < 0 || cell >= pack.Count)
					{
						continue;
					}
					last = cell;
					if (!linesIn.TryGetValue(cell, out List<int> lines))
					{
						linesIn[cell] = lines = new List<int>();
					}
					if (!lines.Contains(l))
					{
						lines.Add(l);
					}
				}
			}
			if (linesIn.Count == 0)
			{
				return;
			}
			WorldHeights heights = null;
			try
			{
				heights = FarmPlanner.HeightsFor(surface);
			}
			catch (System.Exception)
			{
				// (no baked heights: every viaduct is taken as tall)
			}
			List<Stretch> stretches = new List<Stretch>();
			foreach (KeyValuePair<int, List<int>> entry in linesIn)
			{
				int cell = entry.Key;
				CellPlan plan = pack.Read(cell);
				Color32 stone = Heliopause.GeometryNodes.PathStyle.Stone(surface == SphereSurface.Instance ? Heliopause.GeometryNodes.Provinces.Of(plan.region, plan.seed.normalized) : null);
				foreach (CellPiece piece in plan.pieces)
				{
					if (!WorldCorridors.IsRailway(piece.kind) || piece.track == null || piece.editHeight == null)
					{
						continue;
					}
					int n = piece.points.Length;
					Vector3[] world = new Vector3[n];
					bool[] raised = new bool[n], owned = new bool[n];
					for (int k = 0; k < n; k++)
					{
						world[k] = plan.ToWorld(piece.points[k]);
						raised[k] = float.IsNaN(piece.editHeight[k]) && !(piece.bore != null && piece.bore[k]);
						owned[k] = raised[k] && cells.CellAt(world[k]) == cell;
					}
					int line = LineOf(piece, world, corridors, entry.Value);
					float own = 0;
					for (int k = 0; k < n; k++)
					{
						if (!owned[k])
						{
							continue;
						}
						float high = heights != null ? piece.track[k] - heights.HeightAt(world[k]) : UnknownHeight;
						own = Mathf.Max(own, high);
						if (line >= 0 && piece.firstPoint + k < over[line].Length)
						{
							over[line][piece.firstPoint + k] = high;
						}
					}
					// The deck from each point this cell owns to the next raised one, in unbroken stretches
					int start = 0;
					while (start < n - 1)
					{
						if (!owned[start] || !raised[start + 1])
						{
							start++;
							continue;
						}
						int end = start;
						while (end < n - 1 && owned[end] && raised[end + 1])
						{
							end++;
						}
						Run run = new Run { line = line, first = piece.firstPoint + start, feet = new Vector3[end - start + 1], track = new float[end - start + 1], tallest = own, stone = stone };
						for (int k = start; k <= end; k++)
						{
							run.feet[k - start] = surface.Foot(world[k]);
							run.track[k - start] = piece.track[k];
						}
						stretches.Add(new Stretch { cell = cell, run = run });
						start = end;
					}
				}
			}
			// Each whole viaduct's height: its tallest point, along the line across its cells
			for (int l = 0; l < over.Length; l++)
			{
				float[] high = over[l];
				for (int p = 0; high != null && p < high.Length; p++)
				{
					if (float.IsNaN(high[p]))
					{
						continue;
					}
					int end = p;
					float tallest = high[p];
					while (end + 1 < high.Length && !float.IsNaN(high[end + 1]))
					{
						tallest = Mathf.Max(tallest, high[++end]);
					}
					for (int k = p; k <= end; k++)
					{
						high[k] = tallest;
					}
					p = end;
				}
			}
			foreach (Stretch stretch in stretches)
			{
				Run run = stretch.run;
				if (run.line >= 0 && run.first < over[run.line].Length && !float.IsNaN(over[run.line][run.first]))
				{
					run.tallest = over[run.line][run.first];
				}
				if (run.tallest >= Floor)
				{
					found.Of(stretch.cell).runs.Add(run);
				}
			}
		}

		/// Which of a cell's lines a piece is of: the one of its kind whose points are the piece's, at the piece's place along
		/// it; -1 if none is
		private static int LineOf(CellPiece piece, Vector3[] world, WorldCorridors corridors, List<int> lines)
		{
			const float same = 3;
			int middle = world.Length / 2;
			foreach (int l in lines)
			{
				Corridor corridor = corridors.Corridors[l];
				if (corridor.kind != piece.kind || piece.firstPoint < 0 || piece.firstPoint + world.Length > corridor.points.Length)
				{
					continue;
				}
				if ((corridor.points[piece.firstPoint + middle] - world[middle]).sqrMagnitude < same * same)
				{
					return l;
				}
			}
			return -1;
		}
	}
}
