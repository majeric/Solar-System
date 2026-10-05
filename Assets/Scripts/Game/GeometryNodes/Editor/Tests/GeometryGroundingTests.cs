using System.Collections.Generic;
using System.Linq;
using System.Text;
using NUnit.Framework;
using UnityEngine;
using GeometryNodes;

namespace Heliopause.GeometryNodes.Editor
{
	public partial class HeliopauseNodesTests
	{
		/// The slope the grounding test stands buildings on: far from everything, rising SlopeDegrees towards +x and a
		/// little +z, so a plot's front, back and both sides all sit at different heights
		private static readonly Vector3 SlopeSite = new(29000, 0, -29000);
		private const float SlopeDegrees = 12;

		/// How high a wall's foot may sit over the ground before it floats (m), and how far up to look: a wall's foot
		/// higher than Band is an overhang (a balcony, an upper floor, a canopy), not a building off the ground
		private const float FloatTolerance = 0.08f, FloatBand = 1.5f;

		/// Every building graph and its plot size: city, homes, civic, town and village
		private static IEnumerable<(string name, GeometryGraph graph, Vector2 plot)> GroundedBuildings()
		{
			foreach ((string name, Vector2 size) in new[] { ("Villa", new Vector2(16, 13)), ("Crescent", new Vector2(30, 20)), ("Terraced Tower", new Vector2(30, 28)),
				("Needle", new Vector2(30, 28)), ("Dome", new Vector2(30, 28)) })
			{
				yield return ("City " + name, LandscapeGraphs.CityBuildingForTests(name), size);
			}
			Dictionary<string, GeometryGraph> homes = HomesGraphs.CreateAll();
			foreach (KeyValuePair<string, Vector2> kv in HomesGraphs.PlotSizes)
			{
				yield return (kv.Key, homes[kv.Key], kv.Value);
			}
			Dictionary<string, GeometryGraph> civic = CivicGraphs.CreateAll();
			foreach (KeyValuePair<string, Vector2> kv in CivicGraphs.Plots)
			{
				yield return (kv.Key, civic[kv.Key], kv.Value);
			}
			Dictionary<string, GeometryGraph> town = TownGraphs.CreateAll();
			foreach (string name in TownGraphs.Buildings)
			{
				yield return (name, town[name], TownGraphs.Plots[name]);
			}
			yield return ("Earth House", VillageGraphs.CreateAll(), new Vector2(13, 10));
		}

		/// Stands every building on a 12 degree slope (a tilted box collider, which Foundation finds by raycast) and
		/// looks for walls whose foot hangs over the ground: below each wall's bottom edge, the column down to the
		/// ground must be solid. Returns one line per building that floats (empty when all stand in the ground).
		public static string GroundingReport(int[] seeds = null)
		{
			seeds ??= new[] { 1, 4 };
			Vector3 up = Quaternion.AngleAxis(SlopeDegrees, new Vector3(0.5f, 0, -1).normalized) * Vector3.up;
			float Ground(float x, float z) => SlopeSite.y - (up.x * (x - SlopeSite.x) + up.z * (z - SlopeSite.z)) / up.y;
			BoxCollider slab = new GameObject("Grounding test slope").AddComponent<BoxCollider>();
			slab.size = new Vector3(400, 1, 400);
			slab.transform.SetPositionAndRotation(SlopeSite - up * 0.5f, Quaternion.FromToRotation(Vector3.up, up));
			StringBuilder report = new StringBuilder();
			try
			{
				Physics.SyncTransforms();
				foreach ((string name, GeometryGraph graph, Vector2 plot) in GroundedBuildings())
				{
					foreach (int seed in seeds)
					{
						Vector3 pathA = SlopeSite + new Vector3(-60, 0, -plot.y / 2 - 2);
						Vector3 pathB = SlopeSite + new Vector3(60, 0, -plot.y / 2 - 2);
						pathA.y = Ground(pathA.x, pathA.z);
						pathB.y = Ground(pathB.x, pathB.z);
						GraphResult r = graph.Evaluate(new Dictionary<string, object>
						{
							["Region"] = CivicGraphs.Plot(SlopeSite, plot.x, plot.y), ["Seed"] = seed, ["Paths"] = CivicGraphs.PathLine(pathA, pathB),
						});
						if (!r.Ok)
						{
							report.AppendLine($"{name} seed {seed}: " + string.Join("; ", r.Errors));
							continue;
						}

						MeshData m = RealizeInstancesNode.Realize(r.Geometry, 0).Mesh;
						if (m == null)
						{
							continue;
						}
						List<Vector3> spots = FloatingSpots(m, Ground, Notes);
						if (spots.Count == 0)
						{
							continue;
						}
						Vector3 worst = spots.OrderByDescending(s => s.y).First();
						string sample = string.Join(", ", spots.Select(s => $"({s.x - SlopeSite.x:0.#}, {s.z - SlopeSite.z:0.#}) +{s.y:0.00}").Distinct().Take(5));
						report.AppendLine($"{name} seed {seed}: {spots.Count} wall feet over air, worst {worst.y:0.00} m: {sample}");
						if (Notes != null)
						{
							// One line per kind of face (colour and height), the worst of each
							foreach (IGrouping<string, string> kind in Notes.GroupBy(n => n.Substring(n.IndexOf("colour", System.StringComparison.Ordinal))))
							{
								report.AppendLine("    " + kind.First() + $" x{kind.Count()}");
							}
							Notes.Clear();
						}
					}
				}

				// The landmark kits stand at the origin and are told where they will be set (Site), as the landscape does
				Dictionary<string, GeometryGraph> kits = LandmarkGraphs.CreateAll();
				foreach (string name in new[] { "Weather Mast", "Seed Station", "Solar Flower Array", "Landing Pad" })
				{
					GraphResult r = kits[name].Evaluate(new Dictionary<string, object> { ["Seed"] = 3, ["Site"] = SlopeSite, ["Yaw"] = 0f });
					if (!r.Ok)
					{
						report.AppendLine($"{name}: " + string.Join("; ", r.Errors));
						continue;
					}

					List<Vector3> spots = FloatingSpots(RealizeInstancesNode.Realize(r.Geometry, 0).Mesh, (x, z) => Ground(x + SlopeSite.x, z + SlopeSite.z) - SlopeSite.y);
					if (spots.Count > 0)
					{
						report.AppendLine($"{name}: {spots.Count} wall feet over air: " + string.Join(", ", spots.Select(s => $"({s.x:0.#}, {s.z:0.#}) +{s.y:0.00}").Distinct().Take(5)));
					}
				}
			}
			finally
			{
				Object.DestroyImmediate(slab.gameObject);
			}

			return report.ToString();
		}

