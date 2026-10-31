using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// Cats to rescue: a dozen cats hidden round the solar system (on Fair Weather's roofs and gardens, on Humble Abode,
/// on the moons), awake and looking about. Walk up to one and it's rescued: it moves into the ship and sleeps there,
/// curled up in its own spot along the cabin's walls, so the ship fills with sleeping cats as they're found. Which
/// cats are rescued is remembered between sessions. The cats are only seen, never touched (no colliders), so they
/// change nothing about walking or flying. They're heard, though (CatVoice): the wild ones meow now and then, and the
/// sleeping ones purr. Model: byzmod3d's cat, from the Low Poly Animal Pack (WIP)
/// (CC0, https://opengameart.org/content/low-poly-animal-pack-wip), animated on the mesh2motion fox rig (CC0).
public class CatRescue : MonoBehaviour
{
	/// Where a cat hides: on a body, at a latitude and longitude (degrees, about the body's own axis), or for Fair
	/// Weather at a place on the ring (s along the ring in metres, a across it). The cat stands on whatever is found
	/// there looking down from above: a roof, a canopy, the ground.
	private struct Spot
	{
		public string id;
		public string body;
		public float lat, lon;      // planets and moons
		public float s, a;          // Fair Weather
		public string hint;         // for the log
		public bool byShip;         // beside the ship, wherever it is when the game starts (the first, easy cat)
	}

	private static readonly Spot[] Spots =
	{
		// The first cat waits beside the ship, so the first one is easy to find
		new() { id = "by-the-ship", body = "Fair Weather", byShip = true, hint = "beside the ship" },
		// Fair Weather: the town round the spawn, a lake, the orchards and the mountain
		new() { id = "fw-linford-roof", body = "Fair Weather", s = 4600, a = 100, hint = "a rooftop in Linford" },
		new() { id = "fw-station-canopy", body = "Fair Weather", s = 4735, a = -60, hint = "Linford's station square" },
		new() { id = "fw-lake", body = "Fair Weather", s = 2750, a = -150, hint = "a lakeshore near Valemouth" },
		new() { id = "fw-orchard", body = "Fair Weather", s = 6400, a = 120, hint = "an orchard between the towns" },
		new() { id = "fw-summit", body = "Fair Weather", s = 5300, a = 170, hint = "high on the mountain" },
		// Humble Abode and its moon
		new() { id = "ha-meadow", body = "Humble Abode", lat = 20, lon = 40, hint = "a meadow on Humble Abode" },
		new() { id = "ha-north", body = "Humble Abode", lat = 71, lon = 200, hint = "the ice of Humble Abode's north" },
		new() { id = "cc-crater", body = "Constant Companion", lat = -10, lon = 90, hint = "a crater on Constant Companion" },
		// Further out
		new() { id = "icey", body = "Icey Twin", lat = 35, lon = 10, hint = "Icey Twin" },
		new() { id = "watchful", body = "Watchful Eye", lat = 0, lon = 180, hint = "Watchful Eye" },
		new() { id = "pillow", body = "Pillow", lat = -30, lon = 60, hint = "Pillow, by the Sleeping Giant" },
		new() { id = "nightcap", body = "Nightcap", lat = 50, lon = 300, hint = "Nightcap, by the Sleeping Giant" },
	};

	/// Where rescued cats sleep in the ship, in its own space: along both walls of the cabin (the floor is at y = 2,
	/// from the hatch at z = 0 to the steps up to the cockpit at z = 6.5), out of the way down the middle
	private static readonly (Vector3 position, float yaw)[] Beds =
	{
		(new Vector3(-1.35f, 2.0f, 5.6f), 5), (new Vector3(1.35f, 2.0f, 5.4f), 170),
		(new Vector3(-1.35f, 2.0f, 4.4f), 185), (new Vector3(1.35f, 2.0f, 4.1f), -10),
		(new Vector3(-1.35f, 2.0f, 3.1f), 10), (new Vector3(1.35f, 2.0f, 2.9f), 190),
		(new Vector3(-1.35f, 2.0f, 1.9f), 175), (new Vector3(1.35f, 2.0f, 1.7f), 0),
		(new Vector3(-1.35f, 2.0f, 0.8f), -5), (new Vector3(1.35f, 2.0f, 0.6f), 180),
		(new Vector3(-0.6f, 2.0f, 6.0f), 80), (new Vector3(0.6f, 2.0f, 6.0f), -100),
	};

