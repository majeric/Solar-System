using System.Collections.Generic;
using UnityEngine;
using Kit = SpaceElevator.Kit;

/// The Ark's shared shapes: walls built from a rectangle with openings and glass in it, boxes, pipes, lamps and plants,
/// each part a named GameObject holding one mesh per material and box colliders, in whatever space its root is in (the
/// spine's, a pod's). Every solid thing a person can meet has a collider; glass too.
public partial class Ark
{
	/// A wall's and a slab's thickness (m)
	private const float T = 0.2f;
	/// The spine corridor's half width (an octagon's apothem) and how far the hull outside reaches from the spine
	private const float CorridorRadius = 1.6f;
	private const float HullReach = 26;
	/// A pod's inside: across the ring (x), along the spine (z) and floor to ceiling (y)
	private const float PodWidth = 24, PodDepth = 16, PodHeight = 6;
	/// Half a spoke shaft's inside, and the hub's radius
	private const float SpokeHalf = 1.4f;
	private const float HubRadius = 8;
	/// A doorway's height
	private const float DoorTop = 2.6f;

	private static readonly Color WarmLight = new(1f, 0.9f, 0.78f);
	private static readonly Color CoolLight = new(0.86f, 0.95f, 1f);

	/// An opening in a wall's rectangle, from u0 to u1 across and v0 to v1 up: open, or glazed
	private struct Hole
	{
		public float U0, U1, V0, V1;
		public bool Glass;
	}

	private static Hole Gap(float u0, float u1, float v0, float v1) => new Hole { U0 = u0, U1 = u1, V0 = v0, V1 = v1 };
	private static Hole Pane(float u0, float u1, float v0, float v1) => new Hole { U0 = u0, U1 = u1, V0 = v0, V1 = v1, Glass = true };

	/// One part of the ark: a named GameObject with a mesh for each of its materials, and its colliders
	private sealed class Part
	{
		public readonly Transform Root;
		private readonly Ark _owner;
		private readonly List<(string name, Material material, Kit kit)> _kits = new();
		private Transform _colliders;
		private int _boxes;

		public Part(Ark owner, string name, Transform parent)
		{
			_owner = owner;
			GameObject go = new GameObject(name) { layer = owner.gameObject.layer };
			go.transform.SetParent(parent, false);
			Root = go.transform;
		}

		public Kit K(string name, Material material)
		{
			foreach ((string n, Material m, Kit kit) in _kits)
			{
				if (n == name && m == material)
				{
					return kit;
				}
			}
			Kit made = new Kit();
			_kits.Add((name, material, made));
			return made;
		}

		/// A box collider: its centre in the part's space, its full size, and its turn
		public void Collider(Vector3 centre, Vector3 size, Quaternion rotation)
		{
			if (!_colliders)
			{
				_colliders = new GameObject("Colliders") { layer = Root.gameObject.layer }.transform;
				_colliders.SetParent(Root, false);
			}
			GameObject go = new GameObject($"Collider {++_boxes}") { layer = Root.gameObject.layer };
			go.transform.SetParent(_colliders, false);
			go.transform.localPosition = centre;
			go.transform.localRotation = rotation;
			go.AddComponent<BoxCollider>().size = size;
		}

		public void Collider(Vector3 centre, Vector3 size) => Collider(centre, size, Quaternion.identity);

		/// A collider shaped as a kit
		public void MeshCollider(string name, Kit kit)
		{
			GameObject go = new GameObject(name) { layer = Root.gameObject.layer };
			go.transform.SetParent(Root, false);
			go.AddComponent<MeshCollider>().sharedMesh = kit.Mesh(name);
		}

		/// Turns the kits into meshes, one per material (glass casts no shadow: the sun comes in through it)
		public void Flush()
		{
			foreach ((string name, Material material, Kit kit) in _kits)
			{
				if (kit.V.Count == 0)
				{
					continue;
				}
				GameObject go = new GameObject(name) { layer = Root.gameObject.layer };
				go.transform.SetParent(Root, false);
				go.AddComponent<MeshFilter>().sharedMesh = kit.Mesh($"{Root.name} {name}");
				MeshRenderer renderer = go.AddComponent<MeshRenderer>();
				renderer.sharedMaterial = material;
				if (material == _owner._m.Glass)
				{
					renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
				}
			}
			_kits.Clear();
		}
	}

