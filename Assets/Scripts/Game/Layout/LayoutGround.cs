using System.Collections.Generic;
using UnityEngine;

namespace Layout
{
	/// The world layout's ground edits on the planet itself: run in the shape's height pass (CelestialBodyShape.
	/// HeightEdits), so every mesh the planet makes, its collider included, carries the railways' beds and earthworks,
	/// the river channels, the junction pads and the settlements' benches. Installed when play starts, before the planet
	/// makes its meshes, as the old rail beds were (World.RailBeds). The coarse meshes' triangles are 16 to 30 m across,
	/// so the edits show there in outline: the fine ground near the player is a later step (docs/world-plan.md).
	///
	/// Each vertex is edited on the CPU from the layout's files (Assets/Generated/Layout): its cell found, and only the
	/// cells some edit reaches looked at further, with the same query the cell plans give (WorldGroundEdits.Edited)
	public sealed class LayoutGround
	{
		private static string Folder => GameAssets.Data("Assets/Generated/Layout");

		/// Set true to leave the planet's ground as the shape makes it
		public static bool Off;

		public static string Report { get; private set; } = "Not installed";

		/// Whether the edits are on a planet's height pass now
		public static bool Installed => installed.Count > 0;

		/// Each body's edits: every body with a layout has its own
		private static readonly Dictionary<CelestialBody, LayoutGround> installed = new Dictionary<CelestialBody, LayoutGround>();

		private CelestialBodyShape shape;
		private float radius;
		private WorldCells cells;
		private WorldGroundEdits edits;
		private List<LineEdit>[] lines;
		private List<PadEdit>[] pads;
		private List<Bench>[] benches;

		/// Each cell's benches' corners in the cell's own frame, worked out once, with their levels
		private List<(Vector2[] corners, float level)>[] benchFrames;
		private bool[] touched;

		/// The ground under the ways (WaySeats), by cell: made last, over every other edit
		private List<WaySeat>[] seats;

		/// A body's edits, or null where it has none. Main thread only
		public static LayoutGround For(CelestialBody body) => body && installed.TryGetValue(body, out LayoutGround found) ? found : null;

		/// A body's portals, or none before its layout loads
		public static IEnumerable<PadEdit> PortalsOf(CelestialBody body) => For(body)?.Portals() ?? new PadEdit[0];

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
		private static void Install()
		{
			CelestialBodyShape.HeightEdits -= Apply;
			installed.Clear();
			if (Off)
			{
				return;
			}
			foreach (ILayoutHost host in LayoutHosts.All())
			{
				CelestialBody body = host.Body;
				CelestialBodyGenerator generator = body.GetComponentInChildren<CelestialBodyGenerator>();
				if (!generator || !generator.body || !generator.body.shape)
				{
					continue;
				}
				System.Diagnostics.Stopwatch timer = System.Diagnostics.Stopwatch.StartNew();
				LayoutGround ground = Read(body.bodyName, body.radius);
				if (ground == null)
				{
					Report = $"Layout ground: {body.bodyName}'s layout isn't built (the World Layout window makes it); the ground is left as the shape makes it";
					Debug.Log(Report);
					continue;
				}
				ground.shape = generator.body.shape;
				installed[body] = ground;
				Report = $"Layout ground: {body.bodyName}'s edits read in {timer.ElapsedMilliseconds} ms";
				Debug.Log(Report);
			}
			if (installed.Count > 0)
			{
				CelestialBodyShape.HeightEdits += Apply;
			}
		}

		/// A body's edits read from its layout's files, or null if they aren't there
		public static LayoutGround Read(string bodyName, float radius)
		{
			LayoutGround ground = new LayoutGround { radius = radius };
			return ground.Load(bodyName) ? ground : null;
		}