	private const string SaveKey = "CatsRescued";
	// A cat is picked up by looking at it and clicking, from within arm's reach (walking up to it used to be enough)
	private const float RescueDistance = 3.5f;
	private const float AimAngle = 12f;
	private bool _prompting;
	/// The new model is about 2 units from nose to tail; a cat is about half a metre
	private const float Scale = 0.24f;
	/// The model's beds lie 0.12 under the cat shelves' tops in the ship graph's numbers (beds at 5.75, the shelf's top
	/// at 5.87: ShipGraph.CatShelf), so the cats lay half buried and showed only slivers through the netting: lifted
	/// onto the shelf, with a centimetre to spare (Majeric, 2026-10-03), at the ship's scale (half: they floated 7 cm
	/// over the shelves, 2026-10-06)
	private const float BedLift = 0.12f * Heliopause.GeometryNodes.ShipGraph.ShipScale + 0.01f;
	/// The telescope's ear: a share of the zoomed view's half-width either side of the aim, and how much further the aim
	/// must swing from every cat before it can hear one again
	private const float ScopeCone = 0.35f, ScopeRearm = 3f;
	/// How far in front of a cat the debug visit puts the astronaut (m)
	private const float VisitDistance = 1.5f;
	/// Within this of the astronaut (m), hidden cats are put back on the ground as it changes
	private const float RegroundReach = 300;
	private float _nextReground;
	private bool _scopeArmed = true;
	private Hud _hud;

	public static int Total => Spots.Length;

	/// A cat was rescued by this player (multiplayer passes it on: CrewWorld)
	public static event System.Action<string> CatRescued;

	/// The ids of every cat rescued
	public static IEnumerable<string> RescuedIds => _rescued;

	/// A cat rescued by another player: gone from where it hid, asleep in the ship (nothing is sent back)
	public static void RescueFromNetwork(string id)
	{
		if (_rescued.Contains(id) || Spots.All(s => s.id != id))
		{
			return;
		}
		CatRescue rescue = FindFirstObjectByType<CatRescue>();
		if (rescue && rescue._wild.TryGetValue(id, out Transform cat) && cat)
		{
			rescue.Rescue(id, cat, false);
			return;
		}

		_rescued.Add(id);
		PlayerPrefs.SetString(SaveKey, string.Join(",", _rescued));
		PlayerPrefs.Save();
		if (rescue)
		{
			rescue.PutToBed(id);
		}
	}
	public static int Rescued => _rescued.Count;
	/// The last cat rescued, and when (for the HUD)
	public static string LastRescue { get; private set; }
	public static float LastRescueTime { get; private set; } = -100;

	private static readonly HashSet<string> _rescued = new();
	/// Room for every hit a ray down through a whole planet could meet, reused so the searches don't allocate
	private static readonly RaycastHit[] Hits = new RaycastHit[1024];
	private readonly Dictionary<string, Transform> _wild = new();
	private readonly List<Transform> _sleeping = new();
	// Which cats are asleep in the ship (so the debug "all aboard" doesn't put one to bed twice)
	private readonly HashSet<string> _bedded = new();
	private Transform[] _beds;
	private GameObject _prefab;
	private PlayerController _player;
	private Ship _ship;

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
	private static void Install()
	{
		if (Ship.Main && !FindFirstObjectByType<CatRescue>())
		{
			new GameObject("Cat Rescue").AddComponent<CatRescue>();
		}
	}

