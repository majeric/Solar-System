using System.Collections.Generic;
using UnityEngine;
using Kit = SpaceElevator.Kit;

/// Dreamcatcher's shared shapes: rooms, walls with their openings, domes and vaults, stairs, railings, lamps and plants,
/// all in the station's own space (x east, y up, z north). Walls stand on their room's edge with their thickness
/// outside it, so two rooms that meet share one wall, built by one of them. Every solid thing a person or a ship can
/// meet has a box collider; floors are one box per room, all at the deck's height, so nothing catches a foot between rooms.
public partial class Dreamcatcher
{
	/// A wall's thickness, a floor slab's, and the height of a doorway
	private const float T = 0.25f;
	private const float Slab = 0.4f;
	private const float DoorTop = 2.6f;

	/// Colours of lamplight: warm in the habitat, cool in the works
	private static readonly Color WarmLight = new(1f, 0.9f, 0.78f);
	private static readonly Color CoolLight = new(0.86f, 0.95f, 1f);

	private enum Style
	{
		/// White, solid
		Solid,
		/// White below and above a band of glass
		Window,
		/// Glass from a low kerb to a thin beam, with slim white posts
		Glass,
		/// Steel, ribbed outside, with a dark plinth and cap
		Works,
		/// Steel with a strip of glass at eye height
		WorksWindow,
		/// Glass in a steel frame, from a low plinth to a beam
		WorksGlass
	}

	private static bool IsWorks(Style style) => style == Style.Works || style == Style.WorksWindow || style == Style.WorksGlass;

	/// An opening in a wall: its centre along the wall's own axis (x for a wall running east-west, z for one running
	/// north-south), its width, and its top above the wall's foot (at or over the wall's height: no lintel)
	private struct Opening
	{
		public float At, Width, Top;
	}

	private static Opening Door(float at, float width = 1.6f, float top = DoorTop) => new Opening { At = at, Width = width, Top = top };

	/// One side of a rectangular room: no wall (another room builds it, or the room opens into the next), or a wall
	private sealed class Side
	{
		public bool None;
		public Style Style;
		public Opening[] Openings;
	}

	private static Side Open => new Side { None = true };
	private static Side W(Style style, params Opening[] openings) => new Side { Style = style, Openings = openings };

	private enum Roof { Flat, Vault, None }

	/// One part of the station: a named GameObject holding a mesh for each of its materials, and its colliders
	private sealed class Group
	{
		public readonly Transform Root;
		private readonly Dreamcatcher _owner;
		private readonly List<(string name, Material material, Kit kit)> _kits = new();
		private Transform _colliders;
		private int _boxes;

