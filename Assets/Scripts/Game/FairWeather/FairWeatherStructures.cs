using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Kind = FairWeather.Networks.Kind;

namespace FairWeather
{
	/// Fair Weather's raised ways, built when the scene loads from the generator's networks (a small JSON file): the
	/// monorail's beam and its arches over the canal, the station decks with their canopies, the station bridges, the
	/// footbridges, and the cities' skywalks with their stairs. One mesh per ring chunk, with a collider, all in one
	/// vertex-coloured material; and beside it a far version without railings, lantern strips, undersides or single
	/// steps, drawn instead over a kilometre from the camera (ChunkLod; the colliders stay on the full mesh).
	[ExecuteAlways]
	public class FairWeatherStructures : MonoBehaviour
	{
		/// The chart this builds in: Fair Weather's ring (see GroundSpace). Set it before the object is
		/// enabled to build into another ground.
		public GroundSpace Space { get; set; } = GroundSpace.Ring;

		public TextAsset networks;
		public TextAsset heightGrid;
		public Material material;

		public Color concrete = new(0.93f, 0.92f, 0.89f);
		public Color track = new(0.72f, 0.74f, 0.78f);
		public Color deck = new(0.84f, 0.82f, 0.78f);
		public Color railing = new(0.62f, 0.78f, 0.86f, 0);
		public Color metal = new(0.35f, 0.37f, 0.40f);

		[Tooltip("Sunlight reflected off the ring's floor onto walls and undersides (the floor's colour times its reflectance)")]
		public Color bounce = new(0.34f, 0.38f, 0.30f);
		[Tooltip("Skylight: the sunlit air between the walls scattering light onto everything facing up (towards the axis)")]
		public Color sky = new(0.62f, 0.66f, 0.74f);

		private static readonly int Centre = Shader.PropertyToID("_FairWeatherCentre");
		private static readonly int Axis = Shader.PropertyToID("_FairWeatherAxis");
		private static readonly int ToSun = Shader.PropertyToID("_FairWeatherToSun");
		private static readonly int Bounce = Shader.PropertyToID("_FairWeatherBounce");
		private static readonly int Sky = Shader.PropertyToID("_FairWeatherSky");

		private Transform _sun;

		private readonly List<GameObject> _chunks = new();
		private readonly List<Mesh> _meshes = new();
		private RingGrid _height;

		/// Solid colliders for the landing pads, by chunk: one convex wedge per slice of the deck, its top exactly the
		/// deck's. The chunk's own collider is a surface, and a hollow slab only a metre thick: a skid landing hard could
		/// be pushed out through its underside and wedge the ship half into the pad. Solid wedges push it back up.
		private readonly Dictionary<int, List<Mesh>> _padSolids = new();

		/// Off only to show what the pads did without their solids (the physics tests)
		public static bool SolidPads = true;

		private static readonly List<FairWeatherStructures> Instances = new();

		/// Every structures builder loaded (for FairWeatherBudget)
		public static IReadOnlyList<FairWeatherStructures> All => Instances;

		/// The chunks' levels of detail: full near the camera, the far version beyond a kilometre
		public ChunkLod Lod { get; private set; }

		/// Building the far version: railings and lantern strips left out, stairs a plain ramp, landings coarser
		private bool _far;

		private void OnEnable()
		{
			Instances.Add(this);
			Build();
			CameraEvents.PreCull -= ApplyLod;
			CameraEvents.PreCull += ApplyLod;
		}

		private void OnDisable()
		{
			CameraEvents.PreCull -= ApplyLod;
			Instances.Remove(this);
			Clear();
		}

		private void ApplyLod(Camera cam) => Lod?.Apply(cam);

		/// Tells the structure shader where the ring and the sun are, so windows and lamps light where it is night
		private void LateUpdate()
		{
			Transform habitat = transform.parent ? transform.parent : transform;
			if (!_sun)
			{
				foreach (CelestialBody body in GameWorld.CurrentOrScene.Bodies)
				{
					if (body.bodyType == CelestialBody.BodyType.Sun)
					{
						_sun = body.transform;
					}
				}
			}

			Shader.SetGlobalVector(Centre, habitat.position);
			Shader.SetGlobalVector(Axis, habitat.up);
			Shader.SetGlobalVector(ToSun, _sun ? (_sun.position - habitat.position).normalized : Vector3.zero);
			Shader.SetGlobalVector(Bounce, bounce);
			Shader.SetGlobalVector(Sky, sky);
		}

		private void Clear()
		{
			foreach (GameObject chunk in _chunks)
			{
				if (chunk)
				{
					DestroyImmediate(chunk);
				}
			}

			foreach (Mesh mesh in _meshes)
			{
				if (mesh)
				{
					DestroyImmediate(mesh);
				}
			}

			_chunks.Clear();
			_meshes.Clear();
			_padSolids.Clear();
			Lod?.Clear();
		}

