using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using Layout;
using UnityEditor;
using UnityEngine;

namespace DualContour
{
	/// The dual contouring world's menu: making its scene, and a dry run that counts, without playing, what a look
	/// would otherwise have to find
	public static class DualContourMenu
	{
		public const string ScenePath = "Assets/Scenes/DualContourPlanetWorkshop.unity";
		private const string Source = "Assets/Scenes/PlanetWorkshop.unity";
		public const string ReportPath = "Temp/dual-contour-dry-run.txt";

		/// The world's scene is the Planet Workshop's, copied: the world installs itself in any scene whose name holds
		/// "DualContour" (DualContourWorld.Install), so the copy needs nothing added
		[MenuItem("Heliopause/World/Dual Contour/Make the Workshop Scene")]
		public static void MakeScene()
		{
			UnityEngine.Debug.Log(Make());
		}

		public static string Make()
		{
			return Make(Source, ScenePath);
		}

		public const string SystemScenePath = "Assets/Scenes/DualContourSolarSystem.unity";
		private const string SystemSource = "Assets/Scenes/LargeSolarSystem.unity";

		/// The whole game on this world's ground (Majeric, 2026-11-29: "Create a solar system scene"): the solar system's
		/// scene as it is saved, copied under a name that holds "DualContour", so the astronaut, the ship and the trains
		/// are there and Humble Abode's near ground is this world's. A copy: made again whenever the solar system's scene
		/// has changed and this one should follow it
		[MenuItem("Heliopause/World/Dual Contour/Make the Solar System Scene")]
		public static void MakeSystemScene()
		{
			UnityEngine.Debug.Log(MakeSystem());
		}

		public static string MakeSystem()
		{
			return Make(SystemSource, SystemScenePath);
		}

		private static string Make(string source, string path)
		{
			if (EditorApplication.isPlaying)
			{
				return "not while playing";
			}
			if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().path == path)
			{
				return $"{path} is the open scene: open another first";
			}
			if (File.Exists(path))
			{
				AssetDatabase.DeleteAsset(path);
			}
			return AssetDatabase.CopyAsset(source, path) ? $"made {path} from {source}" : $"could not copy {source}";
		}

		[MenuItem("Heliopause/World/Dual Contour/Dry Run at Cell 8431")]
		public static void DryRunMenu()
		{
			UnityEngine.Debug.Log(DryRun(8431, 200));
		}

		/// Every bore the layout planned, longest first: its railway, how long it is, how high the hill stands over its
		/// track, and the cell at its middle and at each mouth, for choosing where to look
		public static string Tunnels()
		{
			DualContourWorld.Read(DualContourWorld.Files(DualContourWorld.Body), DualContourWorld.Body, 0, out WorldCells cells, out CellPack.Reader reader, out GroundRecipe recipe, out List<RiverCourse> _,
				out WorldLakes _, out List<RailCourse> railways);
			reader.Dispose();
			List<(float length, string line)> found = new List<(float, string)>();
			foreach (RailCourse course in railways)
			{
				for (int i = 0; i < course.bore.Length; i++)
				{
					if (!course.bore[i])
					{
						continue;
					}
					int first = i;
					float length = 0, cover = 0;
					for (; i < course.bore.Length && course.bore[i]; i++)
					{
						length += i > first ? Vector3.Distance(course.directions[i], course.directions[i - 1]) * recipe.BaseRadius : 0;
						cover = Mathf.Max(cover, recipe.Heights.HeightAt(course.directions[i]) - course.track[i]);
					}
					int last = i - 1;
					found.Add((length, $"railway {course.corridor}: {length:F0} m, the hill up to {cover:F0} m over the track; cell {cells.CellAt(course.directions[(first + last) / 2] * recipe.BaseRadius)} at its middle, {cells.CellAt(course.directions[first] * recipe.BaseRadius)} and {cells.CellAt(course.directions[last] * recipe.BaseRadius)} at its mouths"));
				}
			}
			found.Sort((a, b) => b.length.CompareTo(a.length));
			StringBuilder report = new StringBuilder();
			foreach ((float _, string line) in found)
			{
				report.AppendLine(line);
			}
			return report.ToString();
		}

