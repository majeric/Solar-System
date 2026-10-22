using System.Collections.Generic;
using System.Diagnostics;
using FairWeather;
using UnityEngine;
using Debug = UnityEngine.Debug;
using Form = FairWeather.Buildings.Form;
using Purpose = FairWeather.Buildings.Purpose;

namespace HumbleAbode
{
	/// A pilot town on Humble Abode, by hand (step 1 of docs/humble-abode-decoration-plan.md): one small patch beside
	/// the space elevator's base, with the planet's own heights read back on a 2 m grid, lightly graded for a path and
	/// a few plots, a fine terrain mesh and collider cut into the planet's (TerrainHoles), and a handful of buildings,
	/// lamps and benches from Fair Weather's building grammar placed from a hand-written list, upright on the radial.
	///
	/// Built a moment after load, once the elevator has found its site. Everything is parented to the planet (the
	/// ground to its generator, which is scaled by the radius; the buildings to the body itself), so it turns with the
	/// planet and the floating origin moves it with everything else.
	public class PilotTown : MonoBehaviour
	{
		private static readonly int PlanetCentreId = Shader.PropertyToID("_PlanetCentre");
		private static readonly int ToSunId = Shader.PropertyToID("_ToSun");

		// (off: Majeric, 2026-10-07: Humble Abode's surface decoration all switched off but the elevator and the wild, to build it back up)
		public static bool Enabled = false;
		public static PilotTown Instance { get; private set; }

		/// The patch's map, in metres from the elevator's ribbon: x along the equator (east, or west on the south side),
		/// y away from the equator (north, or south)
		public const float HalfLength = 200;
		public const float Near = 150, Far = 510;
		public const float Edge = 60, Blend = 30;

		/// What was built and how long it took, for review
		public string Report { get; private set; } = "Not built";

		public PatchFrame Frame { get; private set; }
		public PatchGround Ground { get; private set; }
		public bool Built { get; private set; }

		private CelestialBody _body;
		private CelestialBodyGenerator _generator;
		private TerrainHoles.Hole _hole;
		private Material _structure;
		private Transform _sun;
		private readonly List<Light> _lamps = new();
		private readonly List<Object> _owned = new();
		private Transform _town;

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
		private static void Install()
		{
			if (!Enabled)
			{
				return;
			}
			foreach (CelestialBody body in FindObjectsByType<CelestialBody>(FindObjectsSortMode.None))
			{
				if (body.bodyName == "Humble Abode" && body.GetComponent<PlanetRotation>() && !FindFirstObjectByType<PilotTown>())
				{
					new GameObject("Pilot Town").AddComponent<PilotTown>()._body = body;
				}
			}
		}

		private System.Collections.IEnumerator Start()
		{
			Instance = this;
			// The elevator finds its site from the terrain's collider a second in; the town goes beside it
			float wait = 0f;
			while (!(SpaceElevator.Instance && SpaceElevator.Instance.Built) && wait < 30)
			{
				wait += Time.deltaTime;
				yield return null;
			}

			_generator = _body ? _body.GetComponentInChildren<CelestialBodyGenerator>() : null;
			if (!SpaceElevator.Instance || !SpaceElevator.Instance.Built || !_generator || !_generator.NearMesh)
			{
				Report = "No elevator or no planet mesh: not built";
				yield break;
			}

			try
			{
				Build();
			}
			catch (System.Exception e)
			{
				Report = "Failed: " + e;
				Debug.LogException(e);
			}
		}