		/// The feet of a mesh's walls (faces standing upright) that have air under them before the ground: each as
		/// (x, height of the air gap, z). Feet over Band above the ground are overhangs and not looked at.
		public static List<Vector3> FloatingSpots(MeshData m, System.Func<float, float, float> ground, List<string> notes = null)
		{
			Color[] colours = m.FaceAttrs.Get("color")?.Colors();
			ProximityPrimitives prims = new ProximityPrimitives();
			prims.AddFaces(m);
			ProximityTree tree = new ProximityTree(prims);
			Vector3[] normals = new Vector3[m.FaceCount];
			for (int f = 0; f < m.FaceCount; f++)
			{
				normals[f] = m.FaceNormal(f).normalized;
			}
			List<Vector3> spots = new List<Vector3>();
			for (int f = 0; f < m.FaceCount; f++)
			{
				Vector3 n = normals[f];
				if (n.sqrMagnitude < 0.5f || Mathf.Abs(n.y) > 0.02f)
				{
					continue;
				}
				int s = m.FaceStart[f];
				List<Vector3> corners = new List<Vector3>();
				for (int k = 0; k < m.FaceSize[f]; k++)
				{
					corners.Add(m.Positions[m.Corners[s + k]]);
				}
				float low = corners.Min(c => c.y);
				List<Vector3> feet = corners.Where(c => c.y < low + 0.01f).ToList();
				Vector3 a = feet[0];
				Vector3 b = feet.Count > 1 ? feet[1] : feet[0];
				int steps = Mathf.Max(1, Mathf.CeilToInt((b - a).magnitude / 0.5f));
				for (int k = 0; k <= steps; k++)
				{
					float t = Mathf.Lerp(0.05f, 0.95f, k / (float)steps);
					Vector3 q = Vector3.Lerp(a, b, t) - n * 0.02f;
					float g = ground(q.x, q.z);
					if (q.y - g <= FloatTolerance || q.y - g > FloatBand)
					{
						continue;
					}
					float gap = AirBelow(tree, q, ground);
					if (gap <= FloatTolerance)
					{
						continue;
					}
					spots.Add(new Vector3(q.x, gap, q.z));
					if (notes != null && notes.Count < 400)
					{
						notes.Add($"({q.x - SlopeSite.x:0.0},{q.y:0.00},{q.z - SlopeSite.z:0.0}) gap {gap:0.00} foot {q.y - g:0.00} n ({n.x:0.0},{n.z:0.0}) colour {(colours != null ? ColorUtility.ToHtmlStringRGBA(colours[f]) : "?")} face {(corners.Max(c => c.y) - low):0.00} tall");
					}
				}
			}

			return spots;
		}

		/// The air between the ground and the lowest surface under p, going straight down: a foot whose column holds
		/// something reaching below the ground (a plinth's buried bottom, a wall's sunk foot) stands; otherwise the
		/// gap from that lowest surface (or the foot itself) down to the ground is air. Closed solids are assumed, so a
		/// plinth must have its bottom.
		private static float AirBelow(ProximityTree tree, Vector3 p, System.Func<float, float, float> ground)
		{
			float g = ground(p.x, p.z);
			float lowest = p.y;
			for (int step = 0; step < 256; step++)
			{
				Vector3 origin = new Vector3(p.x, lowest - 0.001f, p.z);
				if (!tree.Raycast(origin, Vector3.down, origin.y - g + 50, out ProximityHit hit))
				{
					break;
				}
				lowest = hit.Point.y;
				if (lowest <= g)
				{
					return 0;
				}
			}

			return lowest - g;
		}