		/// The embankments this world makes, tallest first (twenty of them): each run of points on a bank, its railway,
		/// its length, how tall it stands, how much of it the layout had on a viaduct, and the cell at its tallest
		public static string Banks()
		{
			DualContourWorld.Read(DualContourWorld.Files(DualContourWorld.Body), DualContourWorld.Body, 0, out WorldCells cells, out CellPack.Reader reader, out GroundRecipe recipe, out List<RiverCourse> _,
				out WorldLakes _, out List<RailCourse> railways);
			reader.Dispose();
			List<(float tall, string line)> found = new List<(float, string)>();
			int points = 0;
			foreach (RailCourse course in railways)
			{
				for (int i = 0; i < course.open.Length; i++)
				{
					if (!course.open[i] || course.track[i] - recipe.Heights.HeightAt(course.directions[i]) < 0.3f)
					{
						continue;
					}
					int first = i, tallestAt = i;
					float tallest = 0;
					for (; i < course.open.Length && course.open[i] && course.track[i] - recipe.Heights.HeightAt(course.directions[i]) >= 0.3f; i++)
					{
						float tall = course.track[i] - recipe.Heights.HeightAt(course.directions[i]);
						if (tall > tallest)
						{
							tallest = tall;
							tallestAt = i;
						}
					}
					points += i - first;
					found.Add((tallest, $"railway {course.corridor}: {(i - first) * 10} m, as tall as {tallest:F1} m; cell {cells.CellAt(course.directions[tallestAt] * recipe.BaseRadius)} at its tallest"));
				}
			}
			found.Sort((a, b) => b.tall.CompareTo(a.tall));
			StringBuilder report = new StringBuilder();
			report.AppendLine($"{found.Count} embankments, {points * 10 / 1000f:F1} km in all");
			for (int i = 0; i < found.Count && i < 20; i++)
			{
				report.AppendLine(found[i].line);
			}
			return report.ToString();
		}