		private void Build()
		{
			Stopwatch timer = Stopwatch.StartNew();
			IRotatingFrame frame = RotatingFrame.Of(_body);
			SpaceElevator.Instance.TryGetStationFloor(0, 0, out Vector3 floor, out _);
			Vector3 radial = frame.ToLocal(floor).normalized;
			Vector3 east = Vector3.Cross(Vector3.up, radial).normalized;   // along the equator, as the elevator has it
			float sea = _generator.GetOceanRadius();

			// North or south of the base, whichever is more land and less slope
			float side = PickSide(radial, east, sea);
			Frame = new PatchFrame(radial, east * side, _body.radius);
			Rect hole = new Rect(-HalfLength, Near, 2 * HalfLength, Far - Near);
			Ground = new PatchGround(Frame, hole, Edge, Blend);
			if (!Ground.ReadTrue(_generator))
			{
				throw new System.Exception("Height read-back returned nothing");
			}
			long readMs = timer.ElapsedMilliseconds;
			if (!Ground.ReadCoarse(_generator))
			{
				throw new System.Exception("No coarse mesh to meet");
			}
			long coarseMs = timer.ElapsedMilliseconds - readMs;

			// The plan, graded into the ground: the path first, then the plots on it
			List<Lot> plan = Plan();
			Rect inner = Ground.Inner;
			float spine = inner.center.y;
			List<Vector2> path = new List<Vector2> { new(inner.xMin - 10, spine), new(inner.xMax + 10, spine) };
			List<Vector2> spur = new List<Vector2> { new(0, spine), new(0, inner.yMin - 10) };
			List<Vector3> pathBed = Ground.Path(path, 2.5f, 4, 40);
			List<Vector3> spurBed = Ground.Path(spur, 1.75f, 3, 30);
			foreach (Lot p in plan)
			{
				p.level = Ground.Level(p.plot, 7);
			}
			long gradeMs = timer.ElapsedMilliseconds - readMs - coarseMs;

			// The ground: render mesh with the planet's own material, collider, and the hole under them
			Mesh groundMesh = Ground.RenderMesh();
			Mesh colliderMesh = Ground.ColliderMesh();
			_owned.Add(groundMesh);
			_owned.Add(colliderMesh);
			GameObject ground = new GameObject("Pilot Town Ground") { layer = _generator.gameObject.layer };
			ground.transform.SetParent(_generator.transform, false);
			ground.AddComponent<MeshFilter>().sharedMesh = groundMesh;
			ground.AddComponent<MeshRenderer>().sharedMaterial = _generator.TerrainMaterial;
			GameObject groundCollider = new GameObject("Pilot Town Ground Collider") { layer = _generator.gameObject.layer };
			groundCollider.transform.SetParent(_generator.transform, false);
			groundCollider.AddComponent<MeshCollider>().sharedMesh = colliderMesh;
			_owned.Add(ground);
			_owned.Add(groundCollider);
			long meshMs = timer.ElapsedMilliseconds - readMs - coarseMs - gradeMs;
			_hole = Frame.Hole(hole);
			TerrainHoles.Add(_body, _hole);
			long groundMs = timer.ElapsedMilliseconds - readMs - coarseMs - gradeMs;

			// The town: buildings, props, the paths' paving, in a frame at the patch centre
			_town = new GameObject("Pilot Town Buildings") { layer = _body.gameObject.layer }.transform;
			_town.SetParent(_body.transform, false);
			_town.localPosition = Frame.Centre * Frame.Radius;
			_town.localRotation = Quaternion.LookRotation(Frame.North, Frame.Centre);
			_owned.Add(_town.gameObject);
			_structure = new Material(Shader.Find("HumbleAbode/Structure")) { name = "Pilot Town Structure" };
			_owned.Add(_structure);
			MeshKit kit = new MeshKit(GroundSpace.Ring);
			int buildings = 0;
			foreach (Lot p in plan)
			{
				Buildings.Building b = p.building;
				b.s = 0;
				b.a = 0;
				b.yaw = 0;
				b.ground = 0;
				b.plinth = -0.8f;
				MeshKit one = new MeshKit(GroundSpace.Ring);
				new TownGrammar(one).Build(b);
				Place(one, kit, p.plot.center, p.front, p.level);
				buildings++;
			}

			Paving(kit, pathBed, 2.5f);
			Paving(kit, spurBed, 1.75f);
			int props = Furnish(kit, spine);
			Mesh townMesh = kit.ToMesh("Pilot Town");
			_owned.Add(townMesh);
			_town.gameObject.AddComponent<MeshFilter>().sharedMesh = townMesh;
			_town.gameObject.AddComponent<MeshRenderer>().sharedMaterial = _structure;
			_town.gameObject.AddComponent<MeshCollider>().sharedMesh = townMesh;
			Physics.SyncTransforms();
			long townMs = timer.ElapsedMilliseconds - readMs - coarseMs - gradeMs - groundMs;

			// Numbers for review
			float min = float.MaxValue, max = float.MinValue, gradedMax = 0, seam = 0, seamCollider = 0;
			for (int k = 0; k < Ground.True.Length; k++)
			{
				min = Mathf.Min(min, Ground.True[k]);
				max = Mathf.Max(max, Ground.True[k]);
				gradedMax = Mathf.Max(gradedMax, Mathf.Abs(Ground.Graded[k] - Ground.True[k]));
			}

			// How far the true ground is from the coarse surfaces along the hole's edge (what the blend takes up)
			for (int i = 0; i < Ground.Nx; i++)
			{
				for (int j = 0; j < Ground.Ny; j++)
				{
					float x = Ground.X(i);
					float y = Ground.Y(j);
					if (!Ground.Hole.Contains(new Vector2(x, y)))
					{
						continue;
					}
					int k = Ground.Index(i, j);
					seam = Mathf.Max(seam, Mathf.Abs(Ground.True[k] - Ground.CoarseRender[k]));
					seamCollider = Mathf.Max(seamCollider, Mathf.Abs(Ground.CoarseCollider[k] - Ground.CoarseRender[k]));
				}
			}

			Report = $"Pilot town: side {(side > 0 ? "north" : "south")}, grid {Ground.Nx}x{Ground.Ny} at {Ground.Step} m, " +
			         $"true radius {min:F1}..{max:F1} (sea {sea:F1}), graded up to {gradedMax:F1} m from the true ground, " +
			         $"true vs near mesh up to {seam:F2} m and near vs collider up to {seamCollider:F2} m inside the hole, " +
			         $"coarse misses {Ground.Missed}; {buildings} buildings, {props} props, {_lamps.Count} lamp lights, " +
			         $"{townMesh.vertexCount} town vertices; read {readMs} ms, coarse {coarseMs} ms, grade {gradeMs} ms, " +
			         $"ground meshes {meshMs} ms, hole cut and collider bake {groundMs - meshMs} ms, town {townMs} ms";
			Debug.Log(Report);
			Built = true;
		}

