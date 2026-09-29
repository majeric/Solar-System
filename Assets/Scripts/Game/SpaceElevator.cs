using System.Collections.Generic;
using UnityEngine;

/// A space elevator on Humble Abode's equator: a ribbon from a base station on the ground up past geostationary height
/// to a counterweight, with a dock just below geostationary height where the ship can land. The whole thing turns
/// with the planet (it's part of the planet's own kinematic body), so the dock hangs still over the base. In the
/// turning frame the planet's pull and the turning cancel exactly at geostationary height, and either side of it the
/// net pull points away from that height: so the dock sits below it, its pad facing out into space, where what's left
/// is a gentle pull towards the planet (about 0.05 g), which holds a ship on the pad. A ship set down there parks like
/// on any turning ground. Climbers ride the ribbon up and down. Built in code at load.
///
/// Geostationary radius: r = (GM / w^2)^(1/3), with GM = g R^2 (Humble Abode: g 12, R 6 km, a 600 s day: 15.8 km).
public class SpaceElevator : MonoBehaviour
{
	public string bodyName = "Humble Abode";
	[Tooltip("How far past geostationary height the counterweight hangs, as a fraction of the geostationary radius")]
	public float counterweightBeyond = 0.35f;
	public float ribbonWidth = 6;
	public int climbers = 3;
	[Tooltip("Climber speed along the ribbon, m/s")]
	public float climberSpeed = 90;
	[Tooltip("How far below geostationary height the dock's pad sits (m): the further, the stronger the pull holding a ship on it")]
	public float dockBelow = 1500;

	private CelestialBody _body;
	private Vector3 _radial;       // the elevator's direction from the planet's centre, in the planet's own space
	private float _ground, _geo, _top, _dock;
	private readonly List<Transform> _climbers = new();
	private Material _white, _dark, _glass, _light, _accent;

	/// The dock's pad centre in the planet's own space (for the HUD)
	public static SpaceElevator Instance { get; private set; }
	public Vector3 DockWorld => _body ? _body.transform.TransformPoint(_radial * (_dock + 30)) : Vector3.zero;

	/// The pull holding things on the dock's pad, m/s^2 towards the planet (gravity less the turning)
	public float DockPull { get; private set; }
	public CelestialBody Body => _body;

	/// The radius of the dock's round pad (m): the HUD's brackets and the autopilot's clearance round it
	public const float PadRadius = 70;

	/// Whether it stands yet: it's built a second after load, once the terrain has a collider to find a site on (and
	/// never, if no site is found)
	public bool Built { get; private set; }

	/// The pad's deck centre, its outward direction and its east (along the equator, across the ribbon's thin side), in
	/// the planet's physics pose: where the ship's physics sees it. (DockWorld follows the drawn transform, which is
	/// fine for the HUD but can be a step behind the physics.) The ribbon runs up through the pad's centre.
	public bool TryGetPad(out Vector3 centre, out Vector3 up, out Vector3 east)
	{
		var frame = Built ? RotatingFrame.Of(_body) : null;
		if (frame == null)
		{
			centre = up = east = Vector3.zero;
			return false;
		}

		centre = frame.ToWorld(_radial * (_dock + 26));
		up = frame.PhysicsRotation * _radial;
		east = frame.PhysicsRotation * Vector3.Cross(Vector3.up, _radial).normalized;
		return true;
	}

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
	private static void Install()
	{
		foreach (var body in FindObjectsByType<CelestialBody>(FindObjectsSortMode.None))
		{
			if (body.bodyName == "Humble Abode" && body.GetComponent<PlanetRotation>() && !FindFirstObjectByType<SpaceElevator>())
			{
				new GameObject("Space Elevator").AddComponent<SpaceElevator>();
			}
		}
	}

	private System.Collections.IEnumerator Start()
	{
		Instance = this;
		foreach (var body in FindObjectsByType<CelestialBody>(FindObjectsSortMode.None))
		{
			if (body.bodyName == bodyName) _body = body;
		}

		var rotation = _body ? _body.GetComponent<PlanetRotation>() : null;
		if (!rotation) yield break;
		yield return null;   // the terrain's collider is built in the first frames
		yield return new WaitForSeconds(1);

		var mu = _body.surfaceGravity * _body.radius * _body.radius;
		_geo = Mathf.Pow(mu / (rotation.AngularSpeed * rotation.AngularSpeed), 1f / 3f);
		_top = _geo * (1 + counterweightBeyond);
		_dock = _geo - dockBelow;
		var padRadius = _dock + 26;
		DockPull = mu / (padRadius * padRadius) - rotation.AngularSpeed * rotation.AngularSpeed * padRadius;
		if (!FindSite()) yield break;

		transform.SetParent(_body.transform, false);
		transform.localPosition = Vector3.zero;
		transform.localRotation = Quaternion.identity;
		gameObject.layer = _body.gameObject.layer;
		Materials();
		Build();
		Built = true;
	}