		/// Details of each floating foot (where, colour, face height), for finding which part it is
		public static List<string> Notes;

		/// The report for seed 1 with a line per kind of floating face (its colour and height), for an eval to print
		public static string GroundingNotesReport()
		{
			Notes = new List<string>();
			try
			{
				return GroundingReport(new[] { 1 });
			}
			finally
			{
				Notes = null;
			}
		}

		/// Debugging: every face a ray straight down meets at a point over the slope (relative to SlopeSite), with
		/// its height, which way it faces and its colour, for the named building (seed 1)
		public static string ProbeColumn(string building, float x, float y, float z)
		{
			Vector3 up = Quaternion.AngleAxis(SlopeDegrees, new Vector3(0.5f, 0, -1).normalized) * Vector3.up;
			float Ground(float px, float pz) => SlopeSite.y - (up.x * (px - SlopeSite.x) + up.z * (pz - SlopeSite.z)) / up.y;
			BoxCollider slab = new GameObject("Grounding probe slope").AddComponent<BoxCollider>();
			slab.size = new Vector3(400, 1, 400);
			slab.transform.SetPositionAndRotation(SlopeSite - up * 0.5f, Quaternion.FromToRotation(Vector3.up, up));
			StringBuilder sb = new StringBuilder();
			try
			{
				Physics.SyncTransforms();
				(_, GeometryGraph graph, Vector2 plot) = GroundedBuildings().First(e => e.name == building);
				GraphResult r = graph.Evaluate(new Dictionary<string, object> { ["Region"] = CivicGraphs.Plot(SlopeSite, plot.x, plot.y), ["Seed"] = 1,
					["Paths"] = CivicGraphs.PathLine(SlopeSite + new Vector3(-60, 0, -plot.y / 2 - 2), SlopeSite + new Vector3(60, 0, -plot.y / 2 - 2)) });
				MeshData m = RealizeInstancesNode.Realize(r.Geometry, 0).Mesh;
				Color[] colours = m.FaceAttrs.Get("color")?.Colors();
				Vector3 p = SlopeSite + new Vector3(x, 0, z);
				sb.AppendLine($"ground {Ground(p.x, p.z):0.00}");
				for (int f = 0; f < m.FaceCount; f++)
				{
					int s = m.FaceStart[f];
					for (int i = 1; i + 1 < m.FaceSize[f]; i++)
					{
						Vector3 a = m.Positions[m.Corners[s]];
						Vector3 b = m.Positions[m.Corners[s + i]];
						Vector3 c = m.Positions[m.Corners[s + i + 1]];
						if (!InTriangle(new Vector2(p.x, p.z), a, b, c, out float hy))
						{
							continue;
						}
						sb.AppendLine($"  y {hy:0.00} n.y {m.FaceNormal(f).normalized.y:0.00} colour {(colours != null ? ColorUtility.ToHtmlStringRGBA(colours[f]) : "?")}");
					}
				}
			}
			finally
			{
				Object.DestroyImmediate(slab.gameObject);
			}

			return sb.ToString();
		}

		private static bool InTriangle(Vector2 p, Vector3 a, Vector3 b, Vector3 c, out float y)
		{
			y = 0;
			float d = (b.z - c.z) * (a.x - c.x) + (c.x - b.x) * (a.z - c.z);
			if (Mathf.Abs(d) < 1e-9f)
			{
				return false;
			}
			float u = ((b.z - c.z) * (p.x - c.x) + (c.x - b.x) * (p.y - c.z)) / d;
			float v = ((c.z - a.z) * (p.x - c.x) + (a.x - c.x) * (p.y - c.z)) / d;
			float w = 1 - u - v;
			if (u < 0 || v < 0 || w < 0)
			{
				return false;
			}
			y = u * a.y + v * b.y + w * c.y;
			return true;
		}

		/// Buildings with pieces still off the ground on a slope, each to be fixed (to-do gn-grounding-leftovers): the
		/// test guards every other building and fails when one of these is fixed, so it can come off the list
		private static readonly HashSet<string> StillFloating = new()
		{
			"City Dome", "Terrace Row", "Mid-Rise", "Disc Tower", "Glass Tower", "Silo", "School", "Observatory", "Pavilion", "Boathouse", "Shop House", "Town Terrace",
			"Earth House",
		};

		[Test]
		public void EveryBuildingStandsInTheGroundOnASlope()
		{
			List<string> lines = GroundingReport().Split((char)10).Select(l => l.Trim()).Where(l => l.Length > 0).ToList();
			bool Known(string line) => StillFloating.Any(n => line.StartsWith(n + " seed", System.StringComparison.Ordinal));
			List<string> floating = lines.Where(l => !Known(l)).ToList();
			Assert.IsEmpty(floating, string.Join(" | ", floating));
			List<string> fixedNow = StillFloating.Where(n => !lines.Any(l => l.StartsWith(n + " seed", System.StringComparison.Ordinal))).ToList();
			Assert.IsEmpty(fixedNow, "now standing in the ground: take them off StillFloating: " + string.Join(", ", fixedNow));
		}
	}
}