		/// North (+1) or south (-1) of the base: the side with more of its patch above the sea, then the flatter
		private float PickSide(Vector3 radial, Vector3 east, float sea)
		{
			float best = 1f;
			float bestScore = float.MinValue;
			foreach (float side in new[] { 1f, -1f })
			{
				PatchGround probe = new PatchGround(new PatchFrame(radial, east * side, _body.radius),
					new Rect(-HalfLength, Near, 2 * HalfLength, Far - Near), 0, 1, 20);
				if (!probe.ReadTrue(_generator))
				{
					continue;
				}
				float dry = 0, mean = 0, spread = 0;
				foreach (float r in probe.True)
				{
					if (r > sea + 3)
					{
						dry++;
					}
					mean += r;
				}

				mean /= probe.True.Length;
				foreach (float r in probe.True)
				{
					spread += (r - mean) * (r - mean);
				}
				spread = Mathf.Sqrt(spread / probe.True.Length);
				float score = dry / probe.True.Length * 100 - spread;
				if (score > bestScore)
				{
					bestScore = score;
					best = side;
				}
			}

			return best;
		}

		// ------------------------------------------------------------------------------------------------------------
		// The plan, by hand

		private class Lot
		{
			public Rect plot;
			public Vector2 front;   // which way its front faces, on the map
			public Buildings.Building building;
			public float level;
		}