	// ---- simple shapes

	/// A box from its centre and full size, turned
	private static void Bx(Kit kit, Vector3 centre, Vector3 size, Quaternion rotation)
	{
		kit.Box(centre, rotation * Vector3.right * (size.x / 2), rotation * Vector3.up * (size.y / 2), rotation * Vector3.forward * (size.z / 2));
	}

	private static void Bx(Kit kit, Vector3 centre, Vector3 size) => Bx(kit, centre, size, Quaternion.identity);

	/// A box that is also solid
	private static void Solid(Part p, Kit kit, Vector3 centre, Vector3 size, Quaternion rotation)
	{
		Bx(kit, centre, size, rotation);
		p.Collider(centre, size, rotation);
	}

	private static void Solid(Part p, Kit kit, Vector3 centre, Vector3 size) => Solid(p, kit, centre, size, Quaternion.identity);

	/// A square bar from a to b, half as thick as given
	private static void Strut(Kit kit, Vector3 a, Vector3 b, float half)
	{
		Vector3 along = b - a;
		if (along.sqrMagnitude < 1e-6f)
		{
			return;
		}
		Vector3 up = Mathf.Abs(Vector3.Dot(along.normalized, Vector3.up)) > 0.9f ? Vector3.forward : Vector3.up;
		Quaternion turn = Quaternion.LookRotation(along, up);
		kit.Box((a + b) / 2, turn * Vector3.right * half, turn * Vector3.up * half, along / 2);
	}

	/// A round pipe from a to b (a tank's barrel, an engine's bell when the radii differ)
	private static void Pipe(Kit kit, Vector3 a, Vector3 b, float r0, float r1, int sides = 12)
	{
		Vector3 along = b - a;
		if (along.sqrMagnitude < 1e-6f)
		{
			return;
		}
		Vector3 across = Mathf.Abs(Vector3.Dot(along.normalized, Vector3.up)) > 0.9f ? Vector3.right : Vector3.up;
		kit.Frustum(a, b, r0, r1, sides, across);
	}

	/// A faceted ball (a tank): rings of frustums from pole to pole along axis
	private static void Ball(Kit kit, Vector3 centre, float radius, Vector3 axis, int rings = 6, int sides = 12)
	{
		for (int i = 0; i < rings; i++)
		{
			float a0 = Mathf.PI * i / rings - Mathf.PI / 2;
			float a1 = Mathf.PI * (i + 1) / rings - Mathf.PI / 2;
			Vector3 p0 = centre + axis * (Mathf.Sin(a0) * radius);
			Vector3 p1 = centre + axis * (Mathf.Sin(a1) * radius);
			float r0 = Mathf.Cos(a0) * radius;
			float r1 = Mathf.Cos(a1) * radius;
			Vector3 across = Mathf.Abs(Vector3.Dot(axis, Vector3.up)) > 0.9f ? Vector3.right : Vector3.up;
			kit.Frustum(p0, p1, Mathf.Max(r0, 1e-3f), Mathf.Max(r1, 1e-3f), sides, across, false);
		}
	}