		private float Ground(float s, float a) => _height?.Sample(s, a) ?? 0;

		/// The ground's ways (streets, walkways, lanes, tracks, paths), by chunk, so piers can keep off them
		private List<Networks.Route>[] _groundWays;

		/// Whether a pier standing at a point, up to a height, would come up through another raised way's deck (a flight
		/// of stairs, a bridge or a walkway passing lower under this one): piers used to stand in the middle of stairs
		private bool UnderRaisedWay(float s, float a, float top, Networks.Route self, float clearance)
		{
			if (_raisedWays == null)
			{
				return false;
			}
			int chunk = Space.ChunkOf(s);
			for (int c = chunk - 1; c <= chunk + 1; c++)
			{
				List<Networks.Route> list = _raisedWays[(c + Space.Chunks) % Space.Chunks];
				if (list == null)
				{
					continue;
				}
				foreach (Networks.Route route in list)
				{
					if (route == self)
					{
						continue;
					}
					int count = route.loop ? route.points.Count : route.points.Count - 1;
					for (int k = 0; k < count; k++)
					{
						Vector3 p0 = route.points[k];
						Vector3 p1 = route.points[(k + 1) % route.points.Count];
						Vector2 seg = new Vector2(Space.Delta(p0.x, p1.x), p1.y - p0.y);
						Vector2 rel = new Vector2(Space.Delta(p0.x, s), a - p0.y);
						float t = seg.sqrMagnitude > 1e-6f ? Mathf.Clamp01(Vector2.Dot(rel, seg) / seg.sqrMagnitude) : 0;
						if ((rel - seg * t).magnitude >= route.width / 2 + clearance)
						{
							continue;
						}
						if (Mathf.Lerp(p0.z, p1.z, t) < top - 0.5f)
						{
							return true;
						}
					}
				}
			}

			return false;
		}

		private bool OnGroundWay(float s, float a, float clearance)
		{
			if (_groundWays == null)
			{
				return false;
			}
			int chunk = Space.ChunkOf(s);
			for (int c = chunk - 1; c <= chunk + 1; c++)
			{
				List<Networks.Route> list = _groundWays[(c + Space.Chunks) % Space.Chunks];
				if (list == null)
				{
					continue;
				}
				foreach (Networks.Route route in list)
				{
					int count = route.loop ? route.points.Count : route.points.Count - 1;
					for (int k = 0; k < count; k++)
					{
						Vector3 p0 = route.points[k];
						Vector3 p1 = route.points[(k + 1) % route.points.Count];
						Vector2 seg = new Vector2(Space.Delta(p0.x, p1.x), p1.y - p0.y);
						Vector2 rel = new Vector2(Space.Delta(p0.x, s), a - p0.y);
						float t = seg.sqrMagnitude > 1e-6f ? Mathf.Clamp01(Vector2.Dot(rel, seg) / seg.sqrMagnitude) : 0;
						if ((rel - seg * t).magnitude < route.width / 2 + clearance)
						{
							return true;
						}
					}
				}
			}

			return false;
		}

		public void Build()
		{
			Clear();
			_links = null;
			Networks data = networks ? Networks.FromJson(networks.text) : null;
			if (data == null || !material)
			{
				return;
			}
			_height = heightGrid ? RingGrid.Load(Space, heightGrid.bytes) : null;
			_groundWays = new List<Networks.Route>[Space.Chunks];
			foreach (Networks.Route route in data.routes.Where(r => !r.elevated && Networks.Paved(r.kind)))
			{
				foreach (int c in route.points.Select(p => Space.ChunkOf(p.x)).Distinct())
				{
					(_groundWays[c] ??= new List<Networks.Route>()).Add(route);
				}
			}

			// Stairs whose top lands on the side of another raised way: that way's railing opens for them
			_raisedWays = new List<Networks.Route>[Space.Chunks];
			foreach (Networks.Route route in data.routes.Where(r => r.elevated && r.kind is not (Kind.Monorail or Kind.PadDeck)))
			{
				foreach (int c in route.points.Select(p => Space.ChunkOf(p.x)).Distinct())
				{
					(_raisedWays[c] ??= new List<Networks.Route>()).Add(route);
				}
			}

			_stairTops = data.routes.Where(r => r.stairs && r.points.Count >= 2)
				.Select(r => (new Vector2(r.points[0].x, r.points[0].y), new Vector2(r.points[1].x, r.points[1].y), r.width / 2 + 0.1f)).ToList();

			MeshKit[] kits = BuildKits(data, false);
			MeshKit[] farKits = BuildKits(data, true);

			Lod ??= new ChunkLod(transform);
			for (int c = 0; c < Space.Chunks; c++)
			{
				if (kits[c] == null || kits[c].Count == 0)
				{
					continue;
				}
				Mesh mesh = kits[c].ToMesh($"Structures_{c:00}");
				_meshes.Add(mesh);
				GameObject chunk = new GameObject($"Structures_{c:00}") { hideFlags = HideFlags.DontSave | HideFlags.NotEditable, layer = gameObject.layer };
				chunk.transform.SetParent(transform, false);
				chunk.AddComponent<MeshFilter>().sharedMesh = mesh;
				MeshRenderer renderer = chunk.AddComponent<MeshRenderer>();
				renderer.sharedMaterial = material;
				chunk.AddComponent<MeshCollider>().sharedMesh = mesh;
				if (SolidPads && _padSolids.TryGetValue(c, out List<Mesh> solids))
				{
					foreach (Mesh solid in solids)
					{
						MeshCollider wedge = chunk.AddComponent<MeshCollider>();
						wedge.convex = true;
						wedge.sharedMesh = solid;
					}
				}

				MeshRenderer farRenderer = null;
				if (farKits[c] != null && farKits[c].Count > 0)
				{
					Mesh farMesh = farKits[c].ToMesh($"Structures_{c:00}_Far");
					_meshes.Add(farMesh);
					farRenderer = ChunkLod.MakeFar(chunk, farMesh, material);
				}

				Lod.Add(c, renderer, farRenderer);
				_chunks.Add(chunk);
			}
		}