	private IEnumerator Start()
	{
		_prefab = Resources.Load<GameObject>("Cat");
		if (!_prefab)
		{
			yield break;
		}
		_rescued.Clear();
		foreach (string id in PlayerPrefs.GetString(SaveKey, "").Split(',').Where(id => id.Length > 0))
		{
			_rescued.Add(id);
		}

		// Let the planets build their terrain and the town its meshes, so there is something to stand on
		yield return new WaitForSeconds(2);
		_player = GameWorld.CurrentOrScene.Player;
		_ship = Ship.Main;

		foreach (Spot spot in Spots.Where(spot => !_rescued.Contains(spot.id)))
		{
			Transform cat = PlaceWild(spot);
			if (cat)
			{
				_wild[spot.id] = cat;
			}
			else
			{
				Debug.LogWarning($"Cat Rescue: nowhere to stand at {spot.hint}");
			}
		}

		foreach (Spot spot in Spots.Where(spot => _rescued.Contains(spot.id)))
		{
			PutToBed(spot.id);
		}
	}

	private Transform PlaceWild(Spot spot)
	{
		CelestialBody body = GameWorld.CurrentOrScene.Bodies.FirstOrDefault(b => b.bodyName == spot.body);
		if (!body)
		{
			return null;
		}

		Vector3 above, down, up;
		SpinHabitat habitat = body.GetComponent<SpinHabitat>();
		if (spot.byShip && _ship)
		{
			// A few metres off the ship's right side, looking down onto whatever it stands on
			Transform s = _ship.transform;
			up = s.up;
			down = -up;
			above = s.position + s.right * 7 + up * 10;
			RaycastHit ground = Hits.Take(Physics.RaycastNonAlloc(above, down, Hits, 60)).Where(h => !h.collider.isTrigger && !h.collider.transform.IsChildOf(s)).OrderBy(h => h.distance).FirstOrDefault();
			CelestialBody standOn = ground.collider ? ground.collider.GetComponentInParent<CelestialBody>() : null;
			if (standOn)
			{
				body = standOn;
			}
		}
		else if (habitat)
		{
			Transform t = habitat.transform;
			above = t.TransformPoint(FairWeather.GroundSpace.Ring.ToLocal(spot.s, spot.a, 150));
			up = t.TransformDirection(FairWeather.GroundSpace.Ring.Up(spot.s));
			down = -up;
		}
		else
		{
			// On a planet with an ocean (which is drawn, not solid), look round the spot for dry land
			Transform t = body.transform;
			CelestialBodyGenerator generator = body.GetComponentInChildren<CelestialBodyGenerator>();
			float sea = generator && generator.body && generator.body.shading && generator.body.shading.hasOcean ? generator.GetOceanRadius() : 0;
			System.Random rng = new System.Random(spot.id.GetHashCode());
			for (int attempt = 0; ; attempt++)
			{
				float lat = spot.lat + (attempt == 0 ? 0 : (float)(rng.NextDouble() * 2 - 1) * 25);
				float lon = spot.lon + (attempt == 0 ? 0 : (float)(rng.NextDouble() * 2 - 1) * 40);
				Vector3 local = Quaternion.Euler(0, -lon, 0) * Quaternion.Euler(-lat, 0, 0) * Vector3.forward;
				up = t.TransformDirection(local).normalized;
				above = t.position + up * body.radius * 1.6f;
				down = -up;
				if (sea <= 0 || attempt >= 40)
				{
					break;
				}
				if (Physics.Raycast(above, down, out RaycastHit probe, body.radius * 1.6f) && (probe.point - t.position).magnitude > sea + 0.5f)
				{
					break;
				}
			}
		}

		// The first surface looking down from above, ignoring the astronaut, the ship and anything loose
		IOrderedEnumerable<RaycastHit> hits = Hits.Take(Physics.RaycastNonAlloc(above, down, Hits, body.radius * 1.6f + 400)).OrderBy(h => h.distance);
		foreach (RaycastHit hit in hits)
		{
			if (hit.collider.isTrigger || hit.rigidbody && hit.rigidbody != body.GetComponent<Rigidbody>())
			{
				continue;
			}
			GameObject cat = Instantiate(_prefab, hit.point, Quaternion.LookRotation(Vector3.ProjectOnPlane(Random.onUnitSphere, up), up), body.transform);
			cat.name = "Cat (" + spot.hint + ")";
			cat.transform.localScale = Vector3.one * Scale / body.transform.lossyScale.x;
			cat.AddComponent<CatVoice>();
			CatCoat.Apply(cat, spot.id);
			return cat.transform;
		}

		return null;
	}

