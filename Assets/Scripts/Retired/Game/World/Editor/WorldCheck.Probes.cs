using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace World
{
	/// The world check's tests at a place: each layer's pieces against the ground under them as physics has it
	/// (PlanetPose), against the water, the fine ground's slopes, and the railway's clearance
	public static partial class WorldCheck
	{
		/// Names of things made to stand in or over water
		private static readonly string[] WaterBuilt = { "Bridge", "Pier", "Quay", "Jetty", "Pontoon", "Weir", "Dock", "Boat", "Kelp", "Reed" };

		private static readonly RaycastHit[] Hits = new RaycastHit[64];

		/// The ground's radius (m from the planet's centre, in its frame) under a direction: the nearest hit, in the
		/// physics pose, on anything the generator holds (its tiles and the fine ground standing in for them in holes)
		private static bool GroundRadius(Vector3 direction, out float radius)
		{
			Vector3 d = direction.normalized;
			Ray ray = new Ray(PlanetPose.ToPhysics(_body, d * (_radius * 1.15f)), PlanetPose.DirectionToPhysics(_body, -d).normalized);
			int n = Physics.RaycastNonAlloc(ray, Hits, _radius * 0.4f, ~0, QueryTriggerInteraction.Ignore);
			Transform generator = _generator.transform;
			float best = float.MaxValue;
			radius = 0;
			for (int k = 0; k < n; k++)
			{
				if (Hits[k].distance < best && Hits[k].collider.transform.IsChildOf(generator))
				{
					best = Hits[k].distance;
					radius = PlanetPose.ToLocal(_body, Hits[k].point).magnitude;
				}
			}

			return best < float.MaxValue;
		}

		private static float Metres(Vector3 a, Vector3 b) => Mathf.Acos(Mathf.Clamp(Vector3.Dot(a.normalized, b.normalized), -1f, 1f)) * _radius;

		/// One piece's base (a point in the planet's frame) against the ground under it: counted, and failed if it floats
		/// or is sunk; and against the water if asked
		private static void Base(string place, string layer, string key, string what, Vector3 local, HashSet<Collider> water)
		{
			string id = layer + "|" + key;
			if (Visited.Contains(id) || !GroundRadius(local, out float ground))
			{
				return;
			}

			Visited.Add(id);
			Sampled[layer] = Sampled.GetValueOrDefault(layer) + 1;
			Get("Floaters").Of++;
			Get("Sunk").Of++;
			float h = local.magnitude - ground;
			if (h > Over)
			{
				Floating[layer] = Floating.GetValueOrDefault(layer) + 1;
				Get("Floaters").Fail(id, h, $"{place}: {layer} {what} {h:F1} m up");
			}
			else if (h < -Over)
			{
				Sunk[layer] = Sunk.GetValueOrDefault(layer) + 1;
				Get("Sunk").Fail(id, h, $"{place}: {layer} {what} {-h:F1} m under");
			}

			if (water != null && !WaterBuilt.Any(w => what.Contains(w)))
			{
				Wet(place, layer, id, what, local, water);
			}
		}

		/// In the sea (its base under the sea's level), or under a lake's or river's surface
		private static void Wet(string place, string layer, string id, string what, Vector3 local, HashSet<Collider> water)
		{
			Check check = Get("Standing in water");
			check.Of++;
			float r = local.magnitude;
			if (_sea > 0 && r < _sea - 0.2f)
			{
				check.Fail(id, _sea - r, $"{place}: {layer} {what} {_sea - r:F1} m under the sea's level");
				return;
			}

			if (water.Count == 0)
			{
				return;
			}

			Vector3 d = local.normalized;
			Ray ray = new Ray(PlanetPose.ToPhysics(_body, d * (r + 60)), PlanetPose.DirectionToPhysics(_body, -d).normalized);
			int n = Physics.RaycastNonAlloc(ray, Hits, 59.8f, ~0, QueryTriggerInteraction.Collide);
			for (int k = 0; k < n; k++)
			{
				if (water.Contains(Hits[k].collider))
				{
					float depth = 60 - Hits[k].distance;
					check.Fail(id, depth, $"{place}: {layer} {what} {depth:F1} m under {Hits[k].collider.name.Replace(" (world check)", "")}");
					return;
				}
			}
		}

		/// Colliders for the water's surfaces (rivers' and lakes'), where physics has the planet, for this place's
		/// checks only: made, used and destroyed within one frame, so nothing else ever touches them
		private static List<GameObject> WaterProbes(out HashSet<Collider> colliders)
		{
			List<GameObject> probes = new List<GameObject>();
			colliders = new HashSet<Collider>();
			if (!WaterStreamer.Instance)
			{
				return probes;
			}

			Matrix4x4 toPhysics = PlanetPose.LocalToPhysics(_body) * _body.transform.worldToLocalMatrix;
			foreach (MeshFilter filter in WaterStreamer.Instance.GetComponentsInChildren<MeshFilter>())
			{
				if (!filter.sharedMesh || filter.sharedMesh.vertexCount < 3)
				{
					continue;
				}

				Matrix4x4 m = toPhysics * filter.transform.localToWorldMatrix;
				GameObject probe = new GameObject(filter.name + " (world check)") { hideFlags = HideFlags.DontSave };
				probe.transform.SetPositionAndRotation(m.GetPosition(), m.rotation);
				probe.transform.localScale = m.lossyScale;
				MeshCollider c = probe.AddComponent<MeshCollider>();
				c.sharedMesh = filter.sharedMesh;
				colliders.Add(c);
				probes.Add(probe);
			}

			Physics.SyncTransforms();
			return probes;
		}

		// ---- each layer

		private static void CountrysideAt(string place, Vector3 target, HashSet<Collider> water)
		{
			foreach (CountrysideCell cell in CountrysideStreamer.Instance.Live)
			{
				Vector3 site = new Vector3(cell.Plan.x, cell.Plan.y, cell.Plan.z);
				if (Metres(site, target) > Around + 120)
				{
					continue;
				}

				string use = CountrysideStreamer.Instance.Plan.useNames[cell.Plan.use];
				foreach (Dictionary<CountrysidePiece, List<Vector4>> seats in new[] { cell.GroupSeats, cell.DetailSeats })
				{
					foreach ((CountrysidePiece piece, List<Vector4> list) in seats)
					{
						int stride = piece.Tier is CountrysideTier.Building or CountrysideTier.Boundary ? 1 : 4;
						for (int k = 0; k < list.Count; k += stride)
						{
							Vector3 local = new Vector3(list[k].x, list[k].y, list[k].z).normalized * list[k].w;
							Base(place, "countryside", $"{cell.Plan.id}/{piece.Key}/{k}", $"{piece.Key} ({piece.Tier}) in {use} cell {cell.Plan.id}", local, water);
						}
					}
				}
			}
		}

		private static void SettlementsAt(string place, Vector3 target, HashSet<Collider> water)
		{
			Transform body = _body.transform;
			foreach (SettlementBuild3D s in WorldStreamer.Instance.Live.Values)
			{
				if (!s || !s.Built)
				{
					continue;
				}

				Transform buildings = s.transform.Find("Buildings");
				if (!buildings)
				{
					continue;
				}

				foreach (Transform b in buildings)
				{
					Vector3 local = body.InverseTransformPoint(b.position);
					if (Metres(local, target) <= Around)
					{
						Base(place, "settlement", s.name + "/" + b.name, $"{s.name} > {b.name}", local, water);
					}
				}
			}
		}

		private static void SitesAt(string place, Vector3 target, HashSet<Collider> water)
		{
			if (!AncientSiteStreamer.Instance)
			{
				return;
			}

			Transform body = _body.transform;
			foreach (KeyValuePair<string, AncientSiteStreamer.Site> kv in AncientSiteStreamer.Instance.Live)
			{
				if (!kv.Value.Built || !kv.Value.Root)
				{
					continue;
				}

				Vector3 local = body.InverseTransformPoint(kv.Value.Root.transform.position);
				if (Metres(local, target) <= Around)
				{
					Base(place, "site", kv.Key, kv.Key, local, water);
				}
			}
		}

		/// Open track: the bed (the top of the ballast less its depth) against the ground. Viaducts, bores and tubes stand
		/// clear of the ground by design, and stand in water by design, so they aren't checked here
		private static void RailAt(string place, Vector3 target)
		{
			const float Ballast = 0.3f;
			foreach (RailLine line in RailNetwork.Instance.Lines)
			{
				for (int i = 0; i < line.Count; i++)
				{
					if (line.Kind[i] != 'S' || Metres(line.Up[i], target) > Around)
					{
						continue;
					}

					Vector3 local = line.Up[i] * (_radius + line.Level[i] - Ballast);
					Base(place, "rail", $"{line.Name}/{i}", $"{line.Name} at {i * RailLine.Spacing:F0} m", local, null);
				}
			}
		}

		private static readonly List<Vector3> Vertices = new();
		private static readonly List<int> Indices = new();

		/// The fine ground's triangles near the place steeper than the limit and falling far enough to matter: the
		/// sheer sides of trenches and cuttings that ground edits made. Counted by patch, the worst of each reported
		private static void CliffsAt(string place, Vector3 target)
		{
			Check check = Get("Cliffs");
			Matrix4x4 toBody = _body.transform.worldToLocalMatrix;
			float cosLimit = Mathf.Cos(CliffDegrees * Mathf.Deg2Rad);
			foreach (Transform child in _generator.transform)
			{
				MeshFilter filter = child.GetComponent<MeshFilter>();
				if (!child.name.EndsWith(" Ground") || !filter || !filter.sharedMesh || !filter.sharedMesh.isReadable || check.Seen.Contains(child.name))
				{
					continue;
				}

				Matrix4x4 m = toBody * child.localToWorldMatrix;
				Mesh mesh = filter.sharedMesh;
				mesh.GetVertices(Vertices);
				int steep = 0, near = 0;
				float worst = 0, worstDrop = 0;
				Vector3 worstAt = Vector3.zero;
				for (int sub = 0; sub < mesh.subMeshCount; sub++)
				{
					mesh.GetTriangles(Indices, sub);
					for (int t = 0; t < Indices.Count; t += 3)
					{
						Vector3 a = m.MultiplyPoint3x4(Vertices[Indices[t]]);
						if (Metres(a, target) > Around)
						{
							continue;
						}

						near++;
						Vector3 b = m.MultiplyPoint3x4(Vertices[Indices[t + 1]]), c = m.MultiplyPoint3x4(Vertices[Indices[t + 2]]);
						Vector3 normal = Vector3.Cross(b - a, c - a);
						float length = normal.magnitude;
						if (length < 1e-6f)
						{
							continue;
						}

						Vector3 up = ((a + b + c) / 3).normalized;
						float cos = Mathf.Abs(Vector3.Dot(normal / length, up));
						float ra = a.magnitude, rb = b.magnitude, rc = c.magnitude;
						float drop = Mathf.Max(ra, Mathf.Max(rb, rc)) - Mathf.Min(ra, Mathf.Min(rb, rc));
						if (cos >= cosLimit || drop < CliffDrop)
						{
							continue;
						}

						steep++;
						float degrees = Mathf.Acos(cos) * Mathf.Rad2Deg;
						if (degrees > worst)
						{
							worst = degrees;
							worstDrop = drop;
							worstAt = a;
						}
					}
				}

				check.Of += near > 0 ? 1 : 0;
				if (steep > 0)
				{
					float fromSubject = Metres(worstAt, target);
					check.Fail(child.name, worst,
						$"{place}: {child.name}: {steep} of {near} triangles over {CliffDegrees} degrees, the worst {worst:F0} degrees falling {worstDrop:F1} m, " +
						$"{fromSubject:F0} m from the subject");
				}
			}
		}

		// ---- the railway's clearance

		/// The whole network's ground and drawn terrain (every level, and fine ground's heights), once
		private static void ClearanceWhole()
		{
			Check check = Get("Railway clearance");
			List<RailClearance.Hit> hits = RailClearance.Sweep(RailNetwork.Instance, out string _);
			hits.AddRange(RailClearance.SweepRendered(RailNetwork.Instance, out string _, out List<RailClearance.Surface> _));
			Clearance(check, "whole network", hits, false);
		}

		/// What is streamed in near the place: its colliders and the near terrain, along the lines within reach
		private static void ClearanceAt(string place, Vector3 target)
		{
			Check check = Get("Railway clearance");
			foreach (RailLine line in RailNetwork.Instance.Lines)
			{
				int from = -1, to = -1;
				for (int i = 0; i < line.Count; i++)
				{
					if (Metres(line.Up[i], target) <= Around)
					{
						from = from < 0 ? i : from;
						to = i;
					}
				}

				if (from < 0)
				{
					continue;
				}

				float a = from * RailLine.Spacing, b = to * RailLine.Spacing;
				List<RailClearance.Hit> hits = RailClearance.Sweep(RailNetwork.Instance, out string _, line.Name, a, b);
				hits.AddRange(RailClearance.SweepRendered(RailNetwork.Instance, out string _, out List<RailClearance.Surface> _, line.Name, a, b));
				Clearance(check, place, hits, true);
			}
		}

		/// Hits by bounds alone are candidates, noted but not failed; the rest fail
		private static void Clearance(Check check, string place, List<RailClearance.Hit> hits, bool near)
		{
			foreach (RailClearance.Hit hit in hits)
			{
				string key = $"{hit.Line}|{hit.S:F0}|{hit.Layer}|{hit.What}";
				if (hit.Layer == "renderer")
				{
					if (check.Seen.Add(key))
					{
						Candidates++;
					}

					continue;
				}

				check.Fail(key, near ? 1 : 0, $"{place}: {hit}");
			}
		}

		/// Renderers in the gauge by their bounds alone (candidates, not failures), and every piece already checked
		private static int Candidates;

		private static readonly HashSet<string> Visited = new();

		// ---- streaming

		/// Everything streamed in now, by layer and name: settlements, sites, water surfaces, railway pieces and fine ground
		private static IEnumerable<string> LiveKeys()
		{
			foreach (string name in WorldStreamer.Instance.Live.Keys)
			{
				yield return "settlement " + name;
			}

			if (AncientSiteStreamer.Instance)
			{
				foreach (KeyValuePair<string, AncientSiteStreamer.Site> kv in AncientSiteStreamer.Instance.Live)
				{
					if (kv.Value.Root)
					{
						yield return "site " + kv.Key;
					}
				}
			}

			if (WaterStreamer.Instance)
			{
				foreach (MeshFilter f in WaterStreamer.Instance.GetComponentsInChildren<MeshFilter>())
				{
					yield return "water " + f.name;
				}
			}

			foreach (Transform lineRoot in RailNetwork.Instance.transform)
			{
				foreach (Transform piece in lineRoot)
				{
					yield return $"rail {lineRoot.name}/{piece.name}";
				}
			}

			foreach (Transform child in _generator.transform)
			{
				if (child.name.EndsWith(" Ground"))
				{
					yield return "ground " + child.name;
				}
			}
		}

		/// A straight fly-through from the home station, low and fast, every streamer watched: nothing may load twice.
		/// The frame times on the way are kept too (hitches while streaming)
		private static IEnumerator FlyThrough()
		{
			Status = "flying through";
			Check check = Get("Streaming");
			WorldPlan plan = WorldStreamer.Instance.Plan;
			PlanSettlement home = plan.settlements.FirstOrDefault(x => x.name == "Teakside") ?? plan.settlements.FirstOrDefault(x => x.station >= 0);
			if (home == null || home.station < 0)
			{
				check.Skipped = true;
				check.Note = "no home station";
				yield break;
			}

			const float Speed = 120, Seconds = 30, Height = 60;
			string flying = CountrysideViews.Fly(home.station, 0, Speed, Seconds, Height);
			Dictionary<string, int> loads = new Dictionary<string, int>();
			HashSet<string> before = new HashSet<string>(LiveKeys());
			List<float> frames = new List<float>();
			int lastFrame = Time.frameCount;
			while (!CountrysideViews.Flown)
			{
				yield return null;
				if (Time.frameCount == lastFrame)
				{
					continue;
				}

				lastFrame = Time.frameCount;
				frames.Add(Time.unscaledDeltaTime * 1000);
				HashSet<string> now = new HashSet<string>(LiveKeys());
				foreach (string key in now)
				{
					if (!before.Contains(key))
					{
						loads[key] = loads.GetValueOrDefault(key) + 1;
					}
				}

				before = now;
			}

			CountrysideStreamer c = CountrysideStreamer.Instance;
			string countryside = CountrysideViews.Events();
			foreach (KeyValuePair<int, int> kv in c.Loads.Where(kv => kv.Value > 1))
			{
				check.Fail("cell " + kv.Key, kv.Value, $"countryside cell {kv.Key} loaded {kv.Value} times");
			}

			foreach (KeyValuePair<string, int> kv in loads.Where(kv => kv.Value > 1))
			{
				check.Fail(kv.Key, kv.Value, $"{kv.Key} loaded {kv.Value} times");
			}

			check.Of = c.Loads.Count + loads.Count;
			float worst = frames.Count > 0 ? frames.Max() : 0, average = frames.Count > 0 ? frames.Average() : 0;
			check.Note = $"{flying}; {loads.Count} other pieces loaded on the way; countryside: {countryside}; frames on the way: average {average:F1} ms, " +
			             $"worst {worst:F0} ms";
		}

		// ---- frame time

		/// The frame at two views (PerfSurvey, the layers left on): standing in the home city by its station, and in the
		/// fields beside the railway
		private static IEnumerator Frames()
		{
			Check check = Get("Frame");
			foreach (string site in new[] { "world-station", "world-farm-rail" })
			{
				Status = "frame time at " + site;
				if (!TestSites.Place(site, false, true))
				{
					check.Fail(site, 0, $"{site}: couldn't stand there: {TestSites.Report}");
					continue;
				}

				yield return Settle(4, 20);
				string name = "world-check-" + site.Substring(6);
				string path = $"Temp/perf/{name}.json";
				if (File.Exists(path))
				{
					File.Delete(path);
				}

				PerfSurvey.Measure(name, site, 5, false);
				float end = Time.realtimeSinceStartup + 40;
				while (!File.Exists(path) && Time.realtimeSinceStartup < end)
				{
					yield return null;
				}

				if (!File.Exists(path))
				{
					check.Fail(site, 0, $"{site}: no measurement ({PerfSurvey.Status})");
					continue;
				}

				PerfSurvey.Result r = JsonUtility.FromJson<PerfSurvey.Result>(File.ReadAllText(path));
				check.Of++;
				string numbers = $"{site}: average {r.avgMs:F1} ms, 95th {r.p95Ms:F1} ms, worst {r.worstMs:F0} ms, {r.drawCalls:F0} draw calls, " +
				                 $"{r.triangles / 1e6f:F2}M triangles";
				if (r.avgMs > AverageMs || r.worstMs > WorstMs || r.drawCalls > DrawCalls || r.triangles > Triangles)
				{
					check.Fail(site, r.avgMs, numbers);
				}
				else
				{
					check.Note += (check.Note == "" ? "" : "; ") + numbers;
				}
			}

			check.Note += $" (budgets: average {AverageMs} ms, worst {WorstMs} ms, {DrawCalls} draw calls, {Triangles / 1e6f}M triangles)";
		}
	}
}
