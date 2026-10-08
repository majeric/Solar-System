using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;
using FairWeather;
using UnityEngine;
using Debug = UnityEngine.Debug;
using Object = UnityEngine.Object;

namespace HumbleAbode
{
	/// One landmark from the land-use map: a stewardship post (a place of kind "post") or a region of ruins, where it
	/// stands once a spot has been found, and what's built there while the camera is near
	public class Landmark
	{
		public string Name, Detail;
		public bool Ruin;
		public int Region;
		/// The region's site (a unit direction in the planet's frame) and its mean height above the sea
		public Vector3 Site;
		public float Height;

		/// The spot chosen for it (the ground there, in the planet's frame), once searched; its turn about the radial
		public bool Searched, Found, Failed;
		public Vector3 Spot;
		public float Yaw;
		/// A post's clearing in the wild (m)
		public float Clearing;

		public string Status = "waiting";
		public GameObject Root;
		public LandmarkGround Ground;
		/// Main-thread time spent building it, its longest single step, and what it came to
		public double BuildMs, LongestStepMs;
		public string LongestStep;
		public int Triangles, Colliders;

		public readonly List<Object> Owned = new();
		public readonly List<Light> Lamps = new();
		public readonly List<Light> Beacons = new();
		public readonly List<LandmarkFlower> Flowers = new();

		public Vector3 Centre(float sea) => Found ? Spot : Site.normalized * (sea + Height);
	}

	/// A solar array's flower on its mast: it follows the sun by day and folds shut at night
	public class LandmarkFlower
	{
		public SolarFlower Flower;
		public Transform Mount;
		public float Boom;
		/// Below zero until first placed: a flower built at night starts shut, by day open
		public float Openness = -1;
	}

	/// Humble Abode's landmarks from the land-use map: the stewardship posts that still keep the rewilding going
	/// (LandmarkPosts) and the ruins of what was taken down for it (LandmarkRuins). Every landmark is built only while
	/// the camera is within BuildRange of it (the horizon is close) and dropped beyond DropRange, one at a time, its
	/// work cut into steps and run for at most BudgetMs a frame, so nothing hitches. Each is placed on the planet's
	/// real ground by rays down onto its collider, at the flattest dry spot near its region's site, and parented to the
	/// planet in its own frame. The posts' spots are found at load so their clearings in the wild are known before the
	/// wild grows there.
	public class LandmarkBuilder : MonoBehaviour
	{
		private static readonly int PlanetCentreId = Shader.PropertyToID("_PlanetCentre");
		private static readonly int ToSunId = Shader.PropertyToID("_ToSun");
		private static readonly int WindowLightId = Shader.PropertyToID("_WindowLight");
		private static readonly int WindowStrengthId = Shader.PropertyToID("_WindowStrength");

		// (off: Majeric, 2026-10-07: Humble Abode's surface decoration all switched off but the elevator and the wild, to build it back up)
		public static bool Enabled = false;
		public static LandmarkBuilder Instance { get; private set; }

		public const float BuildRange = 3000, DropRange = 3600;
		/// Main-thread time a frame for building (ms): steps start only while the frame has used less than this, and
		/// the longest single step is about 3 ms (a post's first house, the mast's lattice)
		public const float BudgetMs = 1;

		public readonly List<Landmark> Landmarks = new();
		public bool Ready { get; private set; }
		/// The longest frame's building work (ms), for review
		public double LongestFrameMs { get; private set; }

		internal CelestialBody Body;
		internal IRotatingFrame Frame;
		/// The sea's radius (m)
		public float Sea { get; private set; }
		internal LandUseMap Map;
		internal Material Structure, Beacon, SolarFrame, SolarPanel;

		private MeshCollider _terrain;
		private Transform _root, _sun;
		private IEnumerator _job;
		private Landmark _jobFor;
		private readonly Stopwatch _slice = new();
		private bool _excluding;
		private readonly List<Object> _owned = new();

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
		private static void Install()
		{
			if (!Enabled || FindFirstObjectByType<LandmarkBuilder>())
			{
				return;
			}
			foreach (CelestialBody body in FindObjectsByType<CelestialBody>(FindObjectsSortMode.None))
			{
				if (body.bodyName == "Humble Abode" && body.GetComponent<PlanetRotation>())
				{
					new GameObject("Landmarks").AddComponent<LandmarkBuilder>().Body = body;
				}
			}
		}

		private void Awake() => Instance = this;