		private List<Lot> Plan()
		{
			float spine = Ground.Inner.center.y;
			float north = spine + 22;   // plot centres off the path
			float south = spine - 22;
			Lot Make(float x, float y, float plotLength, float plotDepth, bool facesPath, Buildings.Building b) => new()
			{
				plot = new Rect(x - plotLength / 2, y - plotDepth / 2, plotLength, plotDepth),
				front = new Vector2(0, facesPath ? (y > spine ? -1 : 1) : (y > spine ? 1 : -1)),
				building = b,
			};

			return new List<Lot>
			{
				Make(-62, north, 46, 20, true, new Buildings.Building
					{ form = Form.TerraceRow, purpose = Purpose.Homes, length = 37, depth = 10.6f, floors = 3, units = 5, seed = 1984428980 }),
				Make(2, north, 22, 20, true, new Buildings.Building
					{ form = Form.Villa, purpose = Purpose.Homes, length = 13.3f, depth = 10.9f, floors = 2, seed = 1450491903 }),
				Make(52, north, 22, 18, true, new Buildings.Building
					{ form = Form.Farmhouse, purpose = Purpose.Homes, length = 12, depth = 8, floors = 2, seed = 991889648 }),
				Make(-70, south, 18, 18, true, new Buildings.Building
					{ form = Form.Pavilion, purpose = Purpose.None, length = 10, depth = 10, floors = 1, seed = 548127812 }),
				Make(-36, south, 16, 16, true, new Buildings.Building
					{ form = Form.Fountain, purpose = Purpose.None, length = 9, depth = 9, floors = 1, seed = 971903808 }),
				Make(44, south, 24, 20, true, new Buildings.Building
					{ form = Form.Villa, purpose = Purpose.Homes, length = 14, depth = 11.5f, floors = 2, seed = 20260929 }),
			};
		}

		/// Lamps along the path (with real lights), benches by the fountain and the pavilion
		private int Furnish(MeshKit kit, float spine)
		{
			int count = 0;
			int n = 0;
			for (float x = -100f; x <= 100.01f; x += 25)
			{
				float y = spine + (n++ % 2 == 0 ? 4 : -4);
				float h = Ground.Height(x, y);
				MeshKit one = new MeshKit(GroundSpace.Ring);
				new TownGrammar(one).Build(new Props.Prop { kind = Props.Kind.Lamp, seed = 17 + n });
				Place(one, kit, new Vector2(x, y), new Vector2(0, y > spine ? -1 : 1), h);
				Lamp(new Vector2(x, y), h + 4.2f);
				count++;
			}

			foreach ((float x, float dy) in new[] { (-44f, -3.8f), (-28f, -3.8f), (-78f, -3.8f), (-62f, -3.8f), (10f, 3.8f) })
			{
				float y = spine + dy;
				MeshKit one = new MeshKit(GroundSpace.Ring);
				new TownGrammar(one).Build(new Props.Prop { kind = Props.Kind.Bench, seed = 101 + count });
				Place(one, kit, new Vector2(x, y), new Vector2(0, dy > 0 ? -1 : 1), Ground.Height(x, y));
				count++;
			}

			return count;
		}

		// ------------------------------------------------------------------------------------------------------------
		// From the grammar's ring frame to the planet