		/// Every raised way into per-chunk kits, in full or (far) the far version
		private MeshKit[] BuildKits(Networks data, bool far)
		{
			_far = far;
			MeshKit[] kits = new MeshKit[Space.Chunks];
			MeshKit Kit(float s) => kits[Space.ChunkOf(s)] ??= new MeshKit(Space) { Far = far };

			foreach (Networks.Route route in data.routes.Where(r => r.elevated))
			{
				switch (route.kind)
				{
					case Kind.Monorail:
						Pieces(route, Kit, (kit, from, to) => kit.Sweep(route.points, -0.8f, 0.8f, -1.8f, 0, track, route.loop, false, null, from, to));
						break;
					case Kind.StationDeck:
						StationDeck(route, Kit(route.points[0].x));
						break;
					case Kind.PadDeck:
						PadDeck(route, Kit(route.points[0].x));
						break;
					case Kind.Skywalk when route.stairs:
						Stairs(route, Kit(route.points[0].x));
						break;
					default:
						Way(route, Kit);
						break;
				}
			}

			foreach (float s in data.arches)
			{
				Arch(s, Kit(s));
			}
			Junctions(data.routes.Where(r => r.elevated && r.kind is Kind.Skywalk or Kind.StationBridge or Kind.Footbridge).ToList(), Kit);
			_far = false;
			return kits;
		}

		/// Splits a route's segments among the chunks they start in
		private void Pieces(Networks.Route route, System.Func<float, MeshKit> kit, System.Action<MeshKit, int, int> sweep)
		{
			int n = route.loop ? route.points.Count : route.points.Count - 1;
			int start = 0;
			int chunk = Space.ChunkOf(route.points[0].x);
			for (int k = 1; k <= n; k++)
			{
				int c = k < n ? Space.ChunkOf(route.points[k].x) : -1;
				if (c == chunk)
				{
					continue;
				}
				sweep(kit(route.points[start].x), start, k);
				start = k;
				chunk = c;
			}
		}

		/// A walkway, ramp or footbridge: its deck, glass railings along both sides, and piers down to the ground
		private void Way(Networks.Route route, System.Func<float, MeshKit> kit)
		{
			float half = route.width / 2;
			Pieces(route, kit, (k, from, to) =>
			{
				k.Sweep(route.points, -half, half, -0.5f, 0, deck, route.loop, true, null, from, to);
			});

			// Far: the deck alone (and its piers); railings and lantern strips are under a pixel from a kilometre
			if (!_far)
			{
				Railings(route, kit, half);
			}
			Landings(route, kit);
			if (route.kind == Kind.Footbridge)
			{
				return;
			}
			Piers(route, kit);
		}

		private void Railings(Networks.Route route, System.Func<float, MeshKit> kit, float half)
		{
			// The railings, with a gap wherever a building's link bridge joins a skywalk (the link used to meet a closed
			// wall of glass). The gaps need points of their own, so the railings are swept along a copy of the way with
			// points added at each gap's ends, in runs that leave out the gap's segments on that side
			List<Vector3> railPoints = route.points;
			HashSet<int> gapsLeft = new HashSet<int>();
			HashSet<int> gapsRight = new HashSet<int>();
			if (route.kind is Kind.Skywalk or Kind.StationBridge)
			{
				railPoints = LinkGaps(route, gapsLeft, gapsRight);
			}
			Networks.Route rail = new Networks.Route { kind = route.kind, width = route.width, loop = route.loop, points = railPoints };
			bool lit = route.kind is Kind.StationBridge or Kind.Skywalk or Kind.Footbridge;
			Pieces(rail, kit, (k, from, to) =>
			{
				SweepRuns(k, railPoints, -half, -half + 0.08f, 0, 1.1f, railing, route.loop, from, to, gapsLeft, 1);
				SweepRuns(k, railPoints, half - 0.08f, half, 0, 1.1f, railing, route.loop, from, to, gapsRight, 1);
				SweepRuns(k, railPoints, -half - 0.05f, -half + 0.1f, 1.1f, 1.18f, metal, route.loop, from, to, gapsLeft, 1);
				SweepRuns(k, railPoints, half - 0.1f, half + 0.05f, 1.1f, 1.18f, metal, route.loop, from, to, gapsRight, 1);
				if (lit)
				{
					SweepRuns(k, railPoints, -half + 0.1f, -half + 0.16f, 1.02f, 1.1f, TownGrammar.Lantern, route.loop, from, to, gapsLeft, 0);
					SweepRuns(k, railPoints, half - 0.16f, half - 0.1f, 1.02f, 1.1f, TownGrammar.Lantern, route.loop, from, to, gapsRight, 0);
				}
			});
		}