		/// What's where and how it went, for review
		public string Report()
		{
			StringBuilder s = new StringBuilder();
			s.AppendLine($"Landmarks: {Landmarks.Count}, longest frame {LongestFrameMs:F2} ms");
			foreach (Landmark l in Landmarks)
			{
				float h = l.Found ? l.Spot.magnitude - Sea : l.Height;
				s.AppendLine($"  {l.Name} ({l.Detail}): {l.Status}, {h:F0} m up, {l.Triangles} triangles, {l.Colliders} colliders, " +
				             $"built in {l.BuildMs:F1} ms, longest step {l.LongestStepMs:F2} ms ({l.LongestStep})");
			}

			return s.ToString();
		}

		// ------------------------------------------------------------------------------------------------------------
		// Setting up

		private bool Prepare()
		{
			if (!Body)
			{
				return false;
			}
			CelestialBodyGenerator generator = Body.GetComponentInChildren<CelestialBodyGenerator>();
			if (!generator)
			{
				return false;
			}
			// The planet's own collider: the largest (the pilot town's ground has a collider of its own)
			foreach (MeshCollider c in generator.GetComponentsInChildren<MeshCollider>())
			{
				if (c.sharedMesh && (!_terrain || c.sharedMesh.bounds.size.sqrMagnitude > _terrain.sharedMesh.bounds.size.sqrMagnitude))
				{
					_terrain = c;
				}
			}

			if (!_terrain)
			{
				return false;
			}
			Frame = RotatingFrame.Of(Body);
			if (Frame == null)
			{
				return false;
			}
			Map = LandUseMap.Load();
			if (Map == null)
			{
				Debug.LogWarning("Landmarks: no land-use map; nothing to build");
				enabled = false;
				return false;
			}

			Sea = generator.GetOceanRadius();
			if (Sea <= 0)
			{
				Sea = Body.radius;
			}
			return true;
		}

		private void Setup()
		{
			_root = new GameObject("Landmarks") { layer = Body.gameObject.layer }.transform;
			_root.SetParent(Body.transform, false);
			_owned.Add(_root.gameObject);

			Shader shader = Shader.Find("HumbleAbode/Structure");
			Structure = new Material(shader) { name = "Landmark Structure" };
			// The aviation lights: the same shader, its lamp colour red
			Beacon = new Material(shader) { name = "Landmark Beacon" };
			Beacon.SetColor(WindowLightId, new Color(1f, 0.08f, 0.04f));
			Beacon.SetFloat(WindowStrengthId, 0);
			_owned.Add(Structure);
			_owned.Add(Beacon);

			// The solar arrays' panels and frames, as on Fair Weather's own array
			SolarArray array = FindAnyObjectByType<SolarArray>(FindObjectsInactive.Include);
			SolarFrame = array ? array.frame : null;
			SolarPanel = array ? array.panel : null;
			if (!SolarFrame)
			{
				SolarFrame = new Material(Shader.Find("Standard")) { name = "Landmark Solar Frame", color = TownGrammar.White };
				_owned.Add(SolarFrame);
			}

			if (!SolarPanel)
			{
				SolarPanel = new Material(Shader.Find("Standard")) { name = "Landmark Solar Panel", color = new Color(0.10f, 0.18f, 0.35f) };
				_owned.Add(SolarPanel);
			}

			foreach (LandUsePlace place in Map.places ?? Array.Empty<LandUsePlace>())
			{
				if (place.kind != "post" || place.centre < 0 || place.centre >= Map.regions.Length)
				{
					continue;
				}
				LandUseRegion region = Map.regions[place.centre];
				Landmarks.Add(new Landmark
				{
					Name = place.name, Detail = place.detail, Region = place.centre, Site = region.site.normalized, Height = region.height,
					// Round the house and its equipment: the solar flowers' petals and the mast's guys reach furthest
					Clearing = place.detail == "solar array" ? 36 : place.detail == "weather mast" ? 32 : 25,
				});
			}

			int ruins = 0;
			for (int r = 0; r < Map.regions.Length; r++)
			{
				if (Map.regions[r].Use != LandUse.Ruins)
				{
					continue;
				}
				LandUseRegion region = Map.regions[r];
				Landmarks.Add(new Landmark
				{
					Name = $"Ruins {++ruins}", Detail = "ruins", Ruin = true, Region = r, Site = region.site.normalized, Height = region.height,
				});
			}

			_job = SearchPosts();
			Ready = true;
		}