		/// Carry a thing the grammar built at the ring's s = 0, a = 0, h = 0 (yaw 0) to a map point on the planet,
		/// standing on the radial at a radius, its front towards a map direction, into the town's mesh
		private void Place(MeshKit from, MeshKit into, Vector2 at, Vector2 front, float radius)
		{
			Vector3 ringOrigin = GroundSpace.Ring.ToLocal(0, 0, 0);
			Vector3 rx = GroundSpace.Ring.Along(0);
			Vector3 ry = Vector3.up;
			Vector3 rz = GroundSpace.Ring.Up(0);
			float handed = Mathf.Sign(Vector3.Dot(Vector3.Cross(rx, ry), rz));

			Vector3 z = Frame.Direction(at.x, at.y);
			Vector3 y = Vector3.ProjectOnPlane(Frame.East * front.x + Frame.North * front.y, z).normalized;
			Vector3 x = Vector3.Cross(y, z) * handed;
			Vector3 origin = z * radius;
			Quaternion toTown = Quaternion.Inverse(_town.localRotation);
			Vector3 townOrigin = _town.localPosition;
			int start = into.Vertices.Count;
			for (int k = 0; k < from.Vertices.Count; k++)
			{
				Vector3 d = from.Vertices[k] - ringOrigin;
				Vector3 planet = origin + x * Vector3.Dot(d, rx) + y * Vector3.Dot(d, ry) + z * Vector3.Dot(d, rz);
				into.Vertices.Add(toTown * (planet - townOrigin));
				into.Colours.Add(from.Colours[k]);
				into.Uvs.Add(from.Uvs[k]);
			}

			foreach (int t in from.Triangles)
			{
				into.Triangles.Add(start + t);
			}
		}

		/// A paved strip along a path's bed (map x, y and radius), its top a little over the graded ground
		private void Paving(MeshKit kit, List<Vector3> bed, float halfWidth)
		{
			Quaternion toTown = Quaternion.Inverse(_town.localRotation);
			Vector3 townOrigin = _town.localPosition;
			Vector3 Town(Vector2 p, float radius) => toTown * (Frame.Point(p.x, p.y, radius) - townOrigin);
			Color colour = new Color(0.80f, 0.78f, 0.72f);
			for (int k = 0; k < bed.Count - 1; k++)
			{
				Vector2 a = bed[k];
				Vector2 b = bed[k + 1];
				Vector2 along = (b - a).normalized;
				Vector2 side = new Vector2(-along.y, along.x) * halfWidth;
				Vector3 up = toTown * Frame.Direction(a.x, a.y);
				float Top(Vector2 p) => Ground.Height(p.x, p.y) + 0.08f;
				Vector2 a0 = a - side, a1 = a + side, b0 = b - side, b1 = b + side;
				kit.Quad(Town(a0, Top(a0)), Town(a1, Top(a1)), Town(b1, Top(b1)), Town(b0, Top(b0)), up, colour);
				// Its two edges, down into the ground
				foreach ((Vector2 p, Vector2 q, float s) in new[] { (a0, b0, -1f), (a1, b1, 1f) })
				{
					Vector3 outward = toTown * (Frame.East * side.x * s + Frame.North * side.y * s);
					kit.Quad(Town(p, Top(p)), Town(q, Top(q)), Town(q, Top(q) - 0.3f), Town(p, Top(p) - 0.3f), outward, colour);
				}
			}
		}

		/// A real light under a lamp's head, on at night
		private void Lamp(Vector2 at, float radius)
		{
			GameObject go = new GameObject("Lamp Light") { layer = _body.gameObject.layer };
			go.transform.SetParent(_town, false);
			go.transform.localPosition = Quaternion.Inverse(_town.localRotation) * (Frame.Point(at.x, at.y, radius) - _town.localPosition);
			Light light = go.AddComponent<Light>();
			light.type = LightType.Point;
			light.range = 16;
			light.intensity = 1.6f;
			light.color = new Color(1f, 0.86f, 0.66f);
			light.shadows = LightShadows.None;
			light.enabled = false;
			_lamps.Add(light);
		}

		private void LateUpdate()
		{
			if (!Built || !_town)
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

			Vector3 centre = _body.transform.position;
			Vector3 toSun = _sun ? (_sun.position - centre).normalized : Vector3.zero;
			_structure.SetVector(PlanetCentreId, centre);
			_structure.SetVector(ToSunId, toSun);
			Vector3 up = (_town.position - centre).normalized;
			bool night = _sun && Vector3.Dot(up, toSun) < 0.05f;
			foreach (Light lamp in _lamps)
			{
				lamp.enabled = night;
			}
		}

		private void OnDestroy()
		{
			if (_hole != null)
			{
				TerrainHoles.Remove(_body, _hole);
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