		private void Landings(Networks.Route route, System.Func<float, MeshKit> kit)
		{
			// Round landings where the way turns sharply: swept as a mitre, the deck folded over itself at the corner
			int n = route.points.Count;
			for (int k = route.loop ? 0 : 1; k < (route.loop ? n : n - 1); k++)
			{
				Vector3 prev = route.points[(k - 1 + n) % n];
				Vector3 here = route.points[k];
				Vector3 next = route.points[(k + 1) % n];
				Vector2 d0 = new Vector2(Space.Delta(prev.x, here.x), here.y - prev.y);
				Vector2 d1 = new Vector2(Space.Delta(here.x, next.x), next.y - here.y);
				if (d0.sqrMagnitude > 1e-4f && d1.sqrMagnitude > 1e-4f && Vector2.Angle(d0, d1) > 45)
				{
					Landing(kit(here.x), here, route.width * 0.8f);
				}
			}
		}

		private void Piers(Networks.Route route, System.Func<float, MeshKit> kit)
		{
			// Piers every dozen metres or so, where the deck stands clear of the ground (not over the canal)
			float spacing = route.kind == Kind.Skywalk ? 15f : 12f;
			float travelled = spacing / 2;
			int count = route.loop ? route.points.Count : route.points.Count - 1;
			for (int k = 0; k < count; k++)
			{
				Vector3 p0 = route.points[k];
				Vector3 p1 = route.points[(k + 1) % route.points.Count];
				float length = new Vector2(Space.Delta(p0.x, p1.x), p1.y - p0.y).magnitude;
				while (travelled < length)
				{
					float t = travelled / length;
					float s = p0.x + Space.Delta(p0.x, p1.x) * t;
					float a = Mathf.Lerp(p0.y, p1.y, t);
					float h = Mathf.Lerp(p0.z, p1.z, t);
					float ground = Ground(s, a);
					if (h - ground > 2 && Mathf.Abs(a) > Space.CanalHalfWidth + 1)
					{
						// Keep off the paths below: slide the pier along the way a little, or leave it out
						foreach (float shift in new[] { 0f, 2f, -2f, 4f, -4f })
						{
							float tt = Mathf.Clamp01(t + shift / length);
							float ss = p0.x + Space.Delta(p0.x, p1.x) * tt;
							float aa = Mathf.Lerp(p0.y, p1.y, tt);
							if (OnGroundWay(ss, aa, 0.6f) || UnderRaisedWay(ss, aa, Mathf.Lerp(p0.z, p1.z, tt) - 0.5f, route, 0.6f))
							{
								continue;
							}
							kit(ss).Post(ss, aa, Ground(ss, aa) - 0.5f, Mathf.Lerp(p0.z, p1.z, tt) - 0.5f, route.kind == Kind.Skywalk ? 0.7f : 0.8f, concrete);
							break;
						}
					}

					travelled += spacing;
				}

				travelled -= length;
			}
		}

		/// Half the width of the opening left in a skywalk's railing where a link bridge (3 m wide) joins it
		private const float LinkGapHalf = 1.55f;

		/// The buildings' link bridges (from the paths' copy of the buildings), loaded once per build
		private List<Buildings.Building> _links;

		/// The raised ways (not the monorail's beam or the pads), by the chunks they pass through, for keeping piers off them
		private List<Networks.Route>[] _raisedWays;

		/// Every flight of stairs' top, the way it goes down (its next point), and its half width
		private List<(Vector2 top, Vector2 below, float half)> _stairTops = new();