		/// The ground round a cell's middle worked out and meshed in edit mode, and read back in numbers: how long the
		/// densities and the meshing took, how many triangles, and the two things the recipe is for. For each river
		/// station in reach, whether the ground along its middle lies at its bed, and whether the ground a bank's
		/// width either side stands over the water (a river in its bed). For each building, how far the ground under
		/// its foot's middle and corners stands from its plot's level. Writes ReportPath and returns it. On any body with a
		/// baked layout: Humble Abode, or Fair Weather's ring (DualContourWorld.RingBody), whose chart is anchored at the cell
		public static string DryRun(int cell, float reach, string body = DualContourWorld.Body)
		{
			StringBuilder report = new StringBuilder();
			string[] files = DualContourWorld.Files(body);
			Stopwatch watch = Stopwatch.StartNew();
			// (the ring's chart continuous about the cell's place along it)
			float anchor = body == DualContourWorld.RingBody ? FairWeather.GroundSpace.Ring.FromLocal(WorldCells.FromBytes(File.ReadAllBytes(files[1])).Seeds[cell]).x : 0;
			DualContourWorld.Read(files, body, anchor, out WorldCells cells, out CellPack.Reader reader, out GroundRecipe recipe, out List<RiverCourse> rivers, out WorldLakes lakes,
				out List<RailCourse> railways);
			GroundFrame frame = recipe.Frame;
			report.AppendLine($"{body}: read {watch.ElapsedMilliseconds} ms: {rivers.Count} rivers, {recipe.ChannelCount} channel reaches, {railways.Count} railways, {recipe.RailCount} cuttings and bores");

			Vector3 at = frame.Lift(frame.FootOf(cells.Seeds[cell]), recipe.BaseRadius);
			Vector3 here = frame.Foot(at);
			ConcurrentBag<float[]> densities = new ConcurrentBag<float[]>();
			HashSet<int> planned = new HashSet<int>();
			watch.Restart();
			GroundShapes.CarriedRuns = new System.Collections.Concurrent.ConcurrentQueue<string>();
			DualContourWorld.Round round = DualContourWorld.Work(recipe, cells, reader, planned, densities, at, reach, new Dictionary<Vector3Int, int>(), new HashSet<int>(), reach);
			List<string> carriedRuns = new List<string>(GroundShapes.CarriedRuns);
			GroundShapes.CarriedRuns = null;
			reader.Dispose();
			report.AppendLine($"densities {watch.ElapsedMilliseconds} ms: {round.wanted.Count} boxes with ground, {round.cells.Count} cells read, {round.buildings.Count} buildings, {recipe.PlotCount} plots, {recipe.Ways.Count} stretches of way; plans {round.plansMs:F0} ms, {round.worked} boxes' densities {round.fillsMs:F0} ms");
			if (frame is StripFrame band)
			{
				// The ring's band: how far along and across its boxes reach, and which of the old floor's chunks it covers whole
				float leastS = float.PositiveInfinity, mostS = float.NegativeInfinity, leastA = float.PositiveInfinity, mostA = float.NegativeInfinity;
				float least = float.PositiveInfinity, most = float.NegativeInfinity;
				foreach (Vector3Int box in round.wanted)
				{
					leastS = Mathf.Min(leastS, box.x * recipe.BoxSize - here.x);
					mostS = Mathf.Max(mostS, (box.x + 1) * recipe.BoxSize - here.x);
					leastA = Mathf.Min(leastA, box.z * recipe.BoxSize);
					mostA = Mathf.Max(mostA, (box.z + 1) * recipe.BoxSize);
					least = Mathf.Min(least, box.y * recipe.BoxSize);
					most = Mathf.Max(most, (box.y + 1) * recipe.BoxSize);
				}
				HashSet<int> covered = DualContourWorld.FloorCovered(band.Space, here.x, reach);
				List<int> coveredList = new List<int>(covered);
				coveredList.Sort();
				report.AppendLine($"ring: boxes from {leastS:F0} to {mostS:F0} m along the view, {leastA:F0} to {mostA:F0} m across (the floor's edges at -{band.Space.HalfWidth:F0} and {band.Space.HalfWidth:F0}; the ground stops {DualContourWorld.Voxel:F0} m into each wall and {GroundRecipe.RingFloorDepth:F0} m under the floor), heights {least:F0} to {most:F0} m; {covered.Count} of the old floor's {band.Space.Chunks} chunks stand down: {string.Join(", ", coveredList)}");
				// The canal across the middle, at the view and half the reach either way along: the shaped ground's height
				GroundRecipe.Scratch canalScratch = new GroundRecipe.Scratch();
				foreach (float along in new[] { -reach / 2, 0, reach / 2 })
				{
					StringBuilder line = new StringBuilder($"canal at {along:F0} m along:");
					foreach (float a in new[] { -40f, -30f, -22f, -16f, -8f, 0f, 8f, 16f, 22f, 30f, 40f })
					{
						Vector3 foot = new Vector3(here.x + along, 0, a);
						line.Append($" {a:F0}: {recipe.RadiusAt(foot, canalScratch):F2}");
					}
					report.AppendLine(line.ToString());
				}
			}

			// Meshed on the GPU, to the end
			ComputeShader compute = Resources.Load<ComputeShader>("DualContour/DualContouring");
			if (!compute)
			{
				report.AppendLine("no DualContour/DualContouring compute shader");
			}
			else
			{
				GameObject holder = new GameObject("Dual Contour Dry Run") { hideFlags = HideFlags.HideAndDontSave };
				GroundMesher mesher = new GroundMesher(compute, DualContourWorld.Cells, DualContourWorld.Voxel, frame.Flat ? 1 : 1 / recipe.BaseRadius, 16);
				if (frame is StripFrame strip)
				{
					mesher.RingRadius = strip.Space.Radius;
					mesher.RingStep = 2 * Mathf.PI / strip.Space.Chunks;
				}
				List<GroundChunk> chunks = new List<GroundChunk>();
				watch.Restart();
				foreach ((Vector3Int box, float[] density, int faces) in round.fills)
				{
					GroundChunk chunk = new GroundChunk(box, frame.Flat ? recipe.BoxSize : recipe.BoxSize / recipe.BaseRadius, holder.transform, null, 0) { Density = density, Faces = faces };
					chunks.Add(chunk);
					mesher.Request(chunk, true);
				}
				mesher.Flush();
				int colliders = 0, empty = 0;
				foreach (GroundChunk chunk in chunks)
				{
					colliders += chunk.HasCollider ? 1 : 0;
					empty += chunk.IndexCount == 0 ? 1 : 0;
				}
				// The bed as the vertices carry it, read from the colliders' meshes (the drawn ones never leave the GPU)
				int bedVertices = 0, bedInside = 0, bedBad = 0;
				float bedLeast = float.PositiveInfinity, bedMost = float.NegativeInfinity;
				List<Vector2> beds = new List<Vector2>();
				foreach (GroundChunk chunk in chunks)
				{
					MeshCollider collider = chunk.Holder.GetComponent<MeshCollider>();
					if (!collider.sharedMesh)
					{
						continue;
					}
					collider.sharedMesh.GetUVs(0, beds);
					foreach (Vector2 bed in beds)
					{
						bedVertices++;
						if (float.IsNaN(bed.x) || float.IsInfinity(bed.x))
						{
							bedBad++;
							continue;
						}
						bedInside += bed.x > 0 ? 1 : 0;
						bedLeast = Mathf.Min(bedLeast, bed.x);
						bedMost = Mathf.Max(bedMost, bed.x);
					}
				}
				report.AppendLine($"beds: {bedInside:N0} of {bedVertices:N0} vertices inside a bed, from {bedLeast:F2} to {bedMost:F2} m, {bedBad} not a number");
				report.AppendLine($"meshing {watch.ElapsedMilliseconds} ms: {mesher.MeshedChunks} chunks, {mesher.MeshedVertices:N0} vertices, {mesher.MeshedIndices / 3:N0} triangles, {colliders} colliders, {empty} chunks came back empty");
				foreach (GroundChunk chunk in chunks)
				{
					chunk.Release();
				}
				mesher.Dispose();
				Object.DestroyImmediate(holder);
			}

			// Rivers in their beds
			GroundRecipe.Scratch scratch = new GroundRecipe.Scratch();
			float cosine = Mathf.Cos(reach / Mathf.Max(recipe.BaseRadius, 1));
			// (whether a foot is out of reach: by the angle on the sphere, across the chart on the ring)
			// (on the ring a band the floor's whole width, as the world walks it)
			bool Far(Vector3 foot) => frame.Flat ? Mathf.Abs(foot.x - here.x) > reach : Vector3.Dot(foot, at.normalized) < cosine;
			int stations = 0, offBed = 0, dryBanks = 0, rises = 0, hollows = 0, lakeStations = 0, dryHollows = 0;
			float worstHollow = 0;
			StringBuilder hollowsSeen = new StringBuilder();
			int river = -1;
			float worstBed = 0;
			int culverted = 0;
			int bedDrawn = 0, bedPast = 0;
			foreach (RiverCourse course in rivers)
			{
				river++;
				float last = float.PositiveInfinity;
				for (int i = 0; i < course.directions.Length; i++)
				{
					Vector3 direction = course.directions[i];
					if (Far(direction))
					{
						last = float.PositiveInfinity;
						continue;
					}
					stations++;
					float ground = recipe.RadiusAt(direction, scratch) - recipe.BaseRadius;
					float over = ground - course.bed[i];
					if (course.inLake[i])
					{
						// The lake's own water is drawn here, not the river's
						lakeStations++;
						last = float.PositiveInfinity;
						continue;
					}
					if (over < -0.3f)
					{
						// (with no lake's water within 30 m, the river's water lies over lower ground than its bed with nothing to hold it)
						bool dry = lakes == null || float.IsNaN(lakes.SurfaceAt(frame.ToSurface(frame.Lift(direction, recipe.BaseRadius)), 30));
						dryHollows += dry ? 1 : 0;
						worstHollow = dry ? Mathf.Max(worstHollow, -over) : worstHollow;
						if (dry && -over > 2)
						{
							hollowsSeen.AppendLine($"  river {river} station {i} of {course.directions.Length}: bed {course.bed[i]:F2}, natural ground {recipe.HeightAt(direction):F2}, shaped ground {ground:F2}, half {course.half[i]:F1}");
						}
						// The natural ground lies under the bed: a hollow the river fills (a lake), not a fault of the channel
						hollows++;
						last = float.PositiveInfinity;
						continue;
					}
					// Under a railway's embankment the river goes through in its culvert: the ground from above is the bank's top,
					// and what counts is the barrel's air over the bed and the bed under it
					if (over > 0.3f && recipe.At(frame.Lift(direction, recipe.BaseRadius + course.bed[i] + 0.8f), scratch) > 0
					    && recipe.At(frame.Lift(direction, recipe.BaseRadius + course.bed[i] - 0.5f), scratch) < 0)
					{
						culverted++;
						last = float.PositiveInfinity;
						continue;
					}
					worstBed = Mathf.Max(worstBed, over);
					offBed += over > 0.3f ? 1 : 0;
					// (the ground at the river's middle is to be drawn as bed)
					recipe.Density(frame.Lift(direction, recipe.BaseRadius + ground), scratch);
					bedDrawn += scratch.bed > 0 ? 1 : 0;
					rises += ground > last + 0.05f ? 1 : 0;
					last = ground;

					// Past the water's edge either side the ground stands over the water
					Vector3 ahead = course.directions[Mathf.Min(i + 1, course.directions.Length - 1)] - course.directions[Mathf.Max(i - 1, 0)];
					Vector3 across = Vector3.Cross(frame.FootUp(direction), ahead).normalized;
					float water = course.bed[i] + LayoutRivers.WaterDepth;
					float edge = course.half[i] + LayoutRivers.WaterDepth * GroundRecipe.BankRun + 2;
					for (int side = -1; side <= 1; side += 2)
					{
						float bank = recipe.RadiusAt(frame.Lift(direction, recipe.BaseRadius) + across * (edge * side), scratch) - recipe.BaseRadius;
						dryBanks += bank < water ? 1 : 0;
						// (and 4 m past the water's edge it is not)
						Vector3 past = frame.Foot(frame.Lift(direction, recipe.BaseRadius) + across * ((edge + 2) * side));
						recipe.Density(frame.Lift(past, recipe.RadiusAt(past, scratch)), scratch);
						bedPast += scratch.bed > 0 ? 1 : 0;
					}
				}
			}
			report.AppendLine($"rivers: {stations} stations in reach; {lakeStations} the lake's own water; {culverted} in a culvert under an embankment; {hollows} more where the cut lies deeper than the bed ({dryHollows} away from any lake, by as much as {worstHollow:F2} m: steep stretches, where the next reach's cut reaches back upstream and the water is the deeper for it); {offBed} with the ground over the bed by more than 0.3 m (worst {worstBed:F2} m); {rises} where the bed rises downstream; {dryBanks} bank points under the water's level; the ground drawn as bed at {bedDrawn} of the stations' middles, and at {bedPast} points 4 m past the water's edge");

			report.Append(hollowsSeen);

			// Railways in their cuttings and bores
			int boreStations = 0, headroom = 0, roofed = 0, floored = 0, cutStations = 0, offTrack = 0, bankStations = 0, offBank = 0, carried = 0;
			float worstTrack = 0, deepestCut = 0, deepestBore = 0, tallestBank = 0, worstBank = 0;
			foreach (RailCourse course in railways)
			{
				for (int i = 0; i < course.directions.Length; i++)
				{
					Vector3 direction = course.directions[i];
					if (Far(direction))
					{
						continue;
					}
					float track = recipe.BaseRadius + course.track[i];
					float natural = recipe.HeightAt(direction) - course.track[i];
					if (course.bore[i])
					{
						// A train's room is air, the hill is over the crown, and the floor is under the ballast
						boreStations++;
						deepestBore = Mathf.Max(deepestBore, natural);
						headroom += recipe.At(frame.Lift(direction, track + 2.5f), scratch) > 0 ? 1 : 0;
						roofed += recipe.At(frame.Lift(direction, track + GroundRecipe.BoreCrown + GroundRecipe.BoreClear + 1), scratch) < 0 ? 1 : 0;
						floored += recipe.At(frame.Lift(direction, track - GroundRecipe.BoreUnder - 0.6f), scratch) < 0 ? 1 : 0;
					}
					else if (course.open[i] && natural > 0.3f)
					{
						// The cutting's floor is at the track
						cutStations++;
						deepestCut = Mathf.Max(deepestCut, natural);
						float off = Mathf.Abs(recipe.RadiusAt(direction, scratch) - track);
						worstTrack = Mathf.Max(worstTrack, off);
						offTrack += off > 0.3f ? 1 : 0;
					}
					else if (course.open[i] && natural < -0.3f)
					{
						// The embankment's top is at the track
						bankStations++;
						tallestBank = Mathf.Max(tallestBank, -natural);
						float off = Mathf.Abs(recipe.RadiusAt(direction, scratch) - track);
						worstBank = Mathf.Max(worstBank, off);
						offBank += off > 0.3f ? 1 : 0;
					}
					else if (!course.open[i])
					{
						carried++;
					}
				}
			}
			report.AppendLine($"railways: {boreStations} points in a bore (the hill as much as {deepestBore:F1} m over the track), {headroom} with a train's room clear, {roofed} with ground over the lining's crown, {floored} with ground under its floor; {cutStations} points in a cutting (as deep as {deepestCut:F1} m), {offTrack} with the floor over 0.3 m from the track (worst {worstTrack:F2} m); {bankStations} points on an embankment (as tall as {tallestBank:F1} m), {offBank} with its top over 0.3 m from the track (worst {worstBank:F2} m); {carried} points carried, with nothing under them here yet");

			// The hill behind each portal's wall: on the line, a metre behind the wall's back, it stands at the wall's top
			int portalsNear = 0, shelved = 0;
			float worstShelf = 0;
			foreach (PadEdit portal in recipe.Portals)
			{
				if (Far(frame.FootOf(portal.centre)))
				{
					continue;
				}
				portalsNear++;
				Vector3 behind = frame.FromSurface(portal.centre + portal.forward * (WorldTunnels.WallDepth + 1));
				float off = Mathf.Abs(recipe.RadiusAt(behind, scratch) - (recipe.BaseRadius + portal.height + WorldTunnels.WallTop));
				worstShelf = Mathf.Max(worstShelf, off);
				shelved += off <= 1.2f ? 1 : 0;
			}
			report.AppendLine($"portals: {portalsNear} in reach, {shelved} with the hill behind the wall within 1.2 m of the wall's top (worst {worstShelf:F2} m)");

			// Buildings on their plots
			float worstPlot = 0;
			string worstPlotAt = "";
			int offPlot = 0, levelled = 0, farmBuildings = 0, glassHouses = 0;
			SortedSet<int> farmCells = new SortedSet<int>();
			int stood = 0;
			List<string> heroes = new List<string>();
			int[] bordered = new int[5], plantedKinds = new int[System.Enum.GetValues(typeof(CellFeatureKind)).Length];
			SortedSet<int> cropCells = new SortedSet<int>();
			int joinTiles = 0, turnouts = 0, dressed = 0, dressedRocks = 0, bankFaces = 0, troughBlocks = 0;
			List<string> faceCells = new List<string>();
			SortedSet<int> dressedCells = new SortedSet<int>();
			SortedSet<int> tileCells = new SortedSet<int>();
			int[] pierParts = new int[4];
			SortedSet<int> pierCells = new SortedSet<int>();
			List<PlannedBuilding> everything = new List<PlannedBuilding>(round.buildings);
			everything.AddRange(round.carriedBuildings);
			foreach (PlannedBuilding building in everything)
			{
				if (building.border != EdgeKind.None)
				{
					bordered[(int)building.border]++;
					continue;
				}
				if (building.pier != 0)
				{
					// (stone piers, arches, shops' parts, towers and their heads)
					pierParts[building.pier >= GroundShapes.PierTower ? 3 : Mathf.Min(building.pier - 1, 2)]++;
					pierCells.Add(building.cell);
					continue;
				}
				if (building.tile != null || building.turnout != null)
				{
					joinTiles += building.tile != null ? 1 : 0;
					if (building.tile != null)
					{
						tileCells.Add(building.cell);
					}
					turnouts += building.turnout != null ? 1 : 0;
					continue;
				}
				if (building.dressing && building.graph == GroundShapes.BankFaceGraph)
				{
					bankFaces++;
					faceCells.Add($"{building.cell} ({building.label})");
					continue;
				}
				if (building.dressing && building.graph == GroundShapes.BlockGraph)
				{
					troughBlocks++;
					if (building.label.EndsWith("Floor"))
					{
						faceCells.Add($"{building.cell} (a trough)");
					}
					continue;
				}
				if (building.dressing)
				{
					dressed++;
					dressedRocks += building.graph.Contains("Rock") ? 1 : 0;
					dressedCells.Add(building.cell);
					continue;
				}
				if (building.planted)
				{
					plantedKinds[(int)building.feature.kind]++;
					if (building.feature.kind == CellFeatureKind.CropPatch)
					{
						cropCells.Add(building.cell);
					}
					continue;
				}
				stood++;
				levelled += building.levelled && !building.whole ? 1 : 0;
				farmBuildings += building.feature.kind == CellFeatureKind.FarmBuilding ? 1 : 0;
				glassHouses += building.feature.kind == CellFeatureKind.CropPatch ? 1 : 0;
				if (building.feature.kind is CellFeatureKind.Hero or CellFeatureKind.AncientSite)
				{
					heroes.Add($"{(building.feature.kind == CellFeatureKind.Hero ? Heroes.Name(building.feature) : AncientSites.Name((AncientForm)building.feature.species))} in {building.cell}");
				}
				else if (building.whole)
				{
					farmCells.Add(building.cell);
				}
				Vector3 right = Vector3.Cross(building.up, building.forward);
				float level = frame.Level(building.at);
				for (int z = -1; z <= 1; z++)
				{
					for (int x = -1; x <= 1; x++)
					{
						Vector3 point = building.at + right * (x * building.feature.size.x / 2) + building.forward * (z * building.feature.size.z / 2);
						float off = Mathf.Abs(recipe.RadiusAt(point, scratch) - level);
						if (off > worstPlot)
						{
							// (what else has a say there, so a bad foot can be told from a plot's own fault)
							recipe.Saying(point, out int plotCount, out float plotLevel, out int railCount, out int channelCount);
							worstPlotAt = $" at a {building.feature.kind} in cell {building.cell} ({x}, {z} of its foot): {plotCount} plots there (the nearest's level {plotLevel:F2}), {railCount} railway reaches, {channelCount} channel reaches";
						}
						worstPlot = Mathf.Max(worstPlot, off);
						offPlot += off > 0.15f ? 1 : 0;
					}
				}
			}
			report.AppendLine($"fields: {recipe.FieldCount} farmed cells' fields in the recipe, carried to the ground's vertices for its look");
			report.AppendLine($"planting: {plantedKinds[(int)CellFeatureKind.CropPatch]} patches of crop, {plantedKinds[(int)CellFeatureKind.Tree]} trees, {plantedKinds[(int)CellFeatureKind.WildPlant]} wild plants, {plantedKinds[(int)CellFeatureKind.Signpost]} signposts, {plantedKinds[(int)CellFeatureKind.Bench]} benches, {plantedKinds[(int)CellFeatureKind.SolarArray] + plantedKinds[(int)CellFeatureKind.WindTurbine]} arrays and turbines, each on the ground as the recipe leaves it; borders: {bordered[(int)EdgeKind.Hedge]} hedges, {bordered[(int)EdgeKind.Wall]} walls, {bordered[(int)EdgeKind.Fence]} fences; crops in cells {string.Join(", ", cropCells)}");
			report.AppendLine($"join tiles: {joinTiles} in cells {string.Join(", ", tileCells)}; turnouts: {turnouts}");
			report.AppendLine($"river crossings' stonework: {bankFaces} culvert faces, {troughBlocks} blocks of troughs, {recipe.FaceCutCount} places the bank stops at a headwall; in cells {string.Join(", ", faceCells)}");
			report.AppendLine($"rivers' dressing: {dressed} things ({dressed - dressedRocks} river grass and reeds, {dressedRocks} stones) in cells {string.Join(", ", dressedCells)}");
			int[] spanKinds = new int[4];
			List<string> spanLines = new List<string>();
			foreach (PlannedSpan span in round.spans)
			{
				spanKinds[(int)span.kind]++;
				spanLines.Add($"  {span.label}: {span.kind}, {span.points.Length} points, {(span.points[span.points.Length - 1] - span.points[0]).magnitude:F0} m, key {span.key}");
			}
			report.AppendLine($"carried railway: {spanKinds[0]} lengths of deck, {spanKinds[1]} of track up to a deck or over a bridge, {spanKinds[2]} girders, {spanKinds[3]} abutments; {pierParts[0]} stone piers, {pierParts[1]} arches, {pierParts[2]} shops' parts, {pierParts[3]} towers and heads, in cells {string.Join(", ", pierCells)}; {GroundShapes.BridgesBanked} of the layout's river bridge points banked up here instead");
			carriedRuns.Sort();
			spanLines.Sort();
			foreach (string line in carriedRuns)
			{
				report.AppendLine("  " + line);
			}
			foreach (string line in spanLines)
			{
				report.AppendLine(line);
			}
			report.AppendLine($"buildings: {stood}; {offPlot} foot points with the ground over 0.15 m from the plot's level (worst {worstPlot:F2} m{worstPlotAt}); {levelled} on ground that comes up to the floor, built without a foundation; {farmBuildings} farms' buildings and {glassHouses} greenhouses among them; heroes and ancient sites on pads: {(heroes.Count > 0 ? string.Join(", ", heroes) : "none")}; farms, in cells {string.Join(", ", farmCells)}");

			// Crossings: each deck's two ends against the ground there, and a level crossing's middle against the ground on the bed
			int[] kinds = new int[6];
			float worstEnd = 0, worstPanel = 0;
			int offEnds = 0;
			SortedSet<long> crossingCells = new SortedSet<long>();
			foreach (PlannedCrossing crossing in round.crossings)
			{
				kinds[(int)crossing.kind]++;
				crossingCells.Add(crossing.key / 64);
				foreach (Vector3 end in new[] { crossing.deck[0], crossing.deck[crossing.deck.Length - 1] })
				{
					float off = Mathf.Abs(recipe.RadiusAt(end, scratch) - frame.Level(end));
					worstEnd = Mathf.Max(worstEnd, off);
					offEnds += off > 0.3f ? 1 : 0;
				}
				if (crossing.kind == LaneCrossing.LevelCrossing)
				{
					Vector3 mid = crossing.deck[crossing.deck.Length / 2];
					worstPanel = Mathf.Max(worstPanel, Mathf.Abs(recipe.RadiusAt(mid, scratch) - frame.Level(mid)));
				}
			}
			report.AppendLine($"crossings: {round.crossings.Count} ({kinds[(int)LaneCrossing.LaneBridge]} bridges over water, {kinds[(int)LaneCrossing.Ford]} fords, {kinds[(int)LaneCrossing.OverBridge]} bridges over a cutting, {kinds[(int)LaneCrossing.LevelCrossing]} level crossings); {offEnds} deck ends with the ground over 0.3 m from them (worst {worstEnd:F2} m); a level crossing's middle at most {worstPanel:F2} m from the ground on the bed; in cells {string.Join(", ", crossingCells)}");

			// Ways on their seats: the ground at each stretch's middle against its level, and how far the ground falls
			// across the way there, as it was and as it is now
			int wayStretches = 0, offWay = 0, patches = 0;
			float worstWay = 0, fellBefore = 0, fellNow = 0, steepestNow = 0;
			// (what has the say where a way is off: a plot, a railway, a channel, or nothing but the ways)
			int offByPlot = 0, offByRail = 0, offByChannel = 0, offByNone = 0;
			List<(float off, string line)> worstWays = new List<(float, string)>();
			foreach (WayReach way in recipe.Ways)
			{
				// (on the sphere as it was, so Humble Abode's count is unchanged; on the ring the band)
				if (frame.Flat ? Far(frame.Foot(way.middle)) : frame.Apart(frame.Foot(way.middle), here) > reach)
				{
					continue;
				}
				Vector3 along = way.b - way.a;
				if (along.sqrMagnitude < 1e-4f)
				{
					patches++;
					continue;
				}
				wayStretches++;
				Vector3 up = frame.Up(way.middle);
				Vector3 across = Vector3.Cross(up, along.normalized);
				float reaching = (way.halfA + way.halfB) / 2 * 0.8f;
				float ground = recipe.RadiusAt(way.middle, scratch);
				float off = Mathf.Abs(ground - frame.Level(way.middle));
				worstWay = Mathf.Max(worstWay, off);
				offWay += off > 0.3f ? 1 : 0;
				if (off > 0.3f)
				{
					recipe.Saying(way.middle, out int plotCount, out float plotLevel, out int railCount, out int channelCount);
					offByPlot += plotCount > 0 ? 1 : 0;
					offByRail += plotCount == 0 && railCount > 0 ? 1 : 0;
					offByChannel += plotCount == 0 && railCount == 0 && channelCount > 0 ? 1 : 0;
					offByNone += plotCount == 0 && railCount == 0 && channelCount == 0 ? 1 : 0;
					worstWays.Add((off, $"  way at {frame.Foot(way.middle).x - here.x:F0}, {frame.Foot(way.middle).z:F0} (look {way.look}, half {way.halfA:F1}): its level {frame.Level(way.middle) - recipe.BaseRadius:F2}, the ground {ground - recipe.BaseRadius:F2}, natural {recipe.HeightAt(way.middle):F2}; {plotCount} plots (the nearest's level {plotLevel:F2}), {railCount} railway reaches, {channelCount} channel reaches"));
				}
				Vector3 left = way.middle + across * reaching, right = way.middle - across * reaching;
				fellBefore += Mathf.Abs(recipe.HeightAt(left) - recipe.HeightAt(right));
				float now = Mathf.Abs(recipe.RadiusAt(left, scratch) - recipe.RadiusAt(right, scratch));
				fellNow += now;
				steepestNow = Mathf.Max(steepestNow, now);
			}
			report.AppendLine($"ways: {wayStretches} stretches and {patches} junctions' patches in reach; {offWay} with the ground over 0.3 m from the way's level at its middle (worst {worstWay:F2} m: a plot, a channel or a railway has the say there); across a way the ground fell {fellBefore / Mathf.Max(wayStretches, 1):F2} m on average as it was, and {fellNow / Mathf.Max(wayStretches, 1):F2} m now (most {steepestNow:F2} m); of those off, {offByPlot} with a plot by, {offByRail} a railway, {offByChannel} a channel, {offByNone} nothing but ways");
			worstWays.Sort((p, q) => q.off.CompareTo(p.off));
			for (int i = 0; i < Mathf.Min(5, worstWays.Count); i++)
			{
				report.AppendLine(worstWays[i].line);
			}

			string text = report.ToString();
			File.WriteAllText(ReportPath, text);
			return text;
		}
	}
}