		/// The layout's files for a body, and each cell's share of the edits
		private bool Load(string bodyName)
		{
			WorldSettlements settlements;
			WorldStreets streets;
			try
			{
				cells = WorldCells.FromBytes(System.IO.File.ReadAllBytes($"{Folder}/{bodyName} Cells.bytes"));
				cells.Surface = LayoutSurfaces.For(bodyName);
				settlements = WorldSettlements.FromBytes(System.IO.File.ReadAllBytes($"{Folder}/{bodyName} Settlements.bytes"));
				edits = WorldGroundEdits.FromBytes(System.IO.File.ReadAllBytes($"{Folder}/{bodyName} Ground Edits.bytes"));
				streets = WorldStreets.FromBytes(System.IO.File.ReadAllBytes($"{Folder}/{bodyName} Streets.bytes"));
			}
			catch (System.Exception e) when (e is System.IO.IOException || e is System.IO.InvalidDataException)
			{
				Debug.LogWarning($"Layout ground: {e.Message}");
				return false;
			}
			List<(LineEdit piece, int line, int first)>[] pieces = edits.ByCell(cells);
			lines = new List<LineEdit>[cells.Count];
			for (int c = 0; c < cells.Count; c++)
			{
				if (pieces[c] == null)
				{
					continue;
				}
				lines[c] = new List<LineEdit>();
				foreach ((LineEdit piece, int _, int _) in pieces[c])
				{
					lines[c].Add(piece);
				}
			}
			pads = edits.PadsByCell(cells);
			string packPath = $"{Folder}/{bodyName} Cells Plan.pack";
			if (System.IO.File.Exists(packPath))
			{
				using CellPack.Reader reader = new CellPack.Reader(packPath, cells.Surface);
				// (the farmyards and the ancient sites, planned as the game reads their cells)
				List<PadEdit> planned = FarmPlanner.YardPads(reader, cells.Surface, edits.Settings.PadFlat);
				planned.AddRange(AncientSites.Pads(reader, cells.Surface, bodyName));
				planned.AddRange(Heroes.Pads(reader, cells.Surface, bodyName));
				foreach (PadEdit pad in planned)
				{
					foreach (int c in WorldGroundEdits.Reached(cells, pad.centre, pad.centre, pad.radius))
					{
						(pads[c] ??= new List<PadEdit>()).Add(pad);
					}
				}
			}
			benches = streets.BenchesByCell(cells);
			benchFrames = new List<(Vector2[], float)>[cells.Count];
			for (int c = 0; c < cells.Count; c++)
			{
				if (benches[c] == null)
				{
					continue;
				}
				benchFrames[c] = new List<(Vector2[], float)>();
				foreach (Bench bench in benches[c])
				{
					Vector2[] local = new Vector2[bench.corners.Length];
					for (int i = 0; i < local.Length; i++)
					{
						local[i] = cells.Surface.ToLocal(cells.Seeds[c], bench.corners[i]);
					}
					benchFrames[c].Add((local, bench.level));
				}
			}
			string seatPath = $"{Folder}/{bodyName} Way Seats.bytes";
			seats = System.IO.File.Exists(seatPath) ? WaySeats.FromBytes(System.IO.File.ReadAllBytes(seatPath)).ByCell(cells) : new List<WaySeat>[cells.Count];
			touched = new bool[cells.Count];
			for (int c = 0; c < cells.Count; c++)
			{
				touched[c] = lines[c] != null || pads[c] != null || benches[c] != null || seats[c] != null;
			}
			// The seed index is made on first use: make it now, before the vertices are worked on in parallel
			cells.CellAt(Vector3.up * cells.Seeds[0].magnitude);
			return true;
		}

		/// The edits on a batch of the shape's heights (multiples of the radius) at the batch's directions
		private static void Apply(CelestialBodyShape edited, ComputeBuffer vertexBuffer, ComputeBuffer heightBuffer)
		{
			foreach (LayoutGround ground in installed.Values)
			{
				if (edited == ground.shape)
				{
					ground.ApplyHere(vertexBuffer, heightBuffer);
				}
			}
		}

