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

	public static int Total => Spots.Length;

	/// A cat was rescued by this player (multiplayer passes it on: CrewWorld)
	public static event System.Action<string> CatRescued;

	/// The ids of every cat rescued
	public static IEnumerable<string> RescuedIds => _rescued;

	/// A cat rescued by another player: gone from where it hid, asleep in the ship (nothing is sent back)
	public static void RescueFromNetwork(string id)
	{
		if (_rescued.Contains(id) || Spots.All(s => s.id != id)) return;
		var rescue = FindFirstObjectByType<CatRescue>();
		if (rescue && rescue._wild.TryGetValue(id, out var cat) && cat)
		{
			rescue.Rescue(id, cat, false);
			return;
		}

		_rescued.Add(id);
		PlayerPrefs.SetString(SaveKey, string.Join(",", _rescued));
		PlayerPrefs.Save();
		if (rescue) rescue.PutToBed(id);
	}
	public static int Rescued => _rescued.Count;
	/// The last cat rescued, and when (for the HUD)
	public static string LastRescue { get; private set; }
	public static float LastRescueTime { get; private set; } = -100;

	private static readonly HashSet<string> _rescued = new();
	private readonly Dictionary<string, Transform> _wild = new();
	private readonly List<Transform> _sleeping = new();
	private Transform[] _beds;
	private GameObject _prefab;
	private PlayerController _player;
	private Ship _ship;

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
	private static void Install()
	{
		if (FindFirstObjectByType<Ship>() && !FindFirstObjectByType<CatRescue>()) new GameObject("Cat Rescue").AddComponent<CatRescue>();
	}

	private IEnumerator Start()
	{
		_prefab = Resources.Load<GameObject>("Cat");
		if (!_prefab) yield break;
		_rescued.Clear();
		foreach (var id in PlayerPrefs.GetString(SaveKey, "").Split(',').Where(id => id.Length > 0)) _rescued.Add(id);

		// Let the planets build their terrain and the town its meshes, so there is something to stand on
		yield return new WaitForSeconds(2);
		_player = FindFirstObjectByType<PlayerController>(FindObjectsInactive.Include);
		_ship = FindFirstObjectByType<Ship>();

		foreach (var spot in Spots.Where(spot => !_rescued.Contains(spot.id)))
		{
			var cat = PlaceWild(spot);
			if (cat) _wild[spot.id] = cat;
			else Debug.LogWarning($"Cat Rescue: nowhere to stand at {spot.hint}");
		}

		foreach (var spot in Spots.Where(spot => _rescued.Contains(spot.id))) PutToBed(spot.id);
	}

	private Transform PlaceWild(Spot spot)
	{
		var body = FindObjectsByType<CelestialBody>(FindObjectsSortMode.None).FirstOrDefault(b => b.bodyName == spot.body);
		if (!body) return null;

		Vector3 above, down, up;
		var habitat = body.GetComponent<SpinHabitat>();
		if (spot.byShip && _ship)
		{
			// A few metres off the ship's right side, looking down onto whatever it stands on
			var s = _ship.transform;
			up = s.up;
			down = -up;
			above = s.position + s.right * 7 + up * 10;
			var ground = Physics.RaycastAll(above, down, 60).Where(h => !h.collider.isTrigger && !h.collider.transform.IsChildOf(s)).OrderBy(h => h.distance).FirstOrDefault();
			var standOn = ground.collider ? ground.collider.GetComponentInParent<CelestialBody>() : null;
			if (standOn) body = standOn;
		}
		else if (habitat)
		{
			var t = habitat.transform;
			above = t.TransformPoint(FairWeather.RingSpace.ToLocal(spot.s, spot.a, 150));
			up = t.TransformDirection(FairWeather.RingSpace.Up(spot.s));
			down = -up;
		}
		else
		{
			// On a planet with an ocean (which is drawn, not solid), look round the spot for dry land
			var t = body.transform;
			var generator = body.GetComponentInChildren<CelestialBodyGenerator>();
			var sea = generator && generator.body && generator.body.shading && generator.body.shading.hasOcean ? generator.GetOceanRadius() : 0;
			var rng = new System.Random(spot.id.GetHashCode());
			for (var attempt = 0; ; attempt++)
			{
				var lat = spot.lat + (attempt == 0 ? 0 : (float)(rng.NextDouble() * 2 - 1) * 25);
				var lon = spot.lon + (attempt == 0 ? 0 : (float)(rng.NextDouble() * 2 - 1) * 40);
				var local = Quaternion.Euler(0, -lon, 0) * Quaternion.Euler(-lat, 0, 0) * Vector3.forward;
				up = t.TransformDirection(local).normalized;
				above = t.position + up * body.radius * 1.6f;
				down = -up;
				if (sea <= 0 || attempt >= 40) break;
				if (Physics.Raycast(above, down, out var probe, body.radius * 1.6f) && (probe.point - t.position).magnitude > sea + 0.5f) break;
			}
		}

		// The first surface looking down from above, ignoring the astronaut, the ship and anything loose
		var hits = Physics.RaycastAll(above, down, body.radius * 1.6f + 400).OrderBy(h => h.distance);
		foreach (var hit in hits)
		{
			if (hit.collider.isTrigger || hit.rigidbody && hit.rigidbody != body.GetComponent<Rigidbody>()) continue;
			var cat = Instantiate(_prefab, hit.point, Quaternion.LookRotation(Vector3.ProjectOnPlane(Random.onUnitSphere, up), up), body.transform);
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
		if (!_ship) return;
		_beds ??= _ship.GetComponentsInChildren<Transform>(true).Where(t => t.name.StartsWith("Bed_")).OrderBy(t => t.name).ToArray();
		GameObject cat;
		if (_beds.Length > 0)
		{
			if (_sleeping.Count >= _beds.Length) return;
			var bed = _beds[_sleeping.Count];
			cat = Instantiate(_prefab, bed);
			cat.transform.localPosition = Vector3.zero;
			// The model's empties keep Blender's axes (Z up, -Y the way they face), so the cat is turned to match
			cat.transform.localRotation = Quaternion.LookRotation(Vector3.down, Vector3.forward) * Quaternion.Euler(0, Random.Range(-15f, 15f), 0);
			cat.transform.localScale = Vector3.one * Scale / Mathf.Max(0.001f, bed.lossyScale.x / _ship.transform.lossyScale.x);
		}
		else
		{
			if (_sleeping.Count >= Beds.Length) return;
			var (position, yaw) = Beds[_sleeping.Count];
			cat = Instantiate(_prefab, _ship.transform);
			cat.transform.localPosition = position;
			cat.transform.localRotation = Quaternion.Euler(0, yaw + Random.Range(-15f, 15f), 0);
			cat.transform.localScale = Vector3.one * Scale;
		}

		cat.name = "Sleeping Cat";
		var animator = cat.GetComponentInChildren<Animator>();
		if (animator) animator.Play("Sleep", 0, Random.value);
		cat.AddComponent<CatVoice>().asleep = true;
		CatCoat.Apply(cat, id);
		_sleeping.Add(cat.transform);
	}

	private void Update()
	{
		var aimed = AimedCat();
		if (aimed.cat && !_prompting) GameUI.DisplayInteractionInfo("Click to pick up the cat");
		if (!aimed.cat && _prompting) GameUI.CancelInteractionDisplay();
		_prompting = aimed.cat;
		if (!aimed.cat || !Input.GetMouseButtonDown(0)) return;
		GameUI.CancelInteractionDisplay();
		_prompting = false;
		Rescue(aimed.id, aimed.cat);
	}

	/// The wild cat within reach nearest the middle of the view, if one is close enough to it
	private (string id, Transform cat) AimedCat()
	{
		if (!_player || !_player.gameObject.activeInHierarchy || _wild.Count == 0 || !_player.Camera) return (null, null);
		var eye = _player.Camera.transform;
		(string id, Transform cat) best = (null, null);
		var bestAngle = AimAngle;
		foreach (var (id, cat) in _wild)
		{
			if (!cat) continue;
			var to = cat.position - eye.position;
			if (to.sqrMagnitude > RescueDistance * RescueDistance) continue;
			var angle = Vector3.Angle(eye.forward, to);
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
		if (here) CatRescued?.Invoke(id);
	}

	/// For testing: forget every rescue (the cats go back to their hiding places on the next run)
	public static void ForgetRescues()
	{
		PlayerPrefs.DeleteKey(SaveKey);
		_rescued.Clear();
	}
}