	/// A wall: the rectangle from corner o, w along u and h along v, its thickness out along n, with openings and panes
	/// in it. Cut into upright strips at every opening's edges, each strip solid but for the openings crossing it; a
	/// collider for each solid piece and each pane
	private void Wall(Part p, Vector3 o, Vector3 u, Vector3 v, Vector3 n, float w, float h, Material material, params Hole[] holes)
	{
		Kit wall = p.K(MaterialName(material), material);
		Kit glass = p.K("Glass", _m.Glass);
		Quaternion turn = Quaternion.LookRotation(n, v);
		List<float> cuts = new List<float> { 0, w };
		foreach (Hole hole in holes)
		{
			cuts.Add(Mathf.Clamp(hole.U0, 0, w));
			cuts.Add(Mathf.Clamp(hole.U1, 0, w));
		}
		cuts.Sort();
		for (int i = 0; i + 1 < cuts.Count; i++)
		{
			float a = cuts[i];
			float b = cuts[i + 1];
			if (b - a < 1e-3f)
			{
				continue;
			}
			float mid = (a + b) / 2;
			List<Hole> crossing = new List<Hole>();
			foreach (Hole hole in holes)
			{
				if (hole.U0 <= mid && hole.U1 >= mid)
				{
					crossing.Add(hole);
				}
			}
			crossing.Sort((x, y) => x.V0.CompareTo(y.V0));
			float from = 0;
			foreach (Hole hole in crossing)
			{
				Piece(p, wall, o, u, v, n, turn, a, b, from, Mathf.Max(from, hole.V0));
				if (hole.Glass)
				{
					Vector3 centre = o + u * mid + v * ((hole.V0 + hole.V1) / 2) + n * (T / 2);
					Vector3 size = new Vector3(b - a, hole.V1 - hole.V0, 0.04f);
					Bx(glass, centre, size, turn);
					p.Collider(centre, new Vector3(size.x, size.y, T), turn);
				}
				from = Mathf.Max(from, hole.V1);
			}
			Piece(p, wall, o, u, v, n, turn, a, b, from, h);
		}
	}

	private static void Piece(Part p, Kit kit, Vector3 o, Vector3 u, Vector3 v, Vector3 n, Quaternion turn, float a, float b, float v0, float v1)
	{
		if (v1 - v0 < 1e-3f)
		{
			return;
		}
		Vector3 centre = o + u * ((a + b) / 2) + v * ((v0 + v1) / 2) + n * (T / 2);
		Solid(p, kit, centre, new Vector3(b - a, v1 - v0, T), turn);
	}

	/// The six faces of a box room from min to max (its inside), each with its own openings: floor, ceiling, then the
	/// walls facing -x, +x, -z and +z. Walls stand outside the room's edges, so their corners close
	private void Room(Part p, Vector3 min, Vector3 max, Material floor, Material walls, Hole[] floorHoles, Hole[] ceilingHoles, Hole[] west, Hole[] east, Hole[] south, Hole[] north)
	{
		Vector3 size = max - min;
		Wall(p, new Vector3(min.x - T, min.y, min.z - T), Vector3.right, Vector3.forward, Vector3.down, size.x + 2 * T, size.z + 2 * T, floor, floorHoles ?? new Hole[0]);
		Wall(p, new Vector3(min.x - T, max.y, min.z - T), Vector3.right, Vector3.forward, Vector3.up, size.x + 2 * T, size.z + 2 * T, walls, ceilingHoles ?? new Hole[0]);
		if (west != null)
		{
			Wall(p, new Vector3(min.x, min.y, min.z), Vector3.forward, Vector3.up, Vector3.left, size.z, size.y, walls, west);
		}
		if (east != null)
		{
			Wall(p, new Vector3(max.x, min.y, min.z), Vector3.forward, Vector3.up, Vector3.right, size.z, size.y, walls, east);
		}
		if (south != null)
		{
			Wall(p, new Vector3(min.x - T, min.y, min.z), Vector3.right, Vector3.up, Vector3.back, size.x + 2 * T, size.y, walls, south);
		}
		if (north != null)
		{
			Wall(p, new Vector3(min.x - T, min.y, max.z), Vector3.right, Vector3.up, Vector3.forward, size.x + 2 * T, size.y, walls, north);
		}
	}

	private string MaterialName(Material m)
	{
		if (m == _m.Floor)
		{
			return "Floor";
		}
		if (m == _m.Hull)
		{
			return "Hull";
		}
		if (m == _m.Steel)
		{
			return "Steel";
		}
		return m == _m.SteelDark ? "Dark Steel" : "Walls";
	}

