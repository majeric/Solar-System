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
	public static class LayoutGround
	{
		private const string Folder = "Assets/Generated/Layout";

		/// Set true to leave the planet's ground as the shape makes it
		public static bool Off;

		public static string Report { get; private set; } = "Not installed";

		/// Whether the edits are on a planet's height pass now
		public static bool Installed => shape != null;

		private static CelestialBodyShape shape;
		private static float radius;
		private static WorldCells cells;
		private static WorldGroundEdits edits;
		private static List<LineEdit>[] lines;
		private static List<PadEdit>[] pads;
		private static List<Bench>[] benches;

		/// Each cell's benches' corners in the cell's own frame, worked out once, with their levels
		private static List<(Vector2[] corners, float level)>[] benchFrames;
		private static List<Vector3>[] outlines;
		private static bool[] touched;

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
		private static void Install()
		{
			CelestialBodyShape.HeightEdits -= Apply;
			shape = null;
			if (Off)
			{
				return;
			}
			foreach (CelestialBody body in Object.FindObjectsByType<CelestialBody>(FindObjectsSortMode.None))
			{
				if (body.bodyName != "Humble Abode" || !body.GetComponent<PlanetRotation>())
				{
					continue;
				}
				CelestialBodyGenerator generator = body.GetComponentInChildren<CelestialBodyGenerator>();
				if (!generator || !generator.body || !generator.body.shape)
				{
					continue;
				}
				System.Diagnostics.Stopwatch timer = System.Diagnostics.Stopwatch.StartNew();
				if (!Load(body.bodyName))
				{
					Report = $"Layout ground: {body.bodyName}'s layout isn't built (the World Layout window makes it); the ground is left as the shape makes it";
					Debug.Log(Report);
					return;
				}
				shape = generator.body.shape;
				radius = body.radius;
				CelestialBodyShape.HeightEdits += Apply;
				Report = $"Layout ground: {body.bodyName}'s edits read in {timer.ElapsedMilliseconds} ms";
				Debug.Log(Report);
				return;
			}
		}

		/// The layout's files for a body, and each cell's share of the edits
		private static bool Load(string bodyName)
		{
			WorldSettlements settlements;
			WorldStreets streets;
			try
			{
				cells = WorldCells.FromBytes(System.IO.File.ReadAllBytes($"{Folder}/{bodyName} Cells.bytes"));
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
						local[i] = CellPlan.ToLocal(cells.Seeds[c], bench.corners[i]);
					}
					benchFrames[c].Add((local, bench.level));
				}
			}
			outlines = edits.OutlineByCell(cells, settlements);
			touched = new bool[cells.Count];
			for (int c = 0; c < cells.Count; c++)
			{
				touched[c] = lines[c] != null || pads[c] != null || benches[c] != null;
			}
			// The seed index is made on first use: make it now, before the vertices are worked on in parallel
			cells.CellAt(Vector3.up * cells.Seeds[0].magnitude);
			return true;
		}

		/// The edits on a batch of the shape's heights (multiples of the radius) at the batch's directions
		private static void Apply(CelestialBodyShape edited, ComputeBuffer vertexBuffer, ComputeBuffer heightBuffer)
		{
			if (Off || edited != shape || cells == null)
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

		/// The layout's edits on heights (multiples of the radius) at directions, in place; how many changed. Pure
		/// arithmetic on what Load read, so it may run on a worker thread (LayoutEdges asks for the ground this way)
		public static int Edit(Vector3[] directions, float[] heights)
		{
			if (Off || cells == null)
			{
				return 0;
			}
			float baseRadius = cells.Seeds[0].magnitude;
			List<PadEdit> noPads = new List<PadEdit>();
			List<LineEdit> noLines = new List<LineEdit>();
			List<Vector3> noOutline = new List<Vector3>();
			int changed = 0;
			System.Threading.Tasks.Parallel.For(0, directions.Length, () => 0, (i, _, count) =>
			{
				if (directions[i].sqrMagnitude < 1e-12f)
				{
					return count;
				}
				Vector3 point = directions[i].normalized * baseRadius;
				int c = cells.CellAt(point);
				if (!touched[c])
				{
					return count;
				}
				float ground = (heights[i] - 1) * radius;
				float level = float.NaN;
				float fromEdge = 0;
				if (benchFrames[c] != null)
				{
					Vector2 local = CellPlan.ToLocal(cells.Seeds[c], point);
					foreach ((Vector2[] corners, float benchLevel) in benchFrames[c])
					{
						if (WorldStreets.Inside(corners, local))
						{
							level = benchLevel;
							fromEdge = WorldStreets.FromEdge(corners, local);
							break;
						}
					}
				}
				float weight = float.IsNaN(level) ? 0 : WorldGroundEdits.TerraceWeight(point, outlines[c] ?? noOutline, edits.Settings.EdgeBlend) *
				                                        WorldGroundEdits.Bank(fromEdge, edits.Settings.BankWidth);
				float height = WorldGroundEdits.Edited(point, ground, level, weight, lines[c] ?? noLines, pads[c] ?? noPads, edits.Settings.PadFlat, edits.Settings.SideSlope);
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