		/// Find every post's spot, then clear the wild round them
		private IEnumerator SearchPosts()
		{
			foreach (Landmark l in Landmarks)
			{
				if (l.Ruin)
				{
					continue;
				}
				IEnumerator search = FindSpot(l);
				while (search.MoveNext())
				{
					yield return null;
				}
			}

			if (!_excluding)
			{
				_excluding = true;
				WildScatter.Exclusions.Add(Clearing);
				if (WildScatter.Instance)
				{
					WildScatter.Instance.Refresh();
				}
			}
		}

		/// The wild keeps clear of the posts
		private bool Clearing(Vector3 point)
		{
			foreach (Landmark l in Landmarks)
			{
				if (!l.Ruin && l.Found && (point - l.Spot).sqrMagnitude < l.Clearing * l.Clearing)
				{
					return true;
				}
			}

			return false;
		}

		// ------------------------------------------------------------------------------------------------------------
		// The ground

		/// The planet's ground under a point (in the planet's frame; only its direction counts), by a ray down its radial
		/// onto the planet's own collider (never a tree, a building or the ship), at the planet's physics pose
		internal bool Ground(Vector3 at, out Vector3 point, out Vector3 normal)
		{
			Vector3 up = at.normalized;
			Vector3 top = Frame.ToWorld(up * (Sea + 1500));
			Vector3 centre = Frame.ToWorld(Vector3.zero);
			if (_terrain.Raycast(new Ray(top, (centre - top).normalized), out RaycastHit hit, 2500))
			{
				point = Frame.ToLocal(hit.point);
				normal = Quaternion.Inverse(Frame.PhysicsRotation) * hit.normal;
				return true;
			}

			point = normal = Vector3.zero;
			return false;
		}

		/// The flattest dry spot near a landmark's site, inside its region: rings of candidates round the site, each
		/// with four probes round it, scored by the rise over them and a little by the distance from the site
		private IEnumerator FindSpot(Landmark l)
		{
			Vector3 up = l.Site;
			Vector3 e1 = Vector3.ProjectOnPlane(Vector3.up, up);
			if (e1.sqrMagnitude < 1e-6f)
			{
				e1 = Vector3.ProjectOnPlane(Vector3.forward, up);
			}
			e1.Normalize();
			Vector3 e2 = Vector3.Cross(up, e1);
			float reach = l.Ruin ? 170 : 120, step = l.Ruin ? 24 : 16, probe = l.Ruin ? 24 : 14;
			float bestScore = float.MaxValue;
			for (int ring = 0; ring * step <= reach; ring++)
			{
				int count = ring == 0 ? 1 : 6 * ring;
				for (int k = 0; k < count; k++)
				{
					float angle = 2 * Mathf.PI * (k + 0.5f * (ring % 2)) / count;
					Vector3 offset = (e1 * Mathf.Cos(angle) + e2 * Mathf.Sin(angle)) * (ring * step);
					Vector3 dir = (up * Sea + offset).normalized;
					if (Map.RegionAt(dir) != l.Region)
					{
						continue;
					}
					if (!Ground(dir, out Vector3 centre, out _) || centre.magnitude < Sea + 2)
					{
						continue;
					}
					float low = centre.magnitude, high = low;
					bool dry = true;
					for (int p = 0; p < 4 && dry; p++)
					{
						Vector3 side = (p < 2 ? e1 : e2) * (p % 2 == 0 ? probe : -probe);
						if (!Ground(centre + side, out Vector3 at, out _))
						{
							dry = false;
							break;
						}

						float r = at.magnitude;
						dry = r > Sea + 1;
						low = Mathf.Min(low, r);
						high = Mathf.Max(high, r);
					}

					yield return null;
					if (!dry)
					{
						continue;
					}
					float score = high - low + ring * step * 0.01f;
					if (score >= bestScore)
					{
						continue;
					}
					bestScore = score;
					l.Spot = centre;
					l.Found = true;
				}
			}

			l.Searched = true;
			l.Yaw = (l.Region * 137.508f) % 360;
			if (!l.Found)
			{
				l.Failed = true;
				l.Status = "no dry ground in its region";
			}
		}

		// ------------------------------------------------------------------------------------------------------------
		// Streaming

		private void Update()
		{
			if (!Ready)
			{
				if (!Prepare())
				{
					return;
				}
				Setup();
			}

			Camera cam = Camera.main;
			if (cam)
			{
				Vector3 eye = Frame.ToLocal(cam.transform.position);
				Landmark nearest = null;
				float nearestSq = BuildRange * BuildRange;
				foreach (Landmark l in Landmarks)
				{
					float d = (l.Centre(Sea) - eye).sqrMagnitude;
					if (l.Root && d > DropRange * DropRange && l != _jobFor)
					{
						Drop(l);
					}
					if (!l.Root && !l.Failed && d < nearestSq)
					{
						nearest = l;
						nearestSq = d;
					}
				}

				if (_job == null && nearest != null)
				{
					_jobFor = nearest;
					_job = Build(nearest);
				}
			}

			if (_job != null)
			{
				Run();
			}
		}