		public Group(Dreamcatcher owner, string name, Transform parent = null)
		{
			_owner = owner;
			GameObject go = new GameObject(name) { layer = owner.gameObject.layer };
			go.transform.SetParent(parent ? parent : owner.transform, false);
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

		/// A box collider: its centre in the station's space, its full size, and its turn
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

		/// A collider shaped as a kit (a wall with a round hole in it)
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
				if (_owner._m.IsGlass(material))
				{
					renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
				}
			}
			_kits.Clear();
		}
	}

	// ---- simple shapes

	private static Vector3 Around(Vector3 centre, float radius, float angle) => centre + new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * radius;

	/// A box from its centre and full size, turned
	private static void Bx(Kit kit, Vector3 centre, Vector3 size, Quaternion rotation)
	{
		kit.Box(centre, rotation * Vector3.right * (size.x / 2), rotation * Vector3.up * (size.y / 2), rotation * Vector3.forward * (size.z / 2));
	}

	private static void Bx(Kit kit, Vector3 centre, Vector3 size) => Bx(kit, centre, size, Quaternion.identity);

	/// A square bar from a to b (cables, beams, struts), half as thick as given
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

	/// A round pipe from a to b
	private static void Pipe(Kit kit, Vector3 a, Vector3 b, float radius, int sides = 8)
	{
		Vector3 along = b - a;
		if (along.sqrMagnitude < 1e-6f)
		{
			return;
		}
		Vector3 across = Mathf.Abs(Vector3.Dot(along.normalized, Vector3.up)) > 0.9f ? Vector3.right : Vector3.up;
		kit.Frustum(a, b, radius, radius, sides, across);
	}

	/// An upright faceted prism standing on foot (a frustum when the radii differ, a cone with r1 = 0), n sides, its
	/// first corner at angle a0 (radians, from east towards north)
	private static void Prism(Kit kit, Vector3 foot, float r0, float r1, float height, int n, float a0 = 0, bool caps = true)
	{
		Vector3 top = foot + Vector3.up * height;
		float slope = height > 1e-4f ? (r0 - r1) / height : 0;
		for (int i = 0; i < n; i++)
		{
			float b0 = a0 + 2 * Mathf.PI * i / n;
			float b1 = a0 + 2 * Mathf.PI * (i + 1) / n;
			Vector3 outward = Around(Vector3.zero, 1, (b0 + b1) / 2) + Vector3.up * slope;
			if (r1 > 0)
			{
				kit.Quad(Around(foot, r0, b0), Around(foot, r0, b1), Around(top, r1, b1), Around(top, r1, b0), outward);
			}
			else
			{
				kit.Quad(Around(foot, r0, b0), Around(foot, r0, b1), top, top, outward);
			}
			if (!caps)
			{
				continue;
			}
			kit.Quad(foot, foot, Around(foot, r0, b1), Around(foot, r0, b0), Vector3.down);
			if (r1 > 0)
			{
				kit.Quad(top, top, Around(top, r1, b0), Around(top, r1, b1), Vector3.up);
			}
		}
	}

	/// The name of a planting's mesh, by its leaves' colour
	private string LeafName(Material leaf) => leaf == _m.LeafLavender ? "Lavender Leaves" : leaf == _m.LeafDeep ? "Dark Leaves" : "Leaves";

	/// A low-poly clump of leaves: a short frustum under a cone
	private static void Blob(Kit kit, Vector3 centre, float radius, float height, int n = 7, float a0 = 0)
	{
		float low = height * 0.35f;
		Prism(kit, centre - Vector3.up * low, radius * 0.55f, radius, low, n, a0);
		Prism(kit, centre, radius, 0, height - low, n, a0, false);
	}

	/// A tree: a trunk and two or three clumps, its look varied by seed
	private void Tree(Group g, Vector3 foot, float height, float canopy, Material leaf, int seed)
	{
		Random.State state = Random.state;
		Random.InitState(seed);
		Kit trunk = g.K("Trunks", _m.Trunk);
		Kit leaves = g.K(LeafName(leaf), leaf);
		Prism(trunk, foot, canopy * 0.07f + 0.05f, canopy * 0.04f + 0.03f, height * 0.62f, 6);
		float a = Random.value * Mathf.PI * 2;
		Blob(leaves, foot + Vector3.up * (height * 0.6f), canopy, height * 0.42f, 7, a);
		int clumps = Random.value < 0.5f ? 1 : 2;
		for (int i = 0; i < clumps; i++)
		{
			float b = a + Mathf.PI * (0.6f + 0.8f * i) + Random.Range(-0.4f, 0.4f);
			Vector3 c = foot + Vector3.up * (height * Random.Range(0.45f, 0.62f)) + new Vector3(Mathf.Cos(b), 0, Mathf.Sin(b)) * canopy * 0.6f;
			Blob(leaves, c, canopy * Random.Range(0.55f, 0.75f), height * 0.3f, 6, b);
		}
		Random.state = state;
	}

	/// A low planting of shrubs on a soil bed (centre of the bed, its size): clumps along it
	private void Shrubs(Group g, Vector3 centre, Vector2 size, Material leaf, int seed)
	{
		Random.State state = Random.state;
		Random.InitState(seed);
		Kit leaves = g.K(LeafName(leaf), leaf);
		int count = Mathf.Max(1, Mathf.RoundToInt(size.x * size.y / 0.9f));
		for (int i = 0; i < count; i++)
		{
			Vector3 c = centre + new Vector3(Random.Range(-0.4f, 0.4f) * size.x, 0, Random.Range(-0.4f, 0.4f) * size.y);
			float r = Random.Range(0.25f, 0.45f);
			Blob(leaves, c + Vector3.up * r * 0.3f, r, r * 1.6f, 6, Random.value * 6);
		}
		Random.state = state;
	}

	/// A raised white planter (its floor-level centre, size, height) with soil a little below its rim, and its collider
	private void Planter(Group g, Vector3 foot, Vector3 size, Quaternion rotation, Material leaf, int seed, bool trees = false)
	{
		Bx(g.K("Planters", _m.White), foot + rotation * Vector3.up * (size.y / 2), size, rotation);
		Bx(g.K("Soil", _m.Soil), foot + Vector3.up * (size.y + 0.005f), new Vector3(size.x - 0.12f, 0.01f, size.z - 0.12f), rotation);
		g.Collider(foot + Vector3.up * (size.y / 2), size, rotation);
		Vector3 top = foot + Vector3.up * size.y;
		Random.State state = Random.state;
		Random.InitState(seed);
		Kit leaves = g.K(LeafName(leaf), leaf);
		int count = Mathf.Max(1, Mathf.RoundToInt(size.x * size.z / 0.7f));
		for (int i = 0; i < count; i++)
		{
			Vector3 c = top + rotation * new Vector3(Random.Range(-0.38f, 0.38f) * size.x, 0, Random.Range(-0.38f, 0.38f) * size.z);
			float r = Mathf.Min(Random.Range(0.22f, 0.4f), Mathf.Min(size.x, size.z) * 0.45f);
			Blob(leaves, c + Vector3.up * r * 0.25f, r, r * 1.7f, 6, Random.value * 6);
		}
		Random.state = state;
		if (trees)
		{
			Vector3 axis = rotation * (size.x > size.z ? Vector3.right : Vector3.forward);
			float length = Mathf.Max(size.x, size.z);
			int n = Mathf.Max(1, Mathf.FloorToInt(length / 3.5f));
			for (int i = 0; i < n; i++)
			{
				float s = (i + 0.5f) / n - 0.5f;
				Tree(g, top + axis * (s * length), 2.6f + (i % 2) * 0.5f, 0.9f, i % 3 == 1 ? _m.LeafDeep : _m.Leaf, seed * 31 + i);
			}
		}
	}

	// ---- walls

	/// A straight wall from a to b (x, z) standing at y0, h tall, its inner face on the line and its thickness on the
	/// outside side, with openings
	private void Wall(Group g, Vector2 a, Vector2 b, Vector2 outside, float y0, float h, Style style, params Opening[] openings)
	{
		Vector3 start = new Vector3(a.x, y0, a.y);
		Vector3 end = new Vector3(b.x, y0, b.y);
		Vector3 along = (end - start).normalized;
		float length = (end - start).magnitude;
		Vector3 half = new Vector3(outside.x, 0, outside.y).normalized * (T / 2);
		bool alongX = Mathf.Abs(along.x) > Mathf.Abs(along.z);

		List<(float s0, float s1, float top)> gaps = new List<(float, float, float)>();
		foreach (Opening o in openings ?? new Opening[0])
		{
			float centre = alongX ? (o.At - start.x) / along.x : (o.At - start.z) / along.z;
			gaps.Add((Mathf.Max(0, centre - o.Width / 2), Mathf.Min(length, centre + o.Width / 2), o.Top));
		}
		gaps.Sort((p, q) => p.s0.CompareTo(q.s0));

		float s = 0;
		foreach ((float s0, float s1, float top) in gaps)
		{
			if (s0 > s)
			{
				Piece(g, start, along, half, s, s0, 0, h, style);
			}
			if (top < h)
			{
				Piece(g, start, along, half, s0, s1, top, h, IsWorks(style) ? Style.Works : Style.Solid, true);
			}
			s = Mathf.Max(s, s1);
		}
		if (s < length)
		{
			Piece(g, start, along, half, s, length, 0, h, style);
		}
	}

	/// One piece of a wall, between s0 and s1 along it and y0 to y1 over its foot
	private void Piece(Group g, Vector3 start, Vector3 along, Vector3 half, float s0, float s1, float y0, float y1, Style style, bool lintel = false)
	{
		float length = s1 - s0;
		if (length < 0.01f || y1 - y0 < 0.01f)
		{
			return;
		}
		Vector3 foot = start + along * ((s0 + s1) / 2) + half;
		Quaternion turn = Quaternion.LookRotation(half, Vector3.up);
		Vector3 up = Vector3.up;

		void Band(Material m, string name, float b0, float b1, float thick = T)
		{
			if (b1 - b0 > 0.005f)
			{
				Bx(g.K(name, m), foot + up * ((b0 + b1) / 2), new Vector3(length, b1 - b0, thick), turn);
			}
		}

		void Posts(Material m, string name, float b0, float b1, float spacing)
		{
			int n = Mathf.FloorToInt(length / spacing);
			for (int i = 1; i <= n; i++)
			{
				float at = -length / 2 + length * i / (n + 1);
				Bx(g.K(name, m), foot + turn * new Vector3(at, 0, 0) + up * ((b0 + b1) / 2), new Vector3(0.1f, b1 - b0, T * 0.7f), turn);
			}
		}

		float h = y1;
		if (lintel)
		{
			Band(IsWorks(style) ? _m.Steel : _m.White, IsWorks(style) ? "Hull" : "Walls", y0, y1);
		}
		else
		{
			switch (style)
			{
				case Style.Solid:
					Band(_m.White, "Walls", y0, y1);
					break;
				case Style.Window:
					Band(_m.White, "Walls", y0, y0 + 0.9f);
					Band(_m.Glass, "Glass", y0 + 0.9f, h - 0.6f, 0.04f);
					Band(_m.White, "Walls", h - 0.6f, h);
					Posts(_m.White, "Walls", y0 + 0.9f, h - 0.6f, 2.4f);
					break;
				case Style.Glass:
					Band(_m.White, "Walls", y0, y0 + 0.25f);
					Band(_m.Glass, "Glass", y0 + 0.25f, h - 0.35f, 0.04f);
					Band(_m.White, "Walls", h - 0.35f, h);
					Posts(_m.White, "Walls", y0 + 0.25f, h - 0.35f, 2.2f);
					break;
				case Style.WorksGlass:
					Band(_m.SteelDark, "Hull Trim", y0, y0 + 0.3f);
					Band(_m.Glass, "Glass", y0 + 0.3f, h - 0.4f, 0.04f);
					Band(_m.SteelDark, "Hull Trim", h - 0.4f, h);
					Posts(_m.SteelDark, "Hull Trim", y0 + 0.3f, h - 0.4f, 1.8f);
					break;
				case Style.Works:
				case Style.WorksWindow:
					Band(_m.SteelDark, "Hull Trim", y0, y0 + 0.5f);
					if (style == Style.WorksWindow)
					{
						Band(_m.Steel, "Hull", y0 + 0.5f, y0 + 1.3f);
						Band(_m.Glass, "Glass", y0 + 1.3f, y0 + 2.0f, 0.04f);
						Band(_m.Steel, "Hull", y0 + 2.0f, h - 0.4f);
						Posts(_m.SteelDark, "Hull Trim", y0 + 1.3f, y0 + 2.0f, 1.6f);
					}
					else
					{
						Band(_m.Steel, "Hull", y0 + 0.5f, h - 0.4f);
					}
					Band(_m.SteelDark, "Hull Trim", h - 0.4f, h);
					// Ribs on the outside
					int ribs = Mathf.FloorToInt(length / 2.4f);
					for (int i = 1; i <= ribs; i++)
					{
						float at = -length / 2 + length * i / (ribs + 1);
						Bx(g.K("Hull Trim", _m.SteelDark), foot + turn * new Vector3(at, 0, T / 2 + 0.06f) + up * ((y0 + h) / 2), new Vector3(0.16f, h - y0, 0.12f), turn);
					}
					break;
			}
		}

		g.Collider(foot + up * ((y0 + y1) / 2), new Vector3(length, y1 - y0, T), turn);
	}

	/// A rectangular room: its floor (under it and its walls) at y, walls h tall on the sides that have them, and its roof
	private void RectRoom(Group g, float x0, float x1, float z0, float z1, float y, float h, Side east, Side north, Side west, Side south, Material floor, Roof roof, bool works = false)
	{
		float ex = east.None ? 0 : T;
		float wx = west.None ? 0 : T;
		float nz = north.None ? 0 : T;
		float sz = south.None ? 0 : T;
		float fx0 = x0 - wx, fx1 = x1 + ex, fz0 = z0 - sz, fz1 = z1 + nz;
		Vector3 slabCentre = new Vector3((fx0 + fx1) / 2, y - Slab / 2, (fz0 + fz1) / 2);
		Vector3 slabSize = new Vector3(fx1 - fx0, Slab, fz1 - fz0);
		if (floor)
		{
			Bx(g.K("Floor", floor), slabCentre, slabSize);
			// The floor's underside, seen from outside, is the hull's
			Bx(g.K(works ? "Hull Trim" : "Walls", works ? _m.SteelDark : _m.White), slabCentre - Vector3.up * (Slab / 2 + 0.01f), new Vector3(slabSize.x, 0.02f, slabSize.z));
		}
		g.Collider(slabCentre, slabSize);

		// East and west walls run the room's full length, over the corners; north and south between them
		if (!east.None)
		{
			Wall(g, new Vector2(x1, fz0), new Vector2(x1, fz1), Vector2.right, y, h, east.Style, east.Openings);
		}
		if (!west.None)
		{
			Wall(g, new Vector2(x0, fz0), new Vector2(x0, fz1), Vector2.left, y, h, west.Style, west.Openings);
		}
		if (!north.None)
		{
			Wall(g, new Vector2(x0, z1), new Vector2(x1, z1), Vector2.up, y, h, north.Style, north.Openings);
		}
		if (!south.None)
		{
			Wall(g, new Vector2(x0, z0), new Vector2(x1, z0), Vector2.down, y, h, south.Style, south.Openings);
		}

		switch (roof)
		{
			case Roof.Flat:
			{
				Vector3 c = new Vector3((fx0 + fx1) / 2, y + h + 0.15f, (fz0 + fz1) / 2);
				Vector3 size = new Vector3(fx1 - fx0, 0.3f, fz1 - fz0);
				Bx(g.K(works ? "Hull" : "Roof", works ? _m.Steel : _m.White), c, size);
				g.Collider(c, size);
				break;
			}
			case Roof.Vault:
				Vault(g, fx0, fx1, fz0, fz1, y + h, Mathf.Min(fx1 - fx0, fz1 - fz0) * 0.32f);
				break;
		}
	}

	/// A glass vault over a rectangle, along its longer side, with white ribs every few metres and glass ends
	private void Vault(Group g, float x0, float x1, float z0, float z1, float y, float rise)
	{
		bool alongZ = z1 - z0 >= x1 - x0;
		float span = alongZ ? x1 - x0 : z1 - z0;
		float length = alongZ ? z1 - z0 : x1 - x0;
		Vector3 origin = new Vector3(alongZ ? (x0 + x1) / 2 : x0, y, alongZ ? z0 : (z0 + z1) / 2);
		Vector3 along = alongZ ? Vector3.forward : Vector3.right;
		Vector3 across = alongZ ? Vector3.right : Vector3.forward;
		const int segments = 8;
		Vector3 Arc(int i)
		{
			float t = Mathf.PI * i / segments;
			return across * (-Mathf.Cos(t) * span / 2) + Vector3.up * (Mathf.Sin(t) * rise);
		}

		Kit glass = g.K("Vault Glass", _m.Glass);
		Kit white = g.K("Roof", _m.White);
		Vector3 end = along * length;
		for (int i = 0; i < segments; i++)
		{
			Vector3 p0 = origin + Arc(i);
			Vector3 p1 = origin + Arc(i + 1);
			glass.Quad(p0, p1, p1 + end, p0 + end, (Arc(i) + Arc(i + 1)) / 2);
			// The glass ends
			glass.Quad(origin, origin, p1, p0, -along);
			glass.Quad(origin + end, origin + end, p0 + end, p1 + end, along);
		}

		int ribs = Mathf.Max(2, Mathf.RoundToInt(length / 3) + 1);
		for (int r = 0; r < ribs; r++)
		{
			Vector3 at = along * (length * r / (ribs - 1));
			for (int i = 0; i < segments; i++)
			{
				Strut(white, origin + at + Arc(i), origin + at + Arc(i + 1), 0.07f);
			}
		}
		// The ridge, and a beam along each foot
		Strut(white, origin + Vector3.up * rise, origin + Vector3.up * rise + end, 0.06f);
		foreach (float side in new[] { -1f, 1f })
		{
			Vector3 foot = origin + across * (side * span / 2) + Vector3.up * 0.1f;
			Strut(white, foot, foot + end, 0.12f);
		}

		// Its glass is its collider, so nobody flies up through it
		g.MeshCollider("Vault Collider", glass);
	}

	// ---- round rooms

	/// The walls of a round room: n facets, the first centred east, inner corners at radius r, each facet a panel so
	/// neighbours meet on shared edges. Doors take whole facets (centred at the angles given, in degrees), with a lintel
	private void RoundWalls(Group g, Vector3 centre, float r, int n, float h, Style style, float doorTop, params float[] doors)
	{
		Vector3 up = Vector3.up;
		float a0 = -Mathf.PI / n;
		for (int i = 0; i < n; i++)
		{
			float b0 = a0 + 2 * Mathf.PI * i / n;
			float b1 = a0 + 2 * Mathf.PI * (i + 1) / n;
			float mid = (b0 + b1) / 2;
			bool door = false;
			foreach (float d in doors)
			{
				if (Mathf.Abs(Mathf.DeltaAngle(mid * Mathf.Rad2Deg, d)) < 1)
				{
					door = true;
				}
			}

			void Band(Material m, string name, float y0, float y1, float inner = 0, float outer = T)
			{
				if (y1 - y0 < 0.005f)
				{
					return;
				}
				Vector3 lift = up * y0;
				g.K(name, m).Panel(Around(centre, r + inner, b0) + lift, Around(centre, r + outer, b0) + lift, Around(centre, r + outer, b1) + lift, Around(centre, r + inner, b1) + lift, up * (y1 - y0));
			}

			bool works = IsWorks(style);
			Material solid = works ? _m.Steel : _m.White;
			string solidName = works ? "Hull" : "Walls";
			float bottom = 0;
			if (door)
			{
				bottom = doorTop;
				Band(solid, solidName, doorTop, h);
			}
			else
			{
				switch (style)
				{
					case Style.Solid:
						Band(_m.White, "Walls", 0, h);
						break;
					case Style.Window:
						Band(_m.White, "Walls", 0, 0.9f);
						Band(_m.Glass, "Glass", 0.9f, h - 0.6f, T * 0.45f, T * 0.55f);
						Band(_m.White, "Walls", h - 0.6f, h);
						break;
					case Style.Glass:
						Band(_m.White, "Walls", 0, 0.25f);
						Band(_m.Glass, "Glass", 0.25f, h - 0.35f, T * 0.45f, T * 0.55f);
						Band(_m.White, "Walls", h - 0.35f, h);
						break;
					default:
						Band(_m.SteelDark, "Hull Trim", 0, 0.5f);
						if (style == Style.WorksWindow)
						{
							Band(_m.Steel, "Hull", 0.5f, 1.3f);
							Band(_m.Glass, "Glass", 1.3f, 2.0f, T * 0.45f, T * 0.55f);
							Band(_m.Steel, "Hull", 2.0f, h - 0.4f);
						}
						else
						{
							Band(_m.Steel, "Hull", 0.5f, h - 0.4f);
						}
						Band(_m.SteelDark, "Hull Trim", h - 0.4f, h);
						break;
				}
			}

			// A post at every corner of a glazed room, and a rib on a steel one
			if (style == Style.Window || style == Style.Glass)
			{
				Prism(g.K("Walls", _m.White), Around(centre, r + T / 2, b0), 0.09f, 0.09f, h, 4, b0 + Mathf.PI / 4);
			}
			else if (works)
			{
				Prism(g.K("Hull Trim", _m.SteelDark), Around(centre, r + T + 0.04f, b0), 0.1f, 0.1f, h, 4, b0 + Mathf.PI / 4);
			}

			// The facet's collider
			Vector3 c0 = Around(centre, r + T / 2, b0);
			Vector3 c1 = Around(centre, r + T / 2, b1);
			Vector3 outward = Around(Vector3.zero, 1, mid);
			g.Collider((c0 + c1) / 2 + up * ((bottom + h) / 2), new Vector3((c1 - c0).magnitude + 0.05f, h - bottom, T), Quaternion.LookRotation(outward, up));
		}
	}

	/// A round room's floor slab to its walls' outer corners, and its collider
	private void RoundFloor(Group g, Vector3 centre, float r, int n, Material floor, bool works = false)
	{
		float outer = r + T;
		Prism(g.K("Floor", floor), centre - Vector3.up * Slab, outer, outer, Slab, n, -Mathf.PI / n);
		Prism(g.K(works ? "Hull Trim" : "Walls", works ? _m.SteelDark : _m.White), centre - Vector3.up * (Slab + 0.02f), outer, outer, 0.01f, n, -Mathf.PI / n);
		g.Collider(centre - Vector3.up * (Slab / 2), new Vector3(outer * 2, Slab, outer * 2));
	}

	/// How far a round room's facet reaches out at its middle: where a corridor through a door in it starts
	private static float Chord(float r, int n) => (r + T) * Mathf.Cos(Mathf.PI / n);

	/// A dome of glass panes between white ribs, over a round room's walls (its base at centre), through the rings
	/// given (radius and height over the base), closed by a white cap
	private void Dome(Group g, Vector3 centre, int n, float[] radii, float[] heights)
	{
		Kit glass = g.K("Dome Glass", _m.Glass);
		Kit white = g.K("Roof", _m.White);
		float a0 = -Mathf.PI / n;
		Vector3 P(int ring, int i) => Around(centre + Vector3.up * heights[ring], radii[ring], a0 + 2 * Mathf.PI * i / n);
		for (int ring = 0; ring + 1 < radii.Length; ring++)
		{
			for (int i = 0; i < n; i++)
			{
				Vector3 p0 = P(ring, i), p1 = P(ring, i + 1), q1 = P(ring + 1, i + 1), q0 = P(ring + 1, i);
				glass.Quad(p0, p1, q1, q0, (p0 + p1 + q0 + q1) / 4 - centre);
				Strut(white, p0, q0, 0.07f);
				Strut(white, q0, q1, 0.06f);
			}
		}
		// The ring beam it stands on, and the cap
		int last = radii.Length - 1;
		// (a ring, open in the middle: a capped prism was a ceiling over the whole room)
		float rimIn = radii[0] - T - 0.05f, rimOut = radii[0] + 0.1f;
		Vector3 rimLow = centre - Vector3.up * 0.05f, rimHigh = rimLow + Vector3.up * 0.3f;
		Prism(white, rimLow, rimOut, rimOut, 0.3f, n, a0, false);
		for (int i = 0; i < n; i++)
		{
			float b0 = a0 + 2 * Mathf.PI * i / n, b1 = a0 + 2 * Mathf.PI * (i + 1) / n;
			Vector3 inward = -Around(Vector3.zero, 1, (b0 + b1) / 2);
			white.Quad(Around(rimLow, rimIn, b0), Around(rimLow, rimIn, b1), Around(rimHigh, rimIn, b1), Around(rimHigh, rimIn, b0), inward);
			white.Quad(Around(rimHigh, rimIn, b0), Around(rimHigh, rimOut, b0), Around(rimHigh, rimOut, b1), Around(rimHigh, rimIn, b1), Vector3.up);
			white.Quad(Around(rimLow, rimIn, b0), Around(rimLow, rimOut, b0), Around(rimLow, rimOut, b1), Around(rimLow, rimIn, b1), Vector3.down);
		}
		Prism(white, centre + Vector3.up * (heights[last] - 0.05f), radii[last] + 0.08f, radii[last] * 0.7f, 0.4f, n, a0);
		// Its glass is its collider, and a box the cap (a box inside the dome stopped a ship but not a jetpack:
		// Majeric, 2026-12-01: "I can accidentally jump through the top of it")
		g.MeshCollider("Dome Collider", glass);
		g.Collider(centre + Vector3.up * (heights[last] + 0.15f), new Vector3(radii[last] * 1.5f, 0.4f, radii[last] * 1.5f));
	}

	// ---- getting about

	/// A straight stair from a landing's edge (top: the middle of its top step's back edge) down the way given, width
	/// wide, dropping drop at 30 degrees: drawn steps, white stringers, and a smooth ramp to walk on
	private void Stair(Group g, Vector3 top, Vector3 down, float width, float drop)
	{
		Vector3 right = Vector3.Cross(Vector3.up, down).normalized;
		float run = drop / Mathf.Tan(30 * Mathf.Deg2Rad);
		int steps = Mathf.CeilToInt(drop / 0.2f);
		float rise = drop / steps;
		float tread = run / steps;
		Quaternion turn = Quaternion.LookRotation(down, Vector3.up);
		Kit treads = g.K("Stair", _m.Floor);
		Kit sides = g.K("Walls", _m.White);
		for (int k = 0; k < steps; k++)
		{
			float y = -rise * (k + 1);
			Vector3 c = top + down * (tread * (k + 0.5f)) + Vector3.up * (y - 0.15f);
			Bx(treads, c, new Vector3(width, 0.3f, tread + 0.02f), turn);
		}
		Vector3 foot = top + down * run - Vector3.up * drop;
		foreach (float s in new[] { -1f, 1f })
		{
			Vector3 off = right * (s * (width / 2 + 0.06f));
			Vector3 a = top + off - Vector3.up * 0.2f;
			Vector3 b = foot + off - Vector3.up * 0.2f;
			Quaternion slope = Quaternion.LookRotation(b - a, Vector3.up);
			Bx(sides, (a + b) / 2, new Vector3(0.12f, 0.7f, (b - a).magnitude), slope);
		}

		// The ramp: its top through the nosings, so it meets the landing and the floor below flush. Half a riser lower,
		// through the steps' middles, its top began 10 cm under the landing, whose edge then stood into the astronaut
		// stepping on or off the stair and stopped them (Majeric, 2026-12-01: "walk down the stairs, I am stopped")
		Vector3 from = top;
		Vector3 to = foot;
		Vector3 slopeDir = (to - from).normalized;
		Vector3 normal = Vector3.Cross(slopeDir, right).normalized;
		if (Vector3.Dot(normal, Vector3.up) < 0)
		{
			normal = -normal;
		}
		g.Collider((from + to) / 2 - normal * 0.1f, new Vector3(width, 0.2f, (to - from).magnitude), Quaternion.LookRotation(slopeDir, normal));
	}

	/// A cyan railing from a to b (feet of its posts), with a collider so nobody steps over it
	private void Rail(Group g, Vector3 a, Vector3 b, float height = 1.05f)
	{
		Kit rail = g.K("Railings", _m.Railing);
		Vector3 up = Vector3.up * height;
		Strut(rail, a + up, b + up, 0.04f);
		Strut(rail, a + up * 0.5f, b + up * 0.5f, 0.02f);
		float length = (b - a).magnitude;
		int posts = Mathf.Max(1, Mathf.CeilToInt(length / 1.5f));
		for (int i = 0; i <= posts; i++)
		{
			Vector3 p = Vector3.Lerp(a, b, (float)i / posts);
			Strut(rail, p, p + up, 0.03f);
		}
		Vector3 along = b - a;
		Vector3 flat = Vector3.ProjectOnPlane(along, Vector3.up);
		if (flat.sqrMagnitude < 1e-4f)
		{
			return;
		}
		// Along the rail, sloping with it on a stair, from 0.3 m over its foot to its top: upright, a stair's rail stood as
		// a wall from the floor below to over its top, an unseen wall beside and under the stair; from its foot, its
		// tilted end poked a low corner out onto the landing
		Vector3 side = Vector3.Cross(Vector3.up, flat).normalized;
		bool sloped = Mathf.Abs(along.y) > 0.01f;
		g.Collider((a + b) / 2 + Vector3.up * (sloped ? 0.75f : 0.6f), new Vector3(0.1f, sloped ? 0.9f : 1.2f, along.magnitude), Quaternion.LookRotation(along, Vector3.Cross(along, side)));
	}

	/// A lamp in a ceiling: a round glowing fitting and a real light just under it
	private void CeilingLamp(Group g, Vector3 at, bool warm, float range, float intensity)
	{
		Prism(g.K("Lamps", warm ? _m.WarmLamp : _m.CoolLamp), at - Vector3.up * 0.1f, 0.32f, 0.26f, 0.1f, 8);
		Prism(g.K(warm ? "Walls" : "Hull Trim", warm ? _m.White : _m.SteelDark), at - Vector3.up * 0.02f, 0.38f, 0.38f, 0.02f, 8);
		Lamp(g, "Lamp", at - Vector3.up * 0.3f, warm ? WarmLight : CoolLight, range, intensity, _roomLamps);
	}

	/// A real light, kept in a list that switches it
	private Light Lamp(Group g, string name, Vector3 at, Color colour, float range, float intensity, List<Light> list)
	{
		GameObject go = new GameObject($"{name} {list.Count + 1}") { layer = gameObject.layer };
		go.transform.SetParent(g.Root, false);
		go.transform.localPosition = at;
		Light light = go.AddComponent<Light>();
		light.type = LightType.Point;
		light.color = colour;
		light.range = range;
		light.intensity = intensity;
		light.shadows = LightShadows.None;
		light.enabled = false;
		list.Add(light);
		return light;
	}
}