		private void ApplyHere(ComputeBuffer vertexBuffer, ComputeBuffer heightBuffer)
		{
			if (Off || cells == null)
			{
				return;
			}
			System.Diagnostics.Stopwatch timer = System.Diagnostics.Stopwatch.StartNew();
			Vector3[] directions = new Vector3[vertexBuffer.count];
			float[] heights = new float[heightBuffer.count];
			vertexBuffer.GetData(directions);
			heightBuffer.GetData(heights);
			int changed = Edit(directions, heights);
			heightBuffer.SetData(heights);
			if (directions.Length > 10000)
			{
				Debug.Log($"Layout ground: {changed:N0} of {directions.Length:N0} vertices edited in {timer.ElapsedMilliseconds} ms");
			}
		}

		/// Whether any cell has an edit on it
		public bool AnyEdits => touched != null && System.Array.IndexOf(touched, true) >= 0;

		/// Every railway portal on the planet, in the plan's order (test sites and renders), or none before the layout loads
		public IEnumerable<PadEdit> Portals()
		{
			if (edits == null)
			{
				yield break;
			}
			foreach (PadEdit pad in edits.Pads)
			{
				if (pad.portal)
				{
					yield return pad;
				}
			}
		}

		/// The railway portals whose ground reaches a cell, for the fine ground's holes (safe on workers); null for none
		public List<PadEdit> PortalsReaching(int cell)
		{
			List<PadEdit> found = null;
			if (pads != null && pads[cell] != null)
			{
				foreach (PadEdit pad in pads[cell])
				{
					if (pad.portal)
					{
						(found ??= new List<PadEdit>()).Add(pad);
					}
				}
			}
			return found;
		}

		/// Whether a point is on the flat of a pad planned as the game reads its cell (one with its own flat)
		private static bool OnPlannedFlat(Vector3 point, List<PadEdit> cellPads)
		{
			if (cellPads == null)
			{
				return false;
			}
			foreach (PadEdit pad in cellPads)
			{
				if (!pad.portal && pad.flat > 0 && (pad.centre - point).sqrMagnitude <= pad.flat * pad.flat)
				{
					return true;
				}
			}
			return false;
		}

		/// The layout's edits on heights (multiples of the radius) at directions, in place; how many changed. Pure
		/// arithmetic on what Load read, so it may run on a worker thread (LayoutEdges asks for the ground this way)
		public int Edit(Vector3[] directions, float[] heights)
		{
			if (Off || cells == null)
			{
				return 0;
			}
			float baseLevel = cells.Surface.Level(cells.Seeds[0]);
			List<PadEdit> noPads = new List<PadEdit>();
			List<LineEdit> noLines = new List<LineEdit>();
			int changed = 0;
			System.Threading.Tasks.Parallel.For(0, directions.Length, () => 0, (i, _, count) =>
			{
				if (directions[i].sqrMagnitude < 1e-12f)
				{
					return count;
				}
				Vector3 point = cells.Surface.At(cells.Surface.Foot(directions[i]), baseLevel);
				int c = cells.CellAt(point);
				if (c < 0 || !touched[c])
				{
					return count;
				}
				float ground = (heights[i] - 1) * radius;
				float level = benchFrames[c] != null ? WorldStreets.BenchGround(benchFrames[c], cells.Surface.ToLocal(cells.Seeds[c], point), ground, edits.Settings.SideSlope) : float.NaN;
				float height = WorldGroundEdits.Edited(point, ground, level, float.IsNaN(level) ? 0 : 1, lines[c] ?? noLines, pads[c] ?? noPads, edits.Settings.PadFlat, edits.Settings.SideSlope);
				// (a pad planned as the game reads its cell, a farmyard, an ancient site or a hero's, holds its flat against the way
				// seats, made after it: its buildings stand on that level)
				if (seats[c] != null && !OnPlannedFlat(point, pads[c]))
				{
					float seated = WaySeats.Apply(point, height, ground, seats[c]);
					height = seated > height ? Mathf.Min(seated, Mathf.Max(height, WorldGroundEdits.BedLimit(point, lines[c] ?? noLines))) : seated;
				}
				if (Mathf.Abs(height - ground) < 1e-3f)
				{
					return count;
				}
				heights[i] = 1 + height / radius;
				return count + 1;
			}, count => System.Threading.Interlocked.Add(ref changed, count));
			return changed;
		}
	}
}