		/// Run the current job's steps until the frame's budget is spent
		private void Run()
		{
			_slice.Restart();
			while (_job != null && _slice.Elapsed.TotalMilliseconds < BudgetMs)
			{
				double before = _slice.Elapsed.TotalMilliseconds;
				bool more;
				try
				{
					more = _job.MoveNext();
				}
				catch (Exception e)
				{
					Debug.LogException(e);
					more = false;
					if (_jobFor != null)
					{
						_jobFor.Failed = true;
						_jobFor.Status = "failed: " + e.Message;
						Drop(_jobFor);
					}
				}

				double step = _slice.Elapsed.TotalMilliseconds - before;
				if (_jobFor != null)
				{
					_jobFor.BuildMs += step;
					if (step > _jobFor.LongestStepMs)
					{
						_jobFor.LongestStepMs = step;
						_jobFor.LongestStep = more ? _job?.Current as string : "last";
					}
				}

				if (!more)
				{
					_job = null;
					_jobFor = null;
				}
			}

			LongestFrameMs = Math.Max(LongestFrameMs, _slice.Elapsed.TotalMilliseconds);
		}

		private IEnumerator Build(Landmark l)
		{
			l.Status = "building";
			l.BuildMs = l.LongestStepMs = 0;
			if (!l.Searched)
			{
				IEnumerator search = FindSpot(l);
				while (search.MoveNext())
				{
					yield return "search";
				}
			}

			if (l.Failed)
			{
				yield break;
			}
			l.Ground = l.Ruin ? new LandmarkGround(l.Spot, l.Yaw, 66, 6) : new LandmarkGround(l.Spot, l.Yaw, 40, 4);
			IEnumerator sample = l.Ground.Sample(this);
			while (sample.MoveNext())
			{
				yield return "ground";
			}

			l.Root = new GameObject(l.Name) { layer = Body.gameObject.layer };
			l.Root.transform.SetParent(_root, false);
			l.Root.transform.localPosition = l.Spot;
			l.Root.transform.localRotation = l.Ground.Rotation;
			yield return "root";

			IEnumerator parts = l.Ruin ? LandmarkRuins.Build(this, l) : LandmarkPosts.Build(this, l);
			while (parts.MoveNext())
			{
				yield return parts.Current;
			}

			foreach (Transform t in l.Root.GetComponentsInChildren<Transform>(true))
			{
				t.gameObject.layer = Body.gameObject.layer;
			}
			// Dissolve in rather than pop (built out of sight, three kilometres off, so the parts made along the way
			// going dark for a moment doesn't show)
			// Appear.On(l.Root);   // waits on Appear.cs compiling in Unity
			l.Status = "built";
			yield return "layers";
		}

		private void Drop(Landmark l)
		{
			if (l.Root)
			{
				Destroy(l.Root);
			}
			foreach (Object o in l.Owned)
			{
				if (o)
				{
					Destroy(o);
				}
			}

			l.Owned.Clear();
			l.Lamps.Clear();
			l.Beacons.Clear();
			l.Flowers.Clear();
			l.Root = null;
			l.Triangles = l.Colliders = 0;
			if (!l.Failed)
			{
				l.Status = "dropped";
			}
		}

		// ------------------------------------------------------------------------------------------------------------
		// Parts, for the posts and ruins

		/// The landmark's meshes: its structure in the shared material, its aviation lights in the red one
		internal void Finish(Landmark l, MeshKit kit, MeshKit beacon = null)
		{
			Part(l, "Structure", kit, Structure);
			if (beacon != null && beacon.Count > 0)
			{
				Part(l, "Beacons", beacon, Beacon);
			}
		}

		private void Part(Landmark l, string name, MeshKit kit, Material material)
		{
			Mesh mesh = kit.ToMesh($"{l.Name} {name}");
			l.Owned.Add(mesh);
			l.Triangles += kit.Triangles.Count / 3;
			GameObject go = new GameObject(name);
			go.transform.SetParent(l.Root.transform, false);
			go.AddComponent<MeshFilter>().sharedMesh = mesh;
			go.AddComponent<MeshRenderer>().sharedMaterial = material;
		}

