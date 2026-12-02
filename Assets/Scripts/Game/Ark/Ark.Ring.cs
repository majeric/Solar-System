using UnityEngine;
using Kit = SpaceElevator.Kit;

/// The Ark's ring, which turns about the spine (ArkRing): the hub round the spine's corridor, where the corridor stops
/// and you float out into it; a spoke from the hub out to each of six pods, a shaft with windows and a ladder's rungs
/// down which the turning air lets you settle gently; the pods 80 m out, their floors facing the spine; and tubes with
/// windows joining each pod to the next, so the ring can be walked all the way round. Each pod is built in its own
/// space (y up towards the spine, z along it, x round the ring), its floor at y = 0.
///
/// The pods, one of each kind of place the people needed (Majeric, 2026-12-01: every pod explorable): the garden under
/// a glass roof (the hero), the sleepers' hall of cryo berths, the commons where they ate, the cabins, the infirmary and
/// the seed vault. Left tidy and empty, as everything they left was.
public partial class Ark
{
	private enum PodKind
	{
		Garden,
		Sleepers,
		Commons,
		Cabins,
		Infirmary,
		SeedVault
	}

	private static readonly PodKind[] Pods = { PodKind.Garden, PodKind.Sleepers, PodKind.Commons, PodKind.Cabins, PodKind.Infirmary, PodKind.SeedVault };

	/// The hub's faces: twelve round it, a spoke out through every other one
	private const int HubSides = 12;
	/// How far from the pod's middle a tube's door is (x), and the tube's inside
	private const float TubeHalfWidth = 1.2f, TubeHeight = 2.8f;

	/// The rings, fore to aft, each turning the other way from the one before; each holds one pod of every kind, the
	/// order turned on by one from ring to ring so the gardens don't line up
	private void BuildRing()
	{
		for (int r = 0; r < RingZs.Length; r++)
		{
			GameObject go = new GameObject($"Ring {r + 1}") { layer = gameObject.layer };
			go.transform.SetParent(transform, false);
			ArkRing arkRing = go.AddComponent<ArkRing>();
			if (_body)
			{
				arkRing.Setup(this, r % 2 == 0 ? 1 : -1);
			}
			_rings.Add(arkRing);
			Transform ring = go.transform;
			float z = RingZs[r];
			Hub(ring, z);
			for (int i = 0; i < Pods.Length; i++)
			{
				PodKind kind = Pods[(i + r) % Pods.Length];
				float angle = i * 2 * Mathf.PI / Pods.Length;
				Transform pod = PodFrame(ring, $"Pod {i + 1}: {PodName(kind)}", angle, z);
				Spoke(arkRing, pod, i + 1);
				Pod(pod, kind, r * Pods.Length + i);
				Tube(ring, i, angle, angle + 2 * Mathf.PI / Pods.Length, z);
			}
		}
	}

	private static string PodName(PodKind kind) => kind switch
	{
		PodKind.Garden => "Garden",
		PodKind.Sleepers => "Sleepers' Hall",
		PodKind.Commons => "Commons",
		PodKind.Cabins => "Cabins",
		PodKind.Infirmary => "Infirmary",
		_ => "Seed Vault"
	};