	/// The highest dry land on the equator (the equator is the one line a ribbon can hang straight up from)
	private bool FindSite()
	{
		var planet = _body.transform;
		var generator = _body.GetComponentInChildren<CelestialBodyGenerator>();
		var sea = generator ? generator.GetOceanRadius() : 0;
		var best = -1f;
		for (var k = 0; k < 72; k++)
		{
			var angle = k * 5f;
			var local = Quaternion.AngleAxis(angle, Vector3.up) * Vector3.forward;
			var world = planet.TransformDirection(local);
			if (!Physics.Raycast(planet.position + world * _body.radius * 1.5f, -world, out var hit, _body.radius * 1.5f)) continue;
			if (!hit.collider.transform.IsChildOf(planet)) continue;
			var r = (hit.point - planet.position).magnitude;
			// Prefer land a little above the sea, and flat
			var flat = Vector3.Dot(hit.normal, world);
			var score = (r - sea) * flat;
			if (r > sea + 20 && flat > 0.9f && score > best)
			{
				best = score;
				_radial = local;
				_ground = r;
			}
		}

		return best > 0;
	}

	private void Materials()
	{
		var shader = Shader.Find("Standard");
		Material Make(Color c, float gloss, Color? glow = null)
		{
			var m = new Material(shader) { color = c };
			m.SetFloat("_Glossiness", gloss);
			if (glow.HasValue)
			{
				m.EnableKeyword("_EMISSION");
				m.SetColor("_EmissionColor", glow.Value);
			}

			return m;
		}

		_white = Make(new Color(0.93f, 0.93f, 0.91f), 0.4f);
		_dark = Make(new Color(0.25f, 0.27f, 0.3f), 0.3f);
		_glass = Make(new Color(0.25f, 0.45f, 0.65f), 0.9f);
		_light = Make(new Color(0.75f, 0.95f, 1f), 0.2f, new Color(0.6f, 1.6f, 2f));
		_accent = Make(new Color(0.2f, 0.85f, 0.8f), 0.3f, new Color(0.1f, 0.6f, 0.55f));
	}

	// ---- building

	private class Kit
	{
		public readonly List<Vector3> V = new();
		public readonly List<Vector3> N = new();
		public readonly List<int> T = new();

		public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 outward)
		{
			var n = Vector3.Cross(b - a, c - a);
			if (n.sqrMagnitude < 1e-8f) n = Vector3.Cross(c - a, d - a);
			n.Normalize();
			var flip = Vector3.Dot(n, outward) < 0;
			if (flip) n = -n;
			var i = V.Count;
			V.AddRange(new[] { a, b, c, d });
			N.AddRange(new[] { n, n, n, n });
			T.AddRange(flip ? new[] { i, i + 2, i + 1, i, i + 3, i + 2 } : new[] { i, i + 1, i + 2, i, i + 2, i + 3 });
		}

		/// A faceted cylinder along axis, from a to b, radius r0 at a and r1 at b, capped
		public void Frustum(Vector3 a, Vector3 b, float r0, float r1, int sides, Vector3 across)
		{
			var axis = (b - a).normalized;
			var u = Vector3.ProjectOnPlane(across, axis).normalized;
			var w = Vector3.Cross(axis, u);
			for (var k = 0; k < sides; k++)
			{
				var t0 = 2 * Mathf.PI * k / sides;
				var t1 = 2 * Mathf.PI * (k + 1) / sides;
				var d0 = u * Mathf.Cos(t0) + w * Mathf.Sin(t0);
				var d1 = u * Mathf.Cos(t1) + w * Mathf.Sin(t1);
				Quad(a + d0 * r0, b + d0 * r1, b + d1 * r1, a + d1 * r0, d0 + d1);
				if (r0 > 0) Quad(a, a, a + d0 * r0, a + d1 * r0, -axis);
				if (r1 > 0) Quad(b, b, b + d1 * r1, b + d0 * r1, axis);
			}
		}

		public void Box(Vector3 c, Vector3 x, Vector3 y, Vector3 z)
		{
			foreach (var (n, u, v) in new[] { (x, y, z), (-x, z, y), (y, z, x), (-y, x, z), (z, x, y), (-z, y, x) })
			{
				Quad(c + n - u - v, c + n + u - v, c + n + u + v, c + n - u + v, n);
			}
		}

		public Mesh Mesh(string name)
		{
			var m = new Mesh { name = name, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
			m.SetVertices(V);
			m.SetNormals(N);
			m.SetTriangles(T, 0);
			m.RecalculateBounds();
			return m;
		}
	}

	private GameObject Part(string name, Kit kit, Material material, bool solid)
	{
		var go = new GameObject(name) { layer = gameObject.layer };
		go.transform.SetParent(transform, false);
		var mesh = kit.Mesh(name);
		go.AddComponent<MeshFilter>().sharedMesh = mesh;
		go.AddComponent<MeshRenderer>().sharedMaterial = material;
		if (solid) go.AddComponent<MeshCollider>().sharedMesh = mesh;
		return go;
	}