		/// A copy of a skywalk's points with two added round each link bridge that joins it (the ends of its gap), and the
		/// gap's segments (index k: from point k to k + 1) on each side: left is the sweep's -x side, right its +x side
		private List<Vector3> LinkGaps(Networks.Route route, HashSet<int> left, HashSet<int> right)
		{
			_links ??= new List<Buildings.Building>();

			List<Vector3> points = new List<Vector3>(route.points);
			List<(float arc, bool onRight, float half)> joins = new List<(float arc, bool onRight, float half)>();
			// A flight of stairs that starts at this way's side (not at one of its ends, where it simply carries on)
			foreach ((Vector2 top, Vector2 _, float half) in _stairTops)
			{
				if (!NearestOnWay(points, route.loop, top, out float arc, out Vector3 at, out Vector3 tangent))
				{
					continue;
				}
				Vector2 offset = new Vector2(Space.Delta(at.x, top.x), top.y - at.y);
				if (offset.magnitude > route.width / 2 + 1 || offset.magnitude < route.width / 2 - 1.5f)
				{
					continue;
				}
				Vector3 here = Space.ToLocal(at.x, at.y, at.z);
				Vector3 toStairs = Space.ToLocal(top.x, top.y, at.z) - here;
				Vector3 rightDir = Vector3.Cross(Space.Up(at.x), tangent);
				joins.Add((arc, Vector3.Dot(rightDir, toStairs) > 0, half));
			}

			foreach (Buildings.Building b in _links)
			{
				// Where the link meets this skywalk: the point of the way nearest the link's skywalk end
				if (!NearestOnWay(points, route.loop, b.linkTo, out float arc, out Vector3 at, out Vector3 tangent))
				{
					continue;
				}
				Vector2 offset = new Vector2(Space.Delta(at.x, b.linkTo.x), b.linkTo.y - at.y);
				if (offset.magnitude > route.width / 2 + 1)
				{
					continue;
				}
				// Which side the building lies: towards its end of the link, against the way's right as MeshKit.Sweep takes it
				Vector3 here = Space.ToLocal(at.x, at.y, at.z);
				Vector3 toBuilding = Space.ToLocal(b.linkFrom.x, b.linkFrom.y, at.z) - here;
				Vector3 rightDir = Vector3.Cross(Space.Up(at.x), tangent);
				joins.Add((arc, Vector3.Dot(rightDir, toBuilding) > 0, LinkGapHalf));
			}

			foreach ((float arc, bool onRight, float half) in joins)
			{
				int start = Insert(points, route.loop, arc - half, left, right);
				int end = Insert(points, route.loop, arc + half, left, right);
				if (start < 0 || end < 0 || end <= start)
				{
					continue;
				}
				HashSet<int> gaps = onRight ? right : left;
				for (int k = start; k < end; k++)
				{
					gaps.Add(k);
				}
			}

			return points;
		}

		/// Adds a point at a distance along the way and returns its index (or the index of a point already within 5 cm),
		/// shifting the gap segments recorded so far to match; -1 if the distance is off the way's ends
		private int Insert(List<Vector3> points, bool loop, float arc, HashSet<int> left, HashSet<int> right)
		{
			int n = points.Count;
			int segments = loop ? n : n - 1;
			float travelled = 0f;
			for (int k = 0; k < segments; k++)
			{
				Vector3 p0 = points[k];
				Vector3 p1 = points[(k + 1) % n];
				Vector2 d = new Vector2(Space.Delta(p0.x, p1.x), p1.y - p0.y);
				float length = d.magnitude;
				if (arc <= travelled + length)
				{
					float t = Mathf.Clamp01((arc - travelled) / Mathf.Max(length, 1e-4f));
					if (t * length < 0.05f)
					{
						return k;
					}
					if ((1 - t) * length < 0.05f)
					{
						return k + 1;
					}
					points.Insert(k + 1, new Vector3(Space.Wrap(p0.x + d.x * t), p0.y + d.y * t, Mathf.Lerp(p0.z, p1.z, t)));
					// Segment k is now two (k and k + 1); a gap that covered it covers both, and later ones move up one
					Shift(left, k);
					Shift(right, k);
					return k + 1;
				}

				travelled += length;
			}

			return -1;
		}

		private static void Shift(HashSet<int> gaps, int split)
		{
			List<int> moved = gaps.Select(g => g > split ? g + 1 : g).ToList();
			if (gaps.Contains(split))
			{
				moved.Add(split + 1);
			}
			gaps.Clear();
			foreach (int g in moved)
			{
				gaps.Add(g);
			}
		}

		/// The point of a way nearest a ring-space position: its distance along the way (arc), the point and the way's
		/// direction there (local space)
		private bool NearestOnWay(List<Vector3> points, bool loop, Vector2 target, out float arc, out Vector3 at, out Vector3 tangent)
		{
			arc = 0;
			at = default;
			tangent = default;
			float best = float.MaxValue;
			float travelled = 0f;
			int n = points.Count;
			int segments = loop ? n : n - 1;
			for (int k = 0; k < segments; k++)
			{
				Vector3 p0 = points[k];
				Vector3 p1 = points[(k + 1) % n];
				Vector2 d = new Vector2(Space.Delta(p0.x, p1.x), p1.y - p0.y);
				float length = d.magnitude;
				if (length < 1e-4f)
				{
					continue;
				}
				Vector2 rel = new Vector2(Space.Delta(p0.x, target.x), target.y - p0.y);
				float t = Mathf.Clamp01(Vector2.Dot(rel, d) / (length * length));
				float dist = (rel - d * t).magnitude;
				if (dist < best)
				{
					best = dist;
					arc = travelled + length * t;
					at = new Vector3(Space.Wrap(p0.x + d.x * t), p0.y + d.y * t, Mathf.Lerp(p0.z, p1.z, t));
					tangent = (Space.ToLocal(p1.x, p1.y, p1.z) - Space.ToLocal(p0.x, p0.y, p0.z)).normalized;
				}

				travelled += length;
			}

			return best < float.MaxValue;
		}