	/// A rescued cat curls up in the next free spot in the ship: a Bed_ empty from the model (the cat shelves), or
	/// failing those the old ship's spots along the walls
	private void PutToBed(string id)
	{
		if (!_ship || !_bedded.Add(id))
		{
			return;
		}
		_beds ??= _ship.GetComponentsInChildren<Transform>(true).Where(t => t.name.StartsWith("Bed_")).OrderBy(t => t.name).ToArray();
		GameObject cat;
		if (_beds.Length > 0)
		{
			// Twelve beds in the model for thirteen cats: the last one gets a bed of its own on the port shelf
			if (_sleeping.Count == _beds.Length && _beds.Length >= 2 && Total > _beds.Length)
			{
				_beds = _beds.Append(ExtraBed(_beds[0], _beds[1])).ToArray();
			}
			if (_sleeping.Count >= _beds.Length)
			{
				return;
			}
			Transform bed = _beds[_sleeping.Count];
			cat = Instantiate(_prefab, bed);
			PoseOnBed(cat.transform, bed, _ship.transform, Random.Range(-15f, 15f));
		}
		else
		{
			if (_sleeping.Count >= Beds.Length)
			{
				return;
			}
			(Vector3 position, float yaw) = Beds[_sleeping.Count];
			cat = Instantiate(_prefab, _ship.transform);
			cat.transform.localPosition = position;
			cat.transform.localRotation = Quaternion.Euler(0, yaw + Random.Range(-15f, 15f), 0);
			cat.transform.localScale = Vector3.one * Scale;
		}

		cat.name = "Sleeping Cat";
		Animator animator = cat.GetComponentInChildren<Animator>();
		if (animator)
		{
			animator.Play("Sleep", 0, Random.value);
		}
		cat.AddComponent<CatVoice>().asleep = true;
		CatCoat.Apply(cat, id);
		_sleeping.Add(cat.transform);
	}

	/// How far (m) a cat lies from its bed's middle toward the cabin's aisle. The shelves are above head height, so a
	/// cat deep on its shelf is hidden behind the slab; at the netting's edge it shows over it. A field, so the audit can
	/// try values
	public static float AisleShift = 0.06f;

	/// Lays a cat on a bed of the model, lifted onto the shelf. The model's empties keep Blender's axes (Z up, -Y the
	/// way they face), so the cat is turned to match; the audit (CatBedAudit) poses its cats the same way
	public static void PoseOnBed(Transform cat, Transform bed, Transform ship, float yaw)
	{
		float side = Mathf.Sign(ship.InverseTransformPoint(bed.position).x);
		cat.position = bed.position + ship.up * BedLift - ship.right * side * AisleShift;
		cat.localRotation = Quaternion.LookRotation(Vector3.down, Vector3.forward) * Quaternion.Euler(0, yaw, 0);
		cat.localScale = Vector3.one * Scale / Mathf.Max(0.001f, bed.lossyScale.x / ship.lossyScale.x);
	}

	/// A bed between two of the model's (Bed_00 and Bed_01 are 1.4 m apart on the port shelf: room for a cat between),
	/// facing the way the second does
	public static Transform ExtraBed(Transform a, Transform b)
	{
		Transform bed = new GameObject("Bed_12 (between Bed_00 and Bed_01)").transform;
		bed.SetParent(a.parent, false);
		bed.localPosition = (a.localPosition + b.localPosition) / 2;
		bed.localRotation = b.localRotation;
		bed.localScale = a.localScale;
		return bed;
	}