	// ---- lamps and plants

	/// A lamp in a ceiling (its face's centre, the room below along down): a glowing fitting and a real light under it
	private void CeilingLamp(Part p, Vector3 at, Vector3 down, bool warm, float range, float intensity)
	{
		Quaternion turn = Quaternion.LookRotation(Vector3.ProjectOnPlane(Vector3.forward, down).sqrMagnitude > 0.01f ? Vector3.ProjectOnPlane(Vector3.forward, down) : Vector3.right, -down);
		Bx(p.K("Lamps", warm ? _m.WarmLamp : _m.CoolLamp), at + down * 0.05f, new Vector3(0.6f, 0.06f, 0.6f), turn);
		Lamp(p, at + down * 0.4f, warm ? WarmLight : CoolLight, range, intensity);
	}

	/// A real point light, switched on near the camera (Ark.LateUpdate)
	private Light Lamp(Part p, Vector3 at, Color colour, float range, float intensity)
	{
		GameObject go = new GameObject($"Lamp {_lamps.Count + 1}") { layer = gameObject.layer };
		go.transform.SetParent(p.Root, false);
		go.transform.localPosition = at;
		Light light = go.AddComponent<Light>();
		light.type = LightType.Point;
		light.color = colour;
		light.range = range;
		light.intensity = intensity;
		light.shadows = LightShadows.None;
		light.enabled = false;
		_lamps.Add(light);
		return light;
	}

	/// A low-poly tree in a pod's space (y up): a trunk and a clump or two of leaves, varied by seed
	private void Tree(Part p, Vector3 foot, float height, float canopy, Material leaf, int seed)
	{
		Random.State state = Random.state;
		Random.InitState(seed);
		Kit trunk = p.K("Trunks", _m.Trunk);
		Kit leaves = p.K(leaf == _m.LeafDeep ? "Dark Leaves" : "Leaves", leaf);
		Pipe(trunk, foot, foot + Vector3.up * (height * 0.62f), canopy * 0.08f + 0.06f, canopy * 0.05f + 0.04f, 6);
		Blob(leaves, foot + Vector3.up * (height * 0.6f), canopy, height * 0.42f, Random.value * 6);
		if (Random.value < 0.6f)
		{
			float b = Random.value * Mathf.PI * 2;
			Vector3 c = foot + Vector3.up * (height * 0.5f) + new Vector3(Mathf.Cos(b), 0, Mathf.Sin(b)) * canopy * 0.6f;
			Blob(leaves, c, canopy * 0.65f, height * 0.3f, b);
		}
		Random.state = state;
	}

	/// A clump of leaves: a short frustum under a cone
	private static void Blob(Kit kit, Vector3 centre, float radius, float height, float a0)
	{
		float low = height * 0.35f;
		Vector3 across = new Vector3(Mathf.Cos(a0), 0, Mathf.Sin(a0));
		kit.Frustum(centre - Vector3.up * low, centre, radius * 0.55f, radius, 7, across);
		kit.Frustum(centre, centre + Vector3.up * (height - low), radius, 0, 7, across, false);
	}

	/// A raised white planter on a floor (y up) with soil and low leaves, and its collider
	private void Planter(Part p, Vector3 foot, Vector3 size, int seed)
	{
		Solid(p, p.K("Planters", _m.White), foot + Vector3.up * (size.y / 2), size);
		Bx(p.K("Soil", _m.Soil), foot + Vector3.up * (size.y + 0.005f), new Vector3(size.x - 0.12f, 0.01f, size.z - 0.12f));
		Random.State state = Random.state;
		Random.InitState(seed);
		Kit leaves = p.K("Leaves", _m.Leaf);
		int count = Mathf.Max(1, Mathf.RoundToInt(size.x * size.z / 0.7f));
		for (int i = 0; i < count; i++)
		{
			Vector3 c = foot + Vector3.up * size.y + new Vector3(Random.Range(-0.38f, 0.38f) * size.x, 0, Random.Range(-0.38f, 0.38f) * size.z);
			float r = Mathf.Min(Random.Range(0.22f, 0.4f), Mathf.Min(size.x, size.z) * 0.45f);
			Blob(leaves, c + Vector3.up * r * 0.25f, r, r * 1.7f, Random.value * 6);
		}
		Random.state = state;
	}