		/// A sweep over segments [from, to) of a way, leaving out the segments listed (a railing with gaps)
		private static void SweepRuns(MeshKit k, List<Vector3> points, float x0, float x1, float y0, float y1, Color colour,
			bool loop, int from, int to, HashSet<int> skip, float lit)
		{
			int last = to < 0 ? (loop ? points.Count : points.Count - 1) : to;
			if (skip.Count == 0)
			{
				k.Sweep(points, x0, x1, y0, y1, colour, loop, true, null, from, to, lit);
				return;
			}

			int runStart = from;
			for (int i = from; i <= last; i++)
			{
				if (i < last && !skip.Contains(i))
				{
					continue;
				}
				if (i > runStart)
				{
					k.Sweep(points, x0, x1, y0, y1, colour, loop, true, null, runStart, i, lit);
				}
				runStart = i + 1;
			}
		}

		/// A station over the canal: the platform deck round the monorail, glass screens at its edges, columns up to
		/// the landing pad that is its roof. Lit: strips along the platform's edges and under the screens' rails,
		/// glowing at night
		private void StationDeck(Networks.Route route, MeshKit kit)
		{
			float half = route.width / 2;
			List<Vector3> points = route.points;
			kit.Sweep(points, -half, half, -0.8f, 0, deck);
			// Far: the glass screens left out; the platform's lit strips stay (they light at night)
			if (!_far)
			{
				kit.Sweep(points, -half, -half + 0.1f, 0, 1.2f, railing);
				kit.Sweep(points, half - 0.1f, half, 0, 1.2f, railing);
			}

			kit.Sweep(points, -half + 0.1f, -half + 0.35f, 0, 0.06f, TownGrammar.Lantern, false, true, null, 0, -1, 0);
			kit.Sweep(points, half - 0.35f, half - 0.1f, 0, 0.06f, TownGrammar.Lantern, false, true, null, 0, -1, 0);
			kit.Sweep(points, -half - 0.05f, -half + 0.15f, 1.1f, 1.2f, TownGrammar.Lantern, false, true, null, 0, -1, 0);
			kit.Sweep(points, half - 0.15f, half + 0.05f, 1.1f, 1.2f, TownGrammar.Lantern, false, true, null, 0, -1, 0);
			float top = Networks.PadHeight - 1.2f;
			float s0 = points[0].x;
			float length = Space.Delta(s0, points[^1].x);
			for (float d = 6f; d < length - 4; d += 12)
			{
				foreach (float a in new[] { -half + 2.5f, half - 2.5f })
				{
					kit.Post(s0 + d, a, points[0].z, top, 0.5f, concrete);
				}
			}
		}