	private void Build()
	{
		var up = _radial;
		var east = Vector3.Cross(Vector3.up, up).normalized;   // along the equator
		var north = Vector3.Cross(up, east);
		var baseCentre = up * _ground;
		var dock = up * _dock;

		// The ribbon: a flat band, edge on to the turning, from the base to the counterweight
		var ribbon = new Kit();
		var half = ribbonWidth / 2;
		ribbon.Box(up * (_ground + _top) / 2, north * half, east * 0.4f, up * (_top - _ground) / 2);
		Part("Ribbon", ribbon, _dark, false);

		// Lights up the ribbon every 250 m, both faces
		var beads = new Kit();
		for (var r = _ground + 60; r < _top; r += 250)
		{
			foreach (var side in new[] { 1f, -1f }) beads.Box(up * r + east * side * 0.6f, north * (half + 0.6f), east * 0.4f, up * 1.5f);
		}

		Part("Ribbon Lights", beads, _light, false);

		// The base: a broad white drum with a glass band, a planted-green roof ring and the ribbon's anchor
		var basement = new Kit();
		basement.Frustum(baseCentre - up * 10, baseCentre + up * 8, 90, 84, 40, north);
		basement.Frustum(baseCentre + up * 8, baseCentre + up * 20, 60, 36, 32, north);
		basement.Frustum(baseCentre + up * 20, baseCentre + up * 70, 12, 5, 16, north);
		Part("Base Station", basement, _white, true);
		var baseGlass = new Kit();
		baseGlass.Frustum(baseCentre + up * 3, baseCentre + up * 7, 86.5f, 85.5f, 40, north);
		Part("Base Station Glass", baseGlass, _glass, false);

		// The dock at geostationary height: a hub on the ribbon, a round pad facing away from the planet (the side a
		// ship arrives from), rimmed with lights, and a glass ring of habitat round the hub
		var hub = new Kit();
		hub.Frustum(dock - up * 40, dock + up * 20, 26, 26, 24, north);
		hub.Frustum(dock + up * 20, dock + up * 26, PadRadius, PadRadius, 40, north);                  // the pad's deck
		hub.Frustum(dock - up * 40, dock - up * 52, 26, 10, 24, north);
		Part("Dock", hub, _white, true);
		var ring = new Kit();
		ring.Frustum(dock - up * 25, dock - up * 5, 55, 55, 40, north);
		Part("Dock Habitat", ring, _glass, false);
		var spokes = new Kit();
		for (var k = 0; k < 6; k++)
		{
			var d = Quaternion.AngleAxis(k * 60, up) * north;
			spokes.Box(dock - up * 15 + d * 40, d * 15, Vector3.Cross(up, d) * 2, up * 2);
		}

		Part("Dock Spokes", spokes, _white, false);
		var padLights = new Kit();
		for (var k = 0; k < 24; k++)
		{
			var d = Quaternion.AngleAxis(k * 15, up) * north;
			padLights.Box(dock + up * 26.4f + d * 66, d * 1.2f, Vector3.Cross(up, d) * 1.2f, up * 0.4f);
		}

		// A landing ring laid on the deck, and a small circle at its heart round the ribbon
		for (var k = 0; k < 40; k++)
		{
			var d0 = Quaternion.AngleAxis(k * 9, up) * north;
			var d1 = Quaternion.AngleAxis((k + 1) * 9, up) * north;
			foreach (var (inner, outer) in new[] { (42f, 45f), (10f, 12f) })
			{
				padLights.Quad(dock + up * 26.05f + d0 * inner, dock + up * 26.05f + d0 * outer, dock + up * 26.05f + d1 * outer,
					dock + up * 26.05f + d1 * inner, up);
			}
		}
		Part("Dock Lights", padLights, _accent, false);

		// The counterweight: a dark mass at the ribbon's end
		var weight = new Kit();
		weight.Frustum(up * (_top - 60), up * (_top + 60), 70, 70, 20, north);
		weight.Frustum(up * (_top + 60), up * (_top + 90), 70, 30, 20, north);
		Part("Counterweight", weight, _dark, false);

		// Climbers: boxy cars clasping the ribbon, spread along it
		for (var k = 0; k < climbers; k++)
		{
			var car = new Kit();
			car.Box(Vector3.zero, north * (half + 3), east * 5, up * 8);
			car.Box(up * 8.5f, north * (half + 1), east * 3.5f, up * 0.5f);
			var go = Part($"Climber {k + 1}", car, _white, false);
			var lamp = new Kit();
			lamp.Box(east * 5.1f, north * (half + 1), east * 0.1f, up * 1.5f);
			lamp.Box(-east * 5.1f, north * (half + 1), east * 0.1f, up * 1.5f);
			var glow = Part("Windows", lamp, _light, false);
			glow.transform.SetParent(go.transform, false);
			_climbers.Add(go.transform);
		}
	}

	private void Update()
	{
		if (_climbers.Count == 0) return;
		// Each climber goes up and back down the ribbon, between the base and the dock, in turn
		var span = _dock - 55 - (_ground + 75);
		for (var k = 0; k < _climbers.Count; k++)
		{
			var t = Mathf.PingPong(Time.time * climberSpeed / span + (float)k / _climbers.Count * 2, 1);
			var eased = t * t * (3 - 2 * t);
			_climbers[k].localPosition = _radial * (_ground + 75 + span * eased);
		}
	}
}
