using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace World
{
	/// The railway's clearance check (Majeric, 2026-10-24: "we need to ensure that the train doesn't intersect other
	/// geometry"): the train's loading gauge, with a margin, swept along every line, and everything inside it reported
	/// with its line and distance. Three sweeps: the planet's ground (its heights with every installed edit, over the
	/// whole of every open line), the colliders that exist now (what is streamed in near the camera, from every layer),
	/// and the renderers that exist now (by their bounds, so a hit there is a candidate). The railway's own pieces and
	/// the train don't count. Run from Heliopause > World > Railway Clearance (play mode), and by the train's ride test.
	public static partial class RailClearance
	{
		/// The loading gauge round the line (m): half its width, its floor above the top of the ballast and its roof,
		/// and the margin added all round
		public const float HalfWidth = 1.7f, Floor = 0.4f, Roof = 4.6f, Margin = 0.3f;

		/// The train as built (TrainGraphs): half its body's width and its roof over the rails, and the pantograph's
		/// collector on the middle car's roof, half its width and its top
		public const float CarHalfWidth = 1.45f, CarRoof = 3.3f, CollectorHalf = 0.95f, CollectorTop = 5.03f;

		/// The bore's horseshoe as built (RailGraphs): straight sides to the spring, a half circle over them, 6.6 m wide and
		/// 5.2 m high over the ballast
		public const float BoreHalfWidth = 3.3f, BoreSpring = 1.9f;

		/// How far a corner of something (out from the line's centre, up from the ballast) stands inside the bore's lining (m)
		public static float BoreRoom(float across, float up)
		{
			return up <= BoreSpring ? BoreHalfWidth - across : BoreHalfWidth - new Vector2(across, up - BoreSpring).magnitude;
		}

		public sealed class Hit
		{
			public string Line;
			public float S;
			public char Kind;
			public string Layer;
			public string What;

			public override string ToString() => $"{Line} at {S:F0} m ({Kind}): {Layer} {What}";
		}

		/// Every hit, and a summary of the counts by layer. lineName narrows it to one line (null: all);
		/// from and to narrow it to a stretch of that line (m).
		public static List<Hit> Sweep(RailNetwork network, out string summary, string lineName = null, float from = 0, float to = float.MaxValue)
		{
			List<Hit> hits = new List<Hit>();
			float radius = network.Radius;
			Transform body = network.Body.transform;
			CelestialBodyGenerator generator = network.Body.GetComponentInChildren<CelestialBodyGenerator>();

			// The ground: at the middle and both edges of the gauge, over the open line only (tunnels are under it by design)
			List<(RailLine Line, int Sample)> where = new List<(RailLine, int)>();
			List<Vector3> probes = new List<Vector3>();
			foreach (RailLine line in network.Lines)
			{
				if (lineName != null && line.Name != lineName)
				{
					continue;
				}

				for (int i = 0; i < line.Count; i++)
				{
					float s = i * RailLine.Spacing;
					if (s < from || s > to || line.Kind[i] == 'T' || line.Kind[i] == 'U')
					{
						continue;
					}

					Vector3 side = Vector3.Cross(line.Up[i], line.Tangent(i, radius)) * (HalfWidth + Margin);
					Vector3 p = line.Point(i, radius);
					where.Add((line, i));
					probes.Add(p.normalized);
					probes.Add((p + side).normalized);
					probes.Add((p - side).normalized);
				}
			}

			int samples = where.Count, groundHits = 0, colliderHits = 0, rendererHits = 0, loaded = 0;
			if (generator && samples > 0)
			{
				float[] ground = GroundEdits.Sample(generator.body.shape, radius, probes.ToArray());
				for (int k = 0; k < samples; k++)
				{
					(RailLine line, int i) = where[k];
					float over = Mathf.Max(ground[3 * k], Mathf.Max(ground[3 * k + 1], ground[3 * k + 2])) - line.Level[i];
					if (over > Floor)
					{
						hits.Add(new Hit { Line = line.Name, S = i * RailLine.Spacing, Kind = line.Kind[i], Layer = "ground", What = $"{over:F1} m over the line" });
						groundHits++;
					}
				}
			}

			// What exists now: colliders and renderers inside the gauge's box at every sample
			Transform own = network.transform;
			RailTrain train = network.Train;
			Collider[] overlaps = new Collider[256];
			List<Renderer> renderers = new List<Renderer>();
			foreach (Renderer r in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
			{
				Vector3 size = r.bounds.size;
				if (r.enabled && r.gameObject.activeInHierarchy && size.x < 150 && size.y < 150 && size.z < 150 && !Own(r.transform, own, train))
				{
					renderers.Add(r);
				}
			}

			Dictionary<Vector3Int, List<Renderer>> grid = new Dictionary<Vector3Int, List<Renderer>>();
			foreach (Renderer r in renderers)
			{
				Bounds b = r.bounds;
				Vector3Int lo = Vector3Int.FloorToInt(b.min / 20), hi = Vector3Int.FloorToInt(b.max / 20);
				for (int x = lo.x; x <= hi.x; x++)
				{
					for (int y = lo.y; y <= hi.y; y++)
					{
						for (int z = lo.z; z <= hi.z; z++)
						{
							Vector3Int key = new Vector3Int(x, y, z);
							if (!grid.TryGetValue(key, out List<Renderer> list))
							{
								list = new List<Renderer>();
								grid[key] = list;
							}

							list.Add(r);
						}
					}
				}
			}

			// (the margin at the sides and over the roof, not under the floor: what lies on the ballast, a level crossing's
			// panels and the bed's own ground, stands under the train)
			Vector3 half = new Vector3(HalfWidth + Margin, (Roof + Margin - Floor) / 2, RailLine.Spacing / 2);
			HashSet<Object> seen = new HashSet<Object>();
			// The colliders are where physics has them: the planet's rigidbody pose, not its transform (interpolated
			// between steps, it put the gauge a metre or more off the ground's colliders, 2026-10-24)
			Physics.SyncTransforms();
			Rigidbody planet = network.Body.GetComponent<Rigidbody>();
			Quaternion turn = planet ? planet.rotation : body.rotation;
			Matrix4x4 toPhysics = planet ? Matrix4x4.TRS(planet.position, planet.rotation, body.lossyScale) : body.localToWorldMatrix;
			foreach ((RailLine line, int i) in where)
			{
				Vector3 up = turn * line.Up[i];
				Quaternion rotation = Quaternion.LookRotation(turn * line.Tangent(i, radius), up);
				Vector3 centre = toPhysics.MultiplyPoint3x4(line.Point(i, radius)) + up * ((Roof + Margin + Floor) / 2);
				int n = Physics.OverlapBoxNonAlloc(centre, half, overlaps, rotation, ~0, QueryTriggerInteraction.Ignore);
				bool any = false;
				for (int k = 0; k < n; k++)
				{
					Collider c = overlaps[k];
					any = true;
					if (Own(c.transform, own, train) || c.GetComponentInParent<PlayerController>() || c.GetComponentInParent<Ship>())
					{
						continue;
					}

					hits.Add(new Hit { Line = line.Name, S = i * RailLine.Spacing, Kind = line.Kind[i], Layer = "collider", What = Path(c.transform) });
					colliderHits++;
				}

				loaded += any ? 1 : 0;
				// Renderers' bounds follow the transforms
				centre = body.TransformPoint(line.Point(i, radius)) + body.TransformDirection(line.Up[i]) * ((Roof + Margin + Floor) / 2);
				rotation = Quaternion.LookRotation(body.TransformDirection(line.Tangent(i, radius)), body.TransformDirection(line.Up[i]));
				Bounds box = new Bounds(centre, Vector3.zero);
				foreach (Vector3 corner in new[] { new Vector3(-1, -1, -1), new Vector3(1, 1, 1), new Vector3(-1, 1, 1), new Vector3(1, -1, -1) })
				{
					box.Encapsulate(centre + rotation * Vector3.Scale(corner, half));
					box.Encapsulate(centre - rotation * Vector3.Scale(corner, half));
				}

				if (!grid.TryGetValue(Vector3Int.FloorToInt(centre / 20), out List<Renderer> candidates))
				{
					continue;
				}

				foreach (Renderer r in candidates)
				{
					if (r.bounds.Intersects(box) && seen.Add(r))
					{
						hits.Add(new Hit { Line = line.Name, S = i * RailLine.Spacing, Kind = line.Kind[i], Layer = "renderer", What = Path(r.transform) });
						rendererHits++;
					}
				}
			}

			summary = $"Railway clearance: {samples} open samples swept ({samples * RailLine.Spacing / 1000:F1} km); ground over the line at {groundHits}, " +
			          $"colliders {colliderHits} (at the {loaded} samples where anything is loaded), renderers {rendererHits} (by bounds)";
			return hits;
		}

		/// The sweep as text: the summary, then every hit, grouped by line
		public static string Report(RailNetwork network, int most = 400)
		{
			List<Hit> hits = Sweep(network, out string summary);
			hits.AddRange(SweepRendered(network, out string drawn, out List<Surface> _));
			StringBuilder text = new StringBuilder(summary).AppendLine().AppendLine(drawn);
			for (int k = 0; k < hits.Count && k < most; k++)
			{
				text.AppendLine(hits[k].ToString());
			}

			if (hits.Count > most)
			{
				text.AppendLine($"... and {hits.Count - most} more");
			}

			return text.ToString();
		}

		/// The railway's own pieces and the train's cars (each its own object)
		private static bool Own(Transform t, Transform network, RailTrain train)
		{
			if (t.IsChildOf(network))
			{
				return true;
			}

			if (!train)
			{
				return false;
			}

			foreach (FairWeather.MonorailCar car in train.Cars)
			{
				if (car && t.IsChildOf(car.transform))
				{
					return true;
				}
			}

			return false;
		}

		private static string Path(Transform t)
		{
			string path = t.name;
			for (int k = 0; k < 3 && t.parent; k++)
			{
				t = t.parent;
				path = t.name + "/" + path;
			}

			return path;
		}
	}
}