		/// A box collider in the landmark's frame
		internal void Box(Landmark l, Vector3 centre, Quaternion rotation, Vector3 size)
		{
			GameObject go = new GameObject("Collider");
			go.transform.SetParent(l.Root.transform, false);
			go.transform.localPosition = centre;
			go.transform.localRotation = rotation;
			go.AddComponent<BoxCollider>().size = size;
			l.Colliders++;
		}

		/// A real lamp in the landmark's frame, on at night; a beacon blinks
		internal void Lamp(Landmark l, Vector3 at, Color colour, float range, float intensity, bool beacon = false)
		{
			GameObject go = new GameObject(beacon ? "Beacon Light" : "Lamp Light");
			go.transform.SetParent(l.Root.transform, false);
			go.transform.localPosition = at;
			Light light = go.AddComponent<Light>();
			light.type = LightType.Point;
			light.range = range;
			light.intensity = intensity;
			light.color = colour;
			light.shadows = LightShadows.None;
			light.enabled = false;
			(beacon ? l.Beacons : l.Lamps).Add(light);
		}

		// ------------------------------------------------------------------------------------------------------------
		// Night, the beacons, the solar flowers

		private void LateUpdate()
		{
			if (!Ready)
			{
				return;
			}
			if (!_sun)
			{
				foreach (CelestialBody body in FindObjectsByType<CelestialBody>(FindObjectsSortMode.None))
				{
					if (body.bodyType == CelestialBody.BodyType.Sun)
					{
						_sun = body.transform;
					}
				}
			}

			Vector3 centre = Body.transform.position;
			Vector3 toSun = _sun ? (_sun.position - centre).normalized : Vector3.zero;
			Structure.SetVector(PlanetCentreId, centre);
			Structure.SetVector(ToSunId, toSun);
			Beacon.SetVector(PlanetCentreId, centre);
			Beacon.SetVector(ToSunId, toSun);
			// Aviation lights: half a second in every one and a half
			bool blink = Time.time % 1.5f < 0.5f;
			bool anyBeacon = false;
			foreach (Landmark l in Landmarks)
			{
				if (!l.Root)
				{
					continue;
				}
				Vector3 up = (l.Root.transform.position - centre).normalized;
				float sun = _sun ? Vector3.Dot(up, toSun) : 1;
				bool night = sun < 0.05f;
				foreach (Light lamp in l.Lamps)
				{
					lamp.enabled = night;
				}
				foreach (Light beacon in l.Beacons)
				{
					beacon.enabled = night && blink;
					anyBeacon |= beacon.enabled;
				}

				foreach (LandmarkFlower f in l.Flowers)
				{
					Follow(f, _sun ? (_sun.position - f.Mount.position).normalized : f.Mount.up);
				}
			}

			Beacon.SetFloat(WindowStrengthId, anyBeacon ? 3 : 0);
		}

		/// A flower faces the sun, never lower than a little over the horizon (its petals clear the ground), open by day;
		/// it folds shut, facing up, once the sun has set
		private static void Follow(LandmarkFlower f, Vector3 toSun)
		{
			Vector3 up = f.Mount.up;
			float height = Vector3.Dot(toSun, up);
			int target = height > 0.02f ? 1 : 0;
			f.Openness = f.Openness < 0 ? target : Mathf.MoveTowards(f.Openness, target, Time.deltaTime / 20);
			f.Flower.SetOpenness(f.Openness);
			float lowest = Mathf.Sin(14 * Mathf.Deg2Rad);
			Vector3 aim = toSun;
			if (height < lowest)
			{
				Vector3 level = Vector3.ProjectOnPlane(toSun, up);
				if (level.sqrMagnitude < 1e-6f)
				{
					level = f.Mount.forward;
				}
				aim = level.normalized * Mathf.Cos(14 * Mathf.Deg2Rad) + up * lowest;
			}

			aim = Vector3.Slerp(up, aim, Mathf.SmoothStep(0, 1, f.Openness)).normalized;
			Vector3 side = Vector3.Cross(up, aim);
			Vector3 roll = side.sqrMagnitude > 1e-6f ? up : f.Mount.forward;
			f.Flower.Head.SetPositionAndRotation(f.Mount.position + aim * f.Boom, Quaternion.LookRotation(aim, roll));
		}

		private void OnDestroy()
		{
			if (_excluding)
			{
				WildScatter.Exclusions.Remove(Clearing);
			}
			foreach (Landmark l in Landmarks)
			{
				Drop(l);
			}
			foreach (Object o in _owned)
			{
				if (o)
				{
					Destroy(o);
				}
			}

			if (Instance == this)
			{
				Instance = null;
			}
		}
	}
}