	/// The telescope hears hidden cats (Majeric, 2026-10-03): aimed within a narrow cone of one, a meow; one meow however
	/// many are in it; to hear another, swing well clear of every cat and back. Only direction counts, so nearer a
	/// planet a cat's direction moves and the search goes on. Heard only by the one at the telescope
	private void ListenThroughTelescope()
	{
		if (!_hud)
		{
			_hud = FindFirstObjectByType<Hud>();
		}
		Camera cam = Camera.main;
		if (!_hud || !_hud.TelescopeRaised || !cam || _wild.Count == 0)
		{
			_scopeArmed = true;
			return;
		}

		float cone = cam.fieldOfView * 0.5f * ScopeCone;
		float nearest = float.MaxValue;
		foreach (Transform cat in _wild.Values)
		{
			if (cat)
			{
				nearest = Mathf.Min(nearest, Vector3.Angle(cam.transform.forward, cat.position - cam.transform.position));
			}
		}

		if (_scopeArmed && nearest < cone)
		{
			_scopeArmed = false;
			CatVoice.HeardThroughTelescope();
		}
		else if (!_scopeArmed && nearest > cone * ScopeRearm)
		{
			_scopeArmed = true;
		}
	}

	/// A debug tool (Majeric, 2026-10-03, to check every cat can be seen): with the debug tools on, Shift+C puts the
	/// astronaut in front of the nearest hidden cat, facing it, moving with the ground there; again, the next nearest
	private void DebugVisitNearestCat()
	{
		if (!DebugTools.Enabled || !Input.GetKeyDown(KeyCode.C) || !(Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift)))
		{
			return;
		}
		if (!_player || !_player.gameObject.activeInHierarchy)
		{
			GameUI.DisplayInteractionInfo("Stand up first (Shift+C: to the nearest cat)");
			return;
		}

		Vector3 from = _player.Rigidbody.position;
		List<KeyValuePair<string, Transform>> cats = _wild.Where(c => c.Value).OrderBy(c => (c.Value.position - from).sqrMagnitude).ToList();
		// Already beside the nearest: the next one
		KeyValuePair<string, Transform> visit = cats.FirstOrDefault(c => (c.Value.position - from).magnitude > VisitDistance * 2);
		if (!visit.Value)
		{
			GameUI.DisplayInteractionInfo(cats.Count == 0 ? "No hidden cats left" : "No other hidden cat");
			return;
		}