	/// The ark's colours: white hull and rooms, warm floors, blue glass, cyan only for railings and the transit lights,
	/// steel in the works and the engines, planting in the pods
	private sealed class Materials
	{
		public readonly Material White, Hull, Floor, Glass, Railing, WarmLamp, CoolLamp, Cyan, Steel, SteelDark, Copper, Panel;
		public readonly Material Soil, Leaf, LeafDeep, Trunk, Fabric, Wood, Screen, Water;
		private readonly List<Material> _all = new();

		public Materials()
		{
			White = Make(new Color(0.93f, 0.93f, 0.91f), 0.4f);
			Hull = Make(new Color(0.86f, 0.87f, 0.86f), 0.35f);
			Floor = Make(new Color(0.82f, 0.79f, 0.73f), 0.25f);
			Glass = Clear(new Color(0.35f, 0.55f, 0.75f, 0.2f));
			Railing = Make(new Color(0.2f, 0.85f, 0.8f), 0.4f, new Color(0.1f, 0.5f, 0.48f));
			WarmLamp = Make(new Color(1f, 0.95f, 0.85f), 0.2f, new Color(2f, 1.75f, 1.35f));
			CoolLamp = Make(new Color(0.85f, 0.95f, 1f), 0.2f, new Color(1.5f, 1.8f, 2f));
			Cyan = Make(new Color(0.2f, 0.9f, 0.85f), 0.3f, new Color(0.25f, 1.2f, 1.1f));
			Steel = Make(new Color(0.5f, 0.52f, 0.55f), 0.45f);
			SteelDark = Make(new Color(0.27f, 0.28f, 0.3f), 0.35f);
			Copper = Make(new Color(0.74f, 0.46f, 0.29f), 0.6f);
			Panel = Make(new Color(0.1f, 0.16f, 0.3f), 0.7f);
			Soil = Make(new Color(0.3f, 0.22f, 0.16f), 0.05f);
			Leaf = Make(new Color(0.34f, 0.6f, 0.3f), 0.15f);
			LeafDeep = Make(new Color(0.2f, 0.44f, 0.26f), 0.15f);
			Trunk = Make(new Color(0.5f, 0.42f, 0.36f), 0.1f);
			Fabric = Make(new Color(0.84f, 0.74f, 0.6f), 0.1f);
			Wood = Make(new Color(0.62f, 0.47f, 0.33f), 0.3f);
			Screen = Make(new Color(0.2f, 0.2f, 0.2f), 0.8f, new Color(0.15f, 0.5f, 0.55f));
			Water = Make(new Color(0.2f, 0.4f, 0.5f), 0.9f);
		}

		private Material Make(Color colour, float gloss, Color? glow = null)
		{
			Material m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = colour };
			UrpMaterials.SetSmoothness(m, gloss);
			if (glow.HasValue)
			{
				m.EnableKeyword("_EMISSION");
				m.SetColor(EmissionColorId, glow.Value);
				m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
			}
			_all.Add(m);
			return m;
		}

		/// See-through glass, drawn from both sides, Dreamcatcher's gloss (0.6: higher washed out the view)
		private Material Clear(Color colour)
		{
			Material m = Make(colour, 0.6f);
			UrpMaterials.MakeTransparent(m);
			m.SetFloat(CullId, 0);
			return m;
		}

		public void DestroyNow()
		{
			foreach (Material m in _all)
			{
				if (m)
				{
					Object.DestroyImmediate(m);
				}
			}
		}

		public void Destroy()
		{
			foreach (Material m in _all)
			{
				if (m)
				{
					Object.Destroy(m);
				}
			}
		}
	}

	private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
	private static readonly int CullId = Shader.PropertyToID("_Cull");
}