		/// A landing pad on a station's roof: a round white deck with a raised rim, a cyan landing ring, lights round
		/// its edge and panels under it that glow at night; columns down to the platform (over the canal) or the
		/// ground
		private void PadDeck(Networks.Route route, MeshKit kit)
		{
			Vector3 c = route.points[0];
			float r = route.width / 2;
			const int n = 32;
			List<Vector3> ring = new List<Vector3>();
			List<Vector3> mark = new List<Vector3>();
			for (int k = 0; k < n; k++)
			{
				float angle = 2 * Mathf.PI * k / n;
				ring.Add(new Vector3(c.x + Mathf.Cos(angle) * r, c.y + Mathf.Sin(angle) * r, c.z));
				mark.Add(new Vector3(c.x + Mathf.Cos(angle) * r * 0.62f, c.y + Mathf.Sin(angle) * r * 0.62f, c.z));
			}

			Vector3 centre = Space.ToLocal(c.x, c.y, c.z);
			Vector3 below = Space.ToLocal(c.x, c.y, c.z - 1.2f);
			Vector3 up = Space.Up(c.x);
			for (int k = 0; k < n; k++)
			{
				Vector3 p0 = ring[k];
				Vector3 p1 = ring[(k + 1) % n];
				kit.Triangle(centre, Space.ToLocal(p0.x, p0.y, p0.z), Space.ToLocal(p1.x, p1.y, p1.z), up, deck);
				kit.Triangle(below, Space.ToLocal(p0.x, p0.y, p0.z - 1.2f), Space.ToLocal(p1.x, p1.y, p1.z - 1.2f), -up, concrete);
				if (!_far)
				{
					PadSolid(Space.ChunkOf(c.x), centre, Space.ToLocal(p0.x, p0.y, p0.z), Space.ToLocal(p1.x, p1.y, p1.z), up * 1.2f);
				}
				// Light panels under the deck, lighting the platform below
				if (k % 2 == 0)
				{
					Vector3 q0 = Vector3.Lerp(new Vector3(c.x, c.y, c.z), p0, 0.35f);
					Vector3 q1 = Vector3.Lerp(new Vector3(c.x, c.y, c.z), p1, 0.35f);
					Vector3 q2 = Vector3.Lerp(new Vector3(c.x, c.y, c.z), p1, 0.55f);
					Vector3 q3 = Vector3.Lerp(new Vector3(c.x, c.y, c.z), p0, 0.55f);
					kit.Quad(Space.ToLocal(q0.x, q0.y, q0.z - 1.25f), Space.ToLocal(q1.x, q1.y, q1.z - 1.25f),
						Space.ToLocal(q2.x, q2.y, q2.z - 1.25f), Space.ToLocal(q3.x, q3.y, q3.z - 1.25f), -up, TownGrammar.Lantern, 0);
				}
			}

			// The rim, open where a flight of stairs leaves the deck
			HashSet<int> gaps = new HashSet<int>();
			foreach ((Vector2 top, Vector2 _, float half) in _stairTops)
			{
				Vector2 d = new Vector2(Space.Delta(c.x, top.x), top.y - c.y);
				if (Mathf.Abs(d.magnitude - r) > 1.5f)
				{
					continue;
				}
				float angle = Mathf.Repeat(Mathf.Atan2(d.y, d.x), 2 * Mathf.PI);
				float spread = (half + 0.3f) / r;
				for (int k = 0; k < n; k++)
				{
					float a0 = 2 * Mathf.PI * k / n;
					float a1 = 2 * Mathf.PI * (k + 1) / n;
					if (Mathf.Abs(Mathf.DeltaAngle(angle * Mathf.Rad2Deg, (a0 + a1) * 0.5f * Mathf.Rad2Deg)) * Mathf.Deg2Rad < spread + Mathf.PI / n)
					{
						gaps.Add(k);
					}
				}
			}

			SweepRuns(kit, ring, -0.1f, 1.2f, -1.2f, 0.5f, concrete, true, 0, -1, gaps, 1);
			kit.Sweep(mark, -0.6f, 0.6f, 0, 0.03f, TownGrammar.Accent, true);
			for (int k = 0; k < n; k += 4)
			{
				if (gaps.Contains(k) || gaps.Contains((k + n - 1) % n))
				{
					continue;
				}
				Vector3 p = ring[k];
				kit.Post(p.x, p.y, p.z + 0.5f, p.z + 0.8f, 0.5f, TownGrammar.Lantern, 0);
			}

			// On a station's roof the platform's columns carry it; a pad on the ground stands on its own
			if (c.z > 6)
			{
				return;
			}
			for (int k = 0; k <= 6; k++)
			{
				float angle = 2 * Mathf.PI * k / 6;
				float rr = k == 6 ? 0 : r * 0.6f;
				float s = c.x + Mathf.Cos(angle) * rr;
				float a = c.y + Mathf.Sin(angle) * rr;
				kit.Post(s, a, Ground(s, a) - 0.5f, c.z - 1.2f, 1.4f, concrete);
			}
		}

		/// One solid wedge of a pad: the deck's triangle, and the same triangle a slab's depth below
		private void PadSolid(int chunk, Vector3 a, Vector3 b, Vector3 c, Vector3 depth)
		{
			Mesh mesh = new Mesh { name = "Pad Solid", hideFlags = HideFlags.DontSave };
			mesh.SetVertices(new List<Vector3> { a, b, c, a - depth, b - depth, c - depth });
			mesh.SetTriangles(new[] { 0, 1, 2, 3, 5, 4, 0, 3, 4, 0, 4, 1, 1, 4, 5, 1, 5, 2, 2, 5, 3, 2, 3, 0 }, 0);
			mesh.RecalculateBounds();
			_meshes.Add(mesh);
			if (!_padSolids.TryGetValue(chunk, out List<Mesh> list))
			{
				_padSolids[chunk] = list = new List<Mesh>();
			}
			list.Add(mesh);
		}