		Transform cat = visit.Value;
		Vector3 up = cat.up;
		Vector3 at = cat.position + Vector3.ProjectOnPlane(cat.forward, up).normalized * VisitDistance + up * 1.2f;
		SpinHabitat habitat = SpinHabitat.Containing(at, out _, out _);
		Vector3 ground = habitat ? habitat.VelocityAt(at) : Ship.NearestSurface(at, out _) is { } body ? body.VelocityAt(at) : Vector3.zero;
		Quaternion facing = Quaternion.LookRotation(Vector3.ProjectOnPlane(cat.position - at, up), up);
		_player.transform.SetPositionAndRotation(at, facing);
		_player.Rigidbody.position = at;
		_player.Rigidbody.rotation = facing;
		_player.SetVelocity(ground);
		Physics.SyncTransforms();
		GameUI.DisplayInteractionInfo($"Cat: {Spots.First(s => s.id == visit.Key).hint}");
	}

	/// The ground under a hidden cat can change after it was placed: Fair Weather's distant chunks are coarse until the
	/// camera comes near (a cat placed at load lay 2.9 m under the orchard's ground: Majeric, 2026-10-03), and Humble
	/// Abode's patches stream in. So near the astronaut each cat looks down again every second and stands on what's
	/// there now: the first surface from above, as when it was placed (a roof stays a roof)
	private void RegroundNearbyCats()
	{
		if (Time.time < _nextReground || !_player)
		{
			return;
		}
		_nextReground = Time.time + 1;
		Vector3 from = _player.transform.position;
		foreach (Transform cat in _wild.Values)
		{
			if (!cat || !cat.parent || (cat.position - from).sqrMagnitude > RegroundReach * RegroundReach)
			{
				continue;
			}
			// In the body's physics pose, where its colliders are: the drawn ring is interpolated between physics steps,
			// metres from its colliders at the floor's speed, and a cat put on the physics ground in drawn space jumped
			// about every second (Majeric, 2026-10-03: "cat is teleporting")
			Transform parent = cat.parent;
			Rigidbody body = parent.GetComponent<Rigidbody>();
			float scale = parent.lossyScale.x;
			Quaternion pose = body ? body.rotation : parent.rotation;
			Vector3 origin = body ? body.position : parent.position;
			Vector3 at = origin + pose * (cat.localPosition * scale);
			Vector3 up = pose * (cat.localRotation * Vector3.up);
			foreach (RaycastHit hit in Hits.Take(Physics.RaycastNonAlloc(at + up * 60, -up, Hits, 120, ~0, QueryTriggerInteraction.Ignore)).OrderBy(h => h.distance))
			{
				// Not the astronaut, the ship or anything loose
				if (hit.rigidbody && hit.rigidbody != body)
				{
					continue;
				}
				Vector3 local = Quaternion.Inverse(pose) * (hit.point - origin) / scale;
				if ((local - cat.localPosition).sqrMagnitude * scale * scale > 0.0004f)
				{
					cat.localPosition = local;
				}
				break;
			}
		}
	}

	private void Update()
	{
		RegroundNearbyCats();
		DebugVisitNearestCat();
		ListenThroughTelescope();
		(string id, Transform cat) aimed = AimedCat();
		if (aimed.cat && !_prompting)
		{
			GameUI.DisplayInteractionInfo("Click to pick up the cat");
		}
		if (!aimed.cat && _prompting)
		{
			GameUI.CancelInteractionDisplay();
		}
		_prompting = aimed.cat;
		if (!aimed.cat || !Input.GetMouseButtonDown(0))
		{
			return;
		}
		GameUI.CancelInteractionDisplay();
		_prompting = false;
		Rescue(aimed.id, aimed.cat);
	}

	/// The wild cat within reach nearest the middle of the view, if one is close enough to it
	private (string id, Transform cat) AimedCat()
	{
		if (!_player || !_player.gameObject.activeInHierarchy || _wild.Count == 0 || !_player.Camera)
		{
			return (null, null);
		}
		Transform eye = _player.Camera.transform;
		(string id, Transform cat) best = (null, null);
		float bestAngle = AimAngle;
		foreach ((string id, Transform cat) in _wild)
		{
			if (!cat)
			{
				continue;
			}
			Vector3 to = cat.position - eye.position;
			if (to.sqrMagnitude > RescueDistance * RescueDistance)
			{
				continue;
			}
			float angle = Vector3.Angle(eye.forward, to);
			if (angle < bestAngle)
			{
				bestAngle = angle;
				best = (id, cat);
			}
		}

		return best;
	}

	private void Rescue(string id, Transform cat, bool here = true)
	{
		_wild.Remove(id);
		CatVoice.Rescued(cat);
		Destroy(cat.gameObject);
		_rescued.Add(id);
		PlayerPrefs.SetString(SaveKey, string.Join(",", _rescued));
		PlayerPrefs.Save();
		LastRescue = Spots.First(s => s.id == id).hint;
		LastRescueTime = Time.time;
		PutToBed(id);
		if (here)
		{
			CatRescued?.Invoke(id);
		}
	}

	/// For debugging (Majeric, 2026-10-03): every cat asleep in the ship at once, to check where each one lies. They
	/// aren't counted rescued (nothing is saved); the wild ones stay where they hide
	public static int DebugAllAboard()
	{
		CatRescue rescue = FindFirstObjectByType<CatRescue>();
		if (!rescue || !rescue._prefab)
		{
			return 0;
		}
		foreach (Spot spot in Spots)
		{
			rescue.PutToBed(spot.id);
		}
		return rescue._sleeping.Count;
	}

	/// For testing: forget every rescue (the cats go back to their hiding places on the next run)
	public static void ForgetRescues()
	{
		PlayerPrefs.DeleteKey(SaveKey);
		_rescued.Clear();
	}
}