	/// A pod's space: its floor's middle FloorRadius out at angle round the spine, y towards the spine, z along it
	private Transform PodFrame(Transform ring, string name, float angle, float z)
	{
		Vector3 radial = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0);
		Transform frame = new GameObject(name) { layer = gameObject.layer }.transform;
		frame.SetParent(ring, false);
		frame.localPosition = radial * FloorRadius + Vector3.forward * z;
		frame.localRotation = Quaternion.LookRotation(Vector3.forward, -radial);
		return frame;
	}

	/// The hub: a twelve-sided drum round the spine, open to the corridor's gap through holes in its end walls, with a
	/// doorway out to each spoke
	private void Hub(Transform ring, float z0)
	{
		Part p = new Part(this, "Hub", ring);
		float south = z0 - PodDepth / 2;
		float north = z0 + PodDepth / 2;
		float apothem = HubRadius * Mathf.Cos(Mathf.PI / HubSides);
		float side = 2 * HubRadius * Mathf.Sin(Mathf.PI / HubSides);
		for (int k = 0; k < HubSides; k++)
		{
			float a = k * 2 * Mathf.PI / HubSides;
			Vector3 d = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0);
			Vector3 t = new Vector3(-Mathf.Sin(a), Mathf.Cos(a), 0);
			Vector3 o = d * apothem - t * (side / 2) + Vector3.forward * south;
			Hole[] holes = k % 2 == 0 ? new[] { Gap(side / 2 - SpokeHalf, side / 2 + SpokeHalf, PodDepth / 2 - SpokeHalf, PodDepth / 2 + SpokeHalf) } : new Hole[0];
			Wall(p, o, t, Vector3.forward, d, side, PodDepth, _m.White, holes);
			if (k % 2 == 1)
			{
				Lamp(p, d * (apothem - 0.4f) + Vector3.forward * z0, CoolLight, 10, 0.7f);
				Bx(p.K("Lamps", _m.CoolLamp), d * (apothem - 0.03f) + Vector3.forward * z0, new Vector3(0.6f, 0.6f, 0.06f), Quaternion.LookRotation(d, Vector3.forward));
			}
		}

		// The end walls: rings from just clear of the corridor's skin out to the drum, each a solid slab with a collider
		foreach ((float z, float facing) in new[] { (south - T, -1f), (north, 1f) })
		{
			Kit slab = new Kit();
			float inner = 2.4f;
			float outer = HubRadius / Mathf.Cos(Mathf.PI / HubSides) + T;
			Vector3 c0 = new Vector3(0, 0, z);
			Vector3 c1 = new Vector3(0, 0, z + T);
			slab.Ring(c0, Vector3.right, Vector3.up, inner, outer, 24, Vector3.back);
			slab.Ring(c1, Vector3.right, Vector3.up, inner, outer, 24, Vector3.forward);
			slab.Frustum(c0, c1, outer, outer, 24, Vector3.up, false);
			Kit lining = new Kit();
			lining.Frustum(c0, c1, inner, inner, 24, Vector3.up, false);
			// (the lining's faces point outward from the spine: flipped so they face into the hole)
			for (int i = 0; i < lining.N.Count; i++)
			{
				lining.N[i] = -lining.N[i];
			}
			for (int i = 0; i < lining.T.Count; i += 3)
			{
				(lining.T[i + 1], lining.T[i + 2]) = (lining.T[i + 2], lining.T[i + 1]);
			}
			AppendKit(slab, lining);
			AppendKit(p.K("Walls", _m.White), slab);
			p.MeshCollider(facing < 0 ? "Aft End Wall Collider" : "Fore End Wall Collider", slab);
		}
		p.Flush();
	}

	private static void AppendKit(Kit into, Kit from)
	{
		int start = into.V.Count;
		into.V.AddRange(from.V);
		into.N.AddRange(from.N);
		foreach (int i in from.T)
		{
			into.T.Add(start + i);
		}
	}

	/// A spoke: a square shaft from the pod's ceiling up to the hub, windows fore and aft, lamps, and a ladder up one side
	/// from the pod's floor to the hub that can be climbed (ArkLadder)
	private void Spoke(ArkRing ring, Transform pod, int number)
	{
		Part p = new Part(this, $"Spoke {number}", pod);
		float hubFace = FloorRadius - HubRadius * Mathf.Cos(Mathf.PI / HubSides);
		float y0 = PodHeight;
		float h = hubFace - y0;
		float w = 2 * SpokeHalf;
		System.Collections.Generic.List<Hole> windows = new System.Collections.Generic.List<Hole>();
		for (float y = 4; y + 3 < h - 2; y += 9)
		{
			windows.Add(Pane(0.3f, w - 0.3f, y, y + 3));
		}
		Wall(p, new Vector3(SpokeHalf, y0, -SpokeHalf - T), Vector3.forward, Vector3.up, Vector3.right, w + 2 * T, h, _m.White);
		Wall(p, new Vector3(-SpokeHalf, y0, -SpokeHalf - T), Vector3.forward, Vector3.up, Vector3.left, w + 2 * T, h, _m.White);
		Wall(p, new Vector3(-SpokeHalf, y0, SpokeHalf), Vector3.right, Vector3.up, Vector3.forward, w, h, _m.White, windows.ToArray());
		Wall(p, new Vector3(-SpokeHalf, y0, -SpokeHalf), Vector3.right, Vector3.up, Vector3.back, w, h, _m.White, windows.ToArray());
		// The ladder: rails from the floor to the hub on the spoke's forward wall, so in the pod it stands at the walk's
		// edge between the doors (walking along the walk passes it; walking at it takes hold), cyan rungs between
		const float rails = 0.3f;
		float z = SpokeHalf - 0.14f;
		Kit rail = p.K("Ladder Rails", _m.White);
		Kit rungs = p.K("Rungs", _m.Railing);
		foreach (float s in new[] { -rails, rails })
		{
			Strut(rail, new Vector3(s, 0, z), new Vector3(s, hubFace, z), 0.035f);
		}
		for (float y = 0.35f; y < hubFace - 0.2f; y += 0.35f)
		{
			Strut(rungs, new Vector3(-rails, y, z), new Vector3(rails, y, z), 0.02f);
		}
		// Its frame: across the rungs round the ring, up towards the hub, out away from the wall (aft)
		GameObject go = new GameObject("Ladder") { layer = gameObject.layer };
		go.transform.SetParent(p.Root, false);
		go.transform.localPosition = new Vector3(0, hubFace, z);
		go.transform.localRotation = Quaternion.identity;
		ArkLadder ladder = go.AddComponent<ArkLadder>();
		Transform frame = ring.transform;
		ladder.Setup(ring, frame.InverseTransformPoint(go.transform.position), Quaternion.Inverse(frame.rotation) * go.transform.rotation, hubFace);
		for (float y = y0 + 12; y < hubFace - 4; y += 20)
		{
			Lamp(p, new Vector3(SpokeHalf - 0.4f, y, 0), CoolLight, 12, 0.7f);
			Bx(p.K("Lamps", _m.CoolLamp), new Vector3(SpokeHalf - 0.03f, y, 0), new Vector3(0.06f, 0.6f, 0.6f));
		}
		p.Flush();
	}

	/// A pod: a room with windows fore and aft, a door each side to the tubes, the spoke's opening in the middle of its
	/// ceiling, and what its kind holds
	private void Pod(Transform frame, PodKind kind, int index)
	{
		Part p = new Part(this, "Room", frame);
		Vector3 min = new Vector3(-PodWidth / 2, 0, -PodDepth / 2);
		Vector3 max = new Vector3(PodWidth / 2, PodHeight, PodDepth / 2);
		float cw = PodWidth + 2 * T;
		float cd = PodDepth + 2 * T;
		Hole spoke = Gap(cw / 2 - SpokeHalf, cw / 2 + SpokeHalf, cd / 2 - SpokeHalf, cd / 2 + SpokeHalf);
		Hole[] ceiling = kind == PodKind.Garden
			? new[]
			{
				spoke,
				Pane(1.5f, cw - 1.5f, 1.5f, cd / 2 - SpokeHalf - 0.4f),
				Pane(1.5f, cw - 1.5f, cd / 2 + SpokeHalf + 0.4f, cd - 1.5f),
				Pane(1.5f, cw / 2 - SpokeHalf - 0.4f, cd / 2 - SpokeHalf - 0.4f, cd / 2 + SpokeHalf + 0.4f),
				Pane(cw / 2 + SpokeHalf + 0.4f, cw - 1.5f, cd / 2 - SpokeHalf - 0.4f, cd / 2 + SpokeHalf + 0.4f)
			}
			: new[] { spoke };
		Hole[] door = { Gap(PodDepth / 2 - TubeHalfWidth, PodDepth / 2 + TubeHalfWidth, 0, DoorTop) };
		Hole[] windows = { Pane(2, cw - 2, 1.2f, 4.2f) };
		Room(p, min, max, _m.Floor, _m.White, null, ceiling, door, door, windows, windows);

		// Lamps over each half, out of the spoke's way
		foreach (float x in new[] { -7f, 7f })
		{
			foreach (float z in new[] { -4.5f, 4.5f })
			{
				CeilingLamp(p, new Vector3(x, PodHeight, z), Vector3.down, kind != PodKind.Infirmary, 11, 0.9f);
			}
		}
		// A cyan ring round the spoke's foot: where to look up for the way out
		Kit cyan = p.K("Railings", _m.Railing);
		foreach (float s in new[] { -1f, 1f })
		{
			Strut(cyan, new Vector3(-SpokeHalf, PodHeight - 0.05f, s * SpokeHalf), new Vector3(SpokeHalf, PodHeight - 0.05f, s * SpokeHalf), 0.04f);
			Strut(cyan, new Vector3(s * SpokeHalf, PodHeight - 0.05f, -SpokeHalf), new Vector3(s * SpokeHalf, PodHeight - 0.05f, SpokeHalf), 0.04f);
		}

		switch (kind)
		{
			case PodKind.Garden:
				Garden(p, index);
				break;
			case PodKind.Sleepers:
				Sleepers(p);
				break;
			case PodKind.Commons:
				Commons(p, index);
				break;
			case PodKind.Cabins:
				Cabins(p);
				break;
			case PodKind.Infirmary:
				Infirmary(p);
				break;
			default:
				SeedVault(p);
				break;
		}
		p.Flush();
	}

	/// The garden, the ark's hero: under its glass roof, with the spine and the stars wheeling over it, beds of planting
	/// and trees either side of the path between the doors, and an old tree in a round bed by the forward windows
	private void Garden(Part p, int seed)
	{
		foreach (float s in new[] { -1f, 1f })
		{
			for (int i = 0; i < 3; i++)
			{
				float x = -8 + i * 8;
				// (the old tree stands where the aft row's first bed would)
				if (s < 0 && i == 0)
				{
					continue;
				}
				Planter(p, new Vector3(x, 0, s * 4.8f), new Vector3(5.2f, 0.6f, 2.4f), seed * 17 + i + (s > 0 ? 3 : 0));
				Tree(p, new Vector3(x - 1.4f, 0.6f, s * 4.8f), 3.2f, 1.1f, i % 2 == 0 ? _m.Leaf : _m.LeafDeep, seed * 31 + i * 2 + (s > 0 ? 1 : 0));
				Tree(p, new Vector3(x + 1.6f, 0.6f, s * 4.8f), 2.8f, 0.95f, i % 2 == 1 ? _m.Leaf : _m.LeafDeep, seed * 37 + i * 2 + (s > 0 ? 1 : 0));
			}
		}
		// The old tree: a broad canopy nearly to the glass, in a round white bed, with a bench facing it
		Vector3 foot = new Vector3(-8, 0, -4.6f);
		Pipe(p.K("Planters", _m.White), foot, foot + Vector3.up * 0.5f, 1.6f, 1.6f, 12);
		Bx(p.K("Soil", _m.Soil), foot + Vector3.up * 0.505f, new Vector3(2.2f, 0.01f, 2.2f));
		p.Collider(foot + Vector3.up * 0.25f, new Vector3(3.0f, 0.5f, 3.0f));
		Tree(p, foot + Vector3.up * 0.5f, 5.0f, 2.3f, _m.LeafDeep, seed * 101);
		p.Collider(foot + Vector3.up * 2.0f, new Vector3(0.6f, 3, 0.6f));
		Kit wood = p.K("Benches", _m.Wood);
		Solid(p, wood, new Vector3(-8, 0.42f, -2.2f), new Vector3(2.2f, 0.08f, 0.5f));
		Bx(p.K("Planters", _m.White), new Vector3(-8, 0.19f, -2.2f), new Vector3(1.8f, 0.38f, 0.4f));
	}

	/// The sleepers' hall: rows of cryo berths either side of the aisle, every lid open and every berth empty
	private void Sleepers(Part p)
	{
		Kit plinth = p.K("Walls", _m.White);
		Kit shell = p.K("Berths", _m.Hull);
		Kit glass = p.K("Glass", _m.Glass);
		Kit lights = p.K("Berth Lights", _m.Cyan);
		foreach (float s in new[] { -1f, 1f })
		{
			for (int row = 0; row < 2; row++)
			{
				float z = s * (2.6f + row * 2.9f);
				for (float x = -10; x <= 10.1f; x += 2.5f)
				{
					if (Mathf.Abs(x) < 2.6f)
					{
						continue;
					}
					Vector3 foot = new Vector3(x, 0, z);
					Solid(p, plinth, foot + Vector3.up * 0.3f, new Vector3(0.9f, 0.6f, 2.3f));
					Pipe(shell, foot + new Vector3(0, 0.95f, -1.05f), foot + new Vector3(0, 0.95f, 1.05f), 0.42f, 0.42f, 10);
					p.Collider(foot + Vector3.up * 0.95f, new Vector3(0.84f, 0.84f, 2.1f));
					// The lid open, standing up off the berth's far side
					Bx(glass, foot + new Vector3(0.48f, 1.55f, 0), new Vector3(0.04f, 0.9f, 2.0f), Quaternion.Euler(0, 0, -12));
					Bx(lights, foot + new Vector3(0, 0.62f, s * 1.16f), new Vector3(0.5f, 0.06f, 0.02f));
				}
			}
		}
	}

	/// The commons: long tables and benches either side, a serving counter along the forward wall, planters at the ends
	private void Commons(Part p, int seed)
	{
		Kit wood = p.K("Tables", _m.Wood);
		Kit white = p.K("Walls", _m.White);
		foreach (float s in new[] { -1f, 1f })
		{
			foreach (float x in new[] { -6.5f, 6.5f })
			{
				Vector3 c = new Vector3(x, 0, s * 3.4f);
				Solid(p, wood, c + Vector3.up * 0.74f, new Vector3(6, 0.06f, 1.1f));
				Bx(white, c + Vector3.up * 0.36f, new Vector3(5.4f, 0.72f, 0.3f));
				foreach (float b in new[] { -1f, 1f })
				{
					Solid(p, wood, c + new Vector3(0, 0.44f, b * 0.95f), new Vector3(6, 0.06f, 0.4f));
					Bx(white, c + new Vector3(0, 0.2f, b * 0.95f), new Vector3(5.6f, 0.4f, 0.12f));
				}
			}
		}
		Solid(p, white, new Vector3(0, 0.5f, PodDepth / 2 - 0.5f), new Vector3(12, 1, 0.9f));
		Solid(p, wood, new Vector3(0, 1.03f, PodDepth / 2 - 0.5f), new Vector3(12.2f, 0.06f, 1.0f));
		Planter(p, new Vector3(-10.6f, 0, -6.6f), new Vector3(1.6f, 0.7f, 1.6f), seed * 7);
		Planter(p, new Vector3(10.6f, 0, -6.6f), new Vector3(1.6f, 0.7f, 1.6f), seed * 7 + 1);
	}

	/// The cabins: eight small rooms, four each side of the aisle, a bed, a shelf and a lamp in each, their doorways open
	private void Cabins(Part p)
	{
		Kit fabric = p.K("Beds", _m.Fabric);
		Kit wood = p.K("Shelves", _m.Wood);
		foreach (float s in new[] { -1f, 1f })
		{
			float zAisle = s * 1.6f;
			float zBack = s * (PodDepth / 2);
			for (int i = 0; i <= 4; i++)
			{
				float x = -PodWidth / 2 + i * PodWidth / 4;
				if (i > 0 && i < 4)
				{
					// A partition between two cabins
					Solid(p, p.K("Walls", _m.White), new Vector3(x, 1.4f, (zAisle + zBack) / 2), new Vector3(0.12f, 2.8f, Mathf.Abs(zBack - zAisle)));
				}
				if (i == 4)
				{
					break;
				}
				float cx = x + PodWidth / 8;
				if (Mathf.Abs(cx) < SpokeHalf + 1)
				{
					continue;
				}
				// The cabin's front: a wall each side of its doorway
				float front = 6 / 2f;
				foreach (float side in new[] { -1f, 1f })
				{
					Solid(p, p.K("Walls", _m.White), new Vector3(cx + side * (0.6f + (front - 0.6f) / 2), 1.4f, zAisle), new Vector3(front - 0.6f, 2.8f, 0.12f));
				}
				Vector3 bed = new Vector3(cx + 1.4f, 0, (zAisle + zBack) / 2 + s * 1.2f);
				Solid(p, fabric, bed + Vector3.up * 0.25f, new Vector3(1.0f, 0.5f, 2.1f));
				Solid(p, wood, new Vector3(cx - 2.2f, 0.9f, (zAisle + zBack) / 2 + s * 1.5f), new Vector3(0.5f, 1.8f, 1.6f));
			}
		}
	}

	/// The infirmary: beds along both sides, cabinets at the ends, and a scanner's arch over a couch in the middle
	private void Infirmary(Part p)
	{
		Kit white = p.K("Walls", _m.White);
		Kit fabric = p.K("Beds", _m.Fabric);
		Kit steel = p.K("Steel", _m.Steel);
		foreach (float s in new[] { -1f, 1f })
		{
			for (float x = -9; x <= 9.1f; x += 4.5f)
			{
				Vector3 c = new Vector3(x, 0, s * 5.2f);
				Solid(p, steel, c + Vector3.up * 0.3f, new Vector3(1.0f, 0.6f, 2.1f));
				Bx(fabric, c + Vector3.up * 0.66f, new Vector3(0.96f, 0.12f, 2.0f));
			}
			Solid(p, white, new Vector3(s * 11.4f, 1.0f, -5), new Vector3(1, 2, 4));
		}
		Vector3 couch = new Vector3(6, 0, 0);
		// (the couch stands off the aisle's line, between the doors' path and the forward beds)
		couch.z = 2.8f;
		Solid(p, white, couch + Vector3.up * 0.35f, new Vector3(2.2f, 0.7f, 0.9f));
		Kit cyan = p.K("Scanner Lights", _m.Cyan);
		for (int k = 0; k < 12; k++)
		{
			float a0 = Mathf.PI * k / 12;
			float a1 = Mathf.PI * (k + 1) / 12;
			Vector3 e0 = couch + new Vector3(0, 0.4f, 0) + new Vector3(0, Mathf.Sin(a0), Mathf.Cos(a0)) * 1.3f;
			Vector3 e1 = couch + new Vector3(0, 0.4f, 0) + new Vector3(0, Mathf.Sin(a1), Mathf.Cos(a1)) * 1.3f;
			Strut(white, e0, e1, 0.14f);
			Strut(cyan, e0 + Vector3.left * 0.15f, e1 + Vector3.left * 0.15f, 0.02f);
		}
	}

	/// The seed vault: tall cabinets of drawers along the forward and aft walls, a long table and its screen in the middle
	private void SeedVault(Part p)
	{
		Kit steel = p.K("Steel", _m.Steel);
		Kit dark = p.K("Dark Steel", _m.SteelDark);
		Kit screen = p.K("Screens", _m.Screen);
		foreach (float s in new[] { -1f, 1f })
		{
			for (float x = -10.5f; x <= 10.6f; x += 1.5f)
			{
				Vector3 c = new Vector3(x, 0, s * (PodDepth / 2 - 0.45f));
				Solid(p, steel, c + Vector3.up * 1.3f, new Vector3(1.4f, 2.6f, 0.8f));
				for (float y = 0.3f; y < 2.5f; y += 0.42f)
				{
					Bx(dark, c + new Vector3(0, y, -s * 0.41f), new Vector3(1.2f, 0.04f, 0.02f));
				}
			}
		}
		foreach (float x in new[] { -6f, 6f })
		{
			Solid(p, p.K("Walls", _m.White), new Vector3(x, 0.45f, 3.6f), new Vector3(4.5f, 0.9f, 1.2f));
			Bx(screen, new Vector3(x, 1.2f, 3.9f), new Vector3(2.4f, 0.6f, 0.05f), Quaternion.Euler(-15, 180, 0));
		}
	}

	/// The tube from one pod's door round to the next pod's: straight lengths following the ring, windows both sides, a
	/// rib at each bend, a lamp in every other length
	private void Tube(Transform ring, int index, float from, float to, float z)
	{
		Part p = new Part(this, $"Tube {index + 1}", ring);
		float corner = Mathf.Atan2(PodWidth / 2, FloorRadius);
		float radius = Mathf.Sqrt(FloorRadius * FloorRadius + PodWidth * PodWidth / 4);
		float a0 = from + corner;
		float a1 = to - corner;
		const int lengths = 6;
		Kit ribs = p.K("Ribs", _m.Hull);
		for (int j = 0; j < lengths; j++)
		{
			float b0 = Mathf.Lerp(a0, a1, (float)j / lengths);
			float b1 = Mathf.Lerp(a0, a1, (float)(j + 1) / lengths);
			Vector3 p0 = new Vector3(Mathf.Cos(b0), Mathf.Sin(b0), 0) * radius + Vector3.forward * z;
			Vector3 p1 = new Vector3(Mathf.Cos(b1), Mathf.Sin(b1), 0) * radius + Vector3.forward * z;
			Vector3 mid = (p0 + p1) / 2;
			Vector3 up = -new Vector3(mid.x, mid.y, 0).normalized;
			Vector3 along = (p1 - p0).normalized;
			// Overlapping the next length a little at a bend, where the rib covers the join (not at the pods' doors)
			float e0 = j == 0 ? 0 : 0.25f;
			float e1 = j == lengths - 1 ? 0 : 0.25f;
			Vector3 start = p0 - along * e0;
			float length = (p1 - p0).magnitude + e0 + e1;
			Vector3 side = Vector3.forward;
			Wall(p, start - side * (TubeHalfWidth + T), along, side, -up, length, 2 * (TubeHalfWidth + T), _m.Floor);
			Wall(p, start + up * TubeHeight - side * (TubeHalfWidth + T), along, side, up, length, 2 * (TubeHalfWidth + T), _m.White);
			Hole[] glass = { Pane(0.4f, length - 0.4f, 0.9f, 2.3f) };
			Wall(p, start + side * TubeHalfWidth, along, up, side, length, TubeHeight, _m.White, glass);
			Wall(p, start - side * TubeHalfWidth, along, up, -side, length, TubeHeight, _m.White, glass);
			if (j > 0)
			{
				Vector3 w0 = p0 - side * (TubeHalfWidth + 0.3f);
				Vector3 w1 = p0 + side * (TubeHalfWidth + 0.3f);
				Vector3 lift = up * (TubeHeight + 0.3f);
				Vector3 drop = -up * 0.3f;
				Strut(ribs, w0 + drop, w1 + drop, 0.16f);
				Strut(ribs, w0 + lift, w1 + lift, 0.16f);
				Strut(ribs, w0 + drop, w0 + lift, 0.16f);
				Strut(ribs, w1 + drop, w1 + lift, 0.16f);
			}
			if (j % 2 == 1)
			{
				CeilingLamp(p, mid + up * TubeHeight, -up, true, 9, 0.6f);
			}
		}
		p.Flush();
	}
}