		/// A round landing on a raised way, in the station pads' language: a disc of deck with a thick white rim and a
		/// slim underside, where the way turns sharply or meets another at one height
		private void Landing(MeshKit kit, Vector3 c, float r)
		{
			int n = _far ? 10 : 20;
			List<Vector3> ring = new List<Vector3>();
			for (int k = 0; k < n; k++)
			{
				float angle = 2 * Mathf.PI * k / n;
				ring.Add(new Vector3(c.x + Mathf.Cos(angle) * r, c.y + Mathf.Sin(angle) * r, c.z));
			}

			// A hair above the ways' decks, so the landing reads as one surface where they meet
			Vector3 centre = Space.ToLocal(c.x, c.y, c.z + 0.01f);
			Vector3 below = Space.ToLocal(c.x, c.y, c.z - 0.5f);
			Vector3 up = Space.Up(c.x);
			for (int k = 0; k < n; k++)
			{
				Vector3 p0 = ring[k];
				Vector3 p1 = ring[(k + 1) % n];
				kit.Triangle(centre, Space.ToLocal(p0.x, p0.y, p0.z + 0.01f), Space.ToLocal(p1.x, p1.y, p1.z + 0.01f), up, deck);
				kit.Triangle(below, Space.ToLocal(p0.x, p0.y, p0.z - 0.5f), Space.ToLocal(p1.x, p1.y, p1.z - 0.5f), -up, concrete);
			}

			kit.Sweep(ring, -0.05f, 0.25f, -0.5f, 0.01f, concrete, true);
		}

		/// Where one raised way ends on another, a landing takes the join (instead of two decks meeting at an angle)
		private void Junctions(List<Networks.Route> raised, System.Func<float, MeshKit> kit)
		{
			foreach (Networks.Route route in raised.Where(r => !r.loop && !r.stairs && r.points.Count >= 2))
			{
				foreach (Vector3 end in new[] { route.points[0], route.points[^1] })
				{
					foreach (Networks.Route other in raised.Where(o => o != route && !o.stairs))
					{
						int count = other.loop ? other.points.Count : other.points.Count - 1;
						bool met = false;
						for (int k = 0; k < count && !met; k++)
						{
							Vector3 p0 = other.points[k];
							Vector3 p1 = other.points[(k + 1) % other.points.Count];
							Vector2 seg = new Vector2(Space.Delta(p0.x, p1.x), p1.y - p0.y);
							Vector2 rel = new Vector2(Space.Delta(p0.x, end.x), end.y - p0.y);
							float t = seg.sqrMagnitude > 1e-6f ? Mathf.Clamp01(Vector2.Dot(rel, seg) / seg.sqrMagnitude) : 0;
							float h = Mathf.Lerp(p0.z, p1.z, t);
							met = (rel - seg * t).magnitude < other.width / 2 + 1 && Mathf.Abs(h - end.z) < 1.5f;
						}

						if (!met)
						{
							continue;
						}
						Landing(kit(end.x), end, Mathf.Max(route.width, other.width) * 0.85f);
						break;
					}
				}
			}
		}

		/// Stairs from a skywalk down to the ground: steps between two stringers
		private void Stairs(Networks.Route route, MeshKit kit)
		{
			Vector3 top = route.points[0];
			Vector3 foot = route.points[^1];
			float rise = top.z - foot.z;
			int steps = Mathf.Max(2, Mathf.CeilToInt(rise / 0.18f));
			float half = route.width / 2;
			// Far: one sloping deck instead of the steps
			if (_far)
			{
				kit.Sweep(route.points, -half, half, -0.12f, 0.06f, deck);
			}
			for (int k = 0; k < (_far ? 0 : steps); k++)
			{
				float t0 = (float)k / steps;
				float t1 = (float)(k + 1) / steps;
				float h = Mathf.Lerp(top.z, foot.z, t1);
				List<Vector3> line = new List<Vector3>
				{
					new(top.x + Space.Delta(top.x, foot.x) * t0, Mathf.Lerp(top.y, foot.y, t0), h),
					new(top.x + Space.Delta(top.x, foot.x) * t1, Mathf.Lerp(top.y, foot.y, t1), h),
				};
				kit.Sweep(line, -half, half, -0.12f, 0.06f, deck);
			}

			kit.Sweep(route.points, -half - 0.12f, -half, -0.3f, 1.0f, concrete);
			kit.Sweep(route.points, half, half + 0.12f, -0.3f, 1.0f, concrete);
		}

		/// An arch over the canal from quay to quay, carrying the monorail's beam at its crown
		private void Arch(float s, MeshKit kit)
		{
			float span = Space.CanalHalfWidth + 1.5f;
			float crown = Networks.MonorailHeight - 1.8f;
			List<Vector3> points = new List<Vector3>();
			int steps = _far ? 10 : 20;
			for (int k = 0; k <= steps; k++)
			{
				float theta = Mathf.PI * k / steps;
				points.Add(new Vector3(s, -span * Mathf.Cos(theta), crown * Mathf.Pow(Mathf.Max(0, Mathf.Sin(theta)), 0.6f)));
			}

			// All four faces even far away: across the canal the sweep's "underside" may be the arch's outer face
			bool far = kit.Far;
			kit.Far = false;
			kit.Sweep(points, -0.6f, 0.6f, -1.0f, 0, concrete, false, true, Space.Along(s));
			kit.Far = far;
		}
	}
}
