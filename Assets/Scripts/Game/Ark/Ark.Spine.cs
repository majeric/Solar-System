using UnityEngine;
using Kit = SpaceElevator.Kit;

/// The Ark's spine, which doesn't turn: at the bow the dock (the airlock's port at its far end, facing forward) and the
/// bridge behind it; the corridor down the spine's middle, broken only where it passes through the ring's hub; the
/// engine room at the stern. Outside: the corridor's skin and the truss round it, tanks and cargo modules along it,
/// radiators and three engine bells at the stern. Floors are at y = -1.6 throughout (the corridor's own, an octagon
/// round the spine): nobody stands in here, but the rooms read the right way up.
public partial class Ark
{
	private const float SpineFloor = -CorridorRadius;
	/// The corridor's two runs: from the engine room to the hub, and from the hub to the bridge
	private const float EngineRoomFront = -240, BridgeSouth = 262, BridgeNorth = 282;

	/// The spine's lengths between the hubs, aft to fore: the engine room to the aftmost hub, between each pair of hubs,
	/// the foremost hub to the bridge (each hub is where the corridor stops and you float out into a ring)
	private static (float z0, float z1)[] SpineRuns()
	{
		float[] hubs = (float[])RingZs.Clone();
		System.Array.Sort(hubs);
		(float, float)[] runs = new (float, float)[hubs.Length + 1];
		float from = EngineRoomFront;
		for (int i = 0; i < hubs.Length; i++)
		{
			runs[i] = (from, hubs[i] - PodDepth / 2);
			from = hubs[i] + PodDepth / 2;
		}
		runs[hubs.Length] = (from, BridgeSouth);
		return runs;
	}
	/// Half the truss round the corridor, corner to corner across a face (m)
	private const float TrussHalf = 6;
	private const float BridgeHalf = 6, BridgeTop = 3.4f, DockHalf = 2.2f, DockTop = 1.6f;

	private void BuildSpine()
	{
		Transform spine = new GameObject("Spine") { layer = gameObject.layer }.transform;
		spine.SetParent(transform, false);
		Dock(spine);
		Bridge(spine);
		(float z0, float z1)[] runs = SpineRuns();
		for (int i = 0; i < runs.Length; i++)
		{
			Corridor(spine, $"Corridor {i + 1}", runs[i].z0, runs[i].z1);
		}
		EngineRoom(spine);
		Hull(spine);
	}

	/// The dock: a chamber with windows from the bridge forward to the end wall, where the airlock's port is
	private void Dock(Transform spine)
	{
		Part p = new Part(this, "Dock", spine);
		Vector3 min = new Vector3(-DockHalf, SpineFloor, BridgeNorth);
		Vector3 max = new Vector3(DockHalf, DockTop, BowZ);
		float length = BowZ - BridgeNorth;
		Hole[] side = { Pane(1.5f, length - 1.5f, 0.9f, 2.6f) };
		Room(p, min, max, _m.Floor, _m.White, null, null, side, side, null, null);

		// The end wall, with the round opening the collar slides out through
		float axis = SpineFloor + AirlockPort.FloorBelowAxis;
		Vector3 wallCentre = new Vector3(0, axis, BowZ);
		Kit white = p.K("Walls", _m.White);
		Kit solid = new Kit();
		SpaceElevator.RoundHoledWall(white, wallCentre, Vector3.right, Vector3.up, Vector3.forward, DockHalf + T, AirlockPort.FloorBelowAxis, DockTop - axis, AirlockPort.OpeningRadius, 0.1f, AirlockPort.FlangeSides);
		SpaceElevator.RoundHoledWall(solid, wallCentre, Vector3.right, Vector3.up, Vector3.forward, DockHalf + T, AirlockPort.FloorBelowAxis, DockTop - axis, AirlockPort.OpeningRadius, 0.1f);
		p.MeshCollider("End Wall Collider", solid);
		Handrails(p, BridgeNorth + 0.5f, BowZ - 0.5f, DockHalf, SpineFloor + 1.1f);
		CeilingLamp(p, new Vector3(0, DockTop, (BridgeNorth + BowZ) / 2), Vector3.down, true, 12, 1);

		// The port, facing forward out of the bow (not in a preview, which has no body to dock to)
		if (_body)
		{
			GameObject go = new GameObject("Airlock Port") { layer = gameObject.layer };
			go.transform.SetParent(p.Root, false);
			go.transform.localPosition = wallCentre;
			go.transform.localRotation = Quaternion.identity;
			Port = go.AddComponent<AirlockPort>();
			Port.portName = "The Ark's airlock";
			Port.Setup(this, wallCentre, Quaternion.identity, _m.White, _m.Glass, _m.SteelDark);
		}
		_airBoxes.Add(((min + max) / 2, (max - min) / 2));
		p.Flush();
	}

	/// The bridge: a wide room with windows all round and over it, its desks facing forward, a seat at each
	private void Bridge(Transform spine)
	{
		Part p = new Part(this, "Bridge", spine);
		Vector3 min = new Vector3(-BridgeHalf, SpineFloor, BridgeSouth);
		Vector3 max = new Vector3(BridgeHalf, BridgeTop, BridgeNorth);
		float width = 2 * BridgeHalf + 2 * T;
		float height = BridgeTop - SpineFloor;
		float depth = BridgeNorth - BridgeSouth;
		Hole[] sides = { Pane(1, depth - 1, 1, height - 0.6f) };
		// Forward: windows either side of the door to the dock; aft: the corridor's opening
		Hole[] north = { Pane(0.8f, BridgeHalf + T - DockHalf - 0.4f, 1, height - 0.6f), Gap(BridgeHalf + T - 1.2f, BridgeHalf + T + 1.2f, 0, DoorTop), Pane(BridgeHalf + T + DockHalf + 0.4f, width - 0.8f, 1, height - 0.6f) };
		Hole[] south = { Gap(BridgeHalf + T - 1.3f, BridgeHalf + T + 1.3f, 0.3f, 0.3f + 2.6f) };
		Hole[] roof = { Pane(1.2f, width - 1.2f, 2, depth - 2) };
		Room(p, min, max, _m.Floor, _m.White, null, roof, sides, sides, south, north);

		// The desks: a curve of three facing forward, a seat behind each, and the captain's seat behind them
		Kit desk = p.K("Desks", _m.White);
		Kit screens = p.K("Screens", _m.Screen);
		Kit seats = p.K("Seats", _m.Fabric);
		for (int i = -1; i <= 1; i++)
		{
			float x = i * 3.4f;
			float z = BridgeNorth - 3.2f + Mathf.Abs(i) * 0.9f;
			Quaternion facing = Quaternion.Euler(0, -i * 18, 0);
			Vector3 foot = new Vector3(x, SpineFloor, z);
			Solid(p, desk, foot + facing * new Vector3(0, 0.45f, 0), new Vector3(2.6f, 0.9f, 0.8f), facing);
			Bx(screens, foot + facing * new Vector3(0, 1.25f, 0.25f), new Vector3(2.2f, 0.7f, 0.05f), facing * Quaternion.Euler(-15, 0, 0));
			Seat(p, seats, foot + facing * new Vector3(0, 0, -1.3f), facing);
		}
		Seat(p, seats, new Vector3(0, SpineFloor, BridgeSouth + 6), Quaternion.identity);
		Handrails(p, BridgeSouth + 1, BridgeNorth - 5, BridgeHalf, SpineFloor + 1.1f);
		CeilingLamp(p, new Vector3(-3, BridgeTop, BridgeSouth + 4), Vector3.down, true, 14, 1.2f);
		CeilingLamp(p, new Vector3(3, BridgeTop, BridgeSouth + 4), Vector3.down, true, 14, 1.2f);
		_airBoxes.Add(((min + max) / 2, (max - min) / 2));
		p.Flush();
	}

	/// A seat (its foot on the floor, facing forward along facing)
	private static void Seat(Part p, Kit kit, Vector3 foot, Quaternion facing)
	{
		Solid(p, kit, foot + facing * new Vector3(0, 0.45f, 0), new Vector3(0.6f, 0.12f, 0.6f), facing);
		Solid(p, kit, foot + facing * new Vector3(0, 0.85f, -0.27f), new Vector3(0.6f, 0.7f, 0.1f), facing);
		Bx(kit, foot + facing * new Vector3(0, 0.2f, 0), new Vector3(0.12f, 0.4f, 0.12f), facing);
	}

	/// Cyan handrails along both sides of a room or corridor, for pulling yourself along without weight
	private void Handrails(Part p, float z0, float z1, float half, float y)
	{
		Kit rail = p.K("Handrails", _m.Railing);
		foreach (float s in new[] { -1f, 1f })
		{
			Strut(rail, new Vector3(s * (half - 0.08f), y, z0), new Vector3(s * (half - 0.08f), y, z1), 0.035f);
		}
	}

	/// The spine's corridor from z0 to z1: an octagon round the spine, portholes along both sides, lamps overhead
	private void Corridor(Transform spine, string name, float z0, float z1)
	{
		Part p = new Part(this, name, spine);
		float length = z1 - z0;
		float halfSide = CorridorRadius * Mathf.Tan(Mathf.PI / 8);
		for (int k = 0; k < 8; k++)
		{
			float a = -Mathf.PI / 2 + k * Mathf.PI / 4;
			Vector3 d = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0);
			Vector3 t = new Vector3(-Mathf.Sin(a), Mathf.Cos(a), 0);
			Vector3 o = d * CorridorRadius - t * halfSide + Vector3.forward * z0;
			bool side = k == 2 || k == 6;
			System.Collections.Generic.List<Hole> holes = new System.Collections.Generic.List<Hole>();
			if (side)
			{
				for (float s = 10; s + 1.2f < length - 2; s += 20)
				{
					holes.Add(Pane(s, s + 1.2f, 0.12f, 2 * halfSide - 0.12f));
				}
			}
			Wall(p, o, Vector3.forward, t, d, length, 2 * halfSide, k == 0 ? _m.Floor : _m.White, holes.ToArray());
		}
		Kit rail = p.K("Handrails", _m.Railing);
		foreach (float s in new[] { -1f, 1f })
		{
			float y = 0.2f;
			Strut(rail, new Vector3(s * (CorridorRadius - 0.1f), y, z0 + 0.5f), new Vector3(s * (CorridorRadius - 0.1f), y, z1 - 0.5f), 0.035f);
		}
		// Ribs every 10 m, and a lamp under every third
		Kit ribs = p.K("Ribs", _m.Hull);
		int n = 0;
		for (float z = z0 + 5; z < z1 - 2; z += 10, n++)
		{
			for (int k = 0; k < 8; k++)
			{
				float a0 = -Mathf.PI / 2 + (k - 0.5f) * Mathf.PI / 4;
				float a1 = a0 + Mathf.PI / 4;
				float r = CorridorRadius / Mathf.Cos(Mathf.PI / 8) - 0.02f;
				Strut(ribs, new Vector3(Mathf.Cos(a0), Mathf.Sin(a0), 0) * r + Vector3.forward * z, new Vector3(Mathf.Cos(a1), Mathf.Sin(a1), 0) * r + Vector3.forward * z, 0.06f);
			}
			if (n % 3 == 1)
			{
				CeilingLamp(p, new Vector3(0, CorridorRadius, z + 5), Vector3.down, false, 12, 0.8f);
			}
		}
		_airBoxes.Add((new Vector3(0, 0, (z0 + z1) / 2), new Vector3(CorridorRadius, CorridorRadius, length / 2)));
		p.Flush();
	}

	/// The engine room at the stern: the reactor's drum in the middle, consoles along the walls, pipes overhead
	private void EngineRoom(Transform spine)
	{
		Part p = new Part(this, "Engine Room", spine);
		const float half = 7, top = 5.4f, back = -262;
		Vector3 min = new Vector3(-half, SpineFloor, back);
		Vector3 max = new Vector3(half, top, EngineRoomFront);
		float width = 2 * half + 2 * T;
		float height = top - SpineFloor;
		float depth = EngineRoomFront - back;
		Hole[] north = { Gap(half + T - 1.3f, half + T + 1.3f, 0.3f, 2.9f) };
		Hole[] sides = { Pane(2, depth - 2, 2.2f, 3.4f) };
		Room(p, min, max, _m.Floor, _m.Steel, null, null, sides, sides, new Hole[0], north);

		Vector3 core = new Vector3(0, SpineFloor, (back + EngineRoomFront) / 2);
		Kit steel = p.K("Steel", _m.Steel);
		Kit copper = p.K("Copper", _m.Copper);
		Pipe(steel, core, core + Vector3.up * (height - 0.4f), 2.2f, 2.2f, 16);
		p.Collider(core + Vector3.up * (height / 2 - 0.2f), new Vector3(3.6f, height - 0.4f, 3.6f));
		for (float y = 0.8f; y < height - 0.6f; y += 1.4f)
		{
			Pipe(copper, core + Vector3.up * y, core + Vector3.up * (y + 0.25f), 2.3f, 2.3f, 16);
		}
		Kit consoles = p.K("Dark Steel", _m.SteelDark);
		Kit screens = p.K("Screens", _m.Screen);
		foreach (float s in new[] { -1f, 1f })
		{
			for (int i = 0; i < 3; i++)
			{
				float z = back + 4 + i * 6;
				Quaternion facing = Quaternion.Euler(0, s > 0 ? -90 : 90, 0);
				Vector3 foot = new Vector3(s * (half - 0.6f), SpineFloor, z);
				Solid(p, consoles, foot + Vector3.up * 0.5f, new Vector3(1.0f, 1.0f, 2.4f));
				Bx(screens, foot + new Vector3(-s * 0.3f, 1.35f, 0), new Vector3(2.0f, 0.7f, 0.05f), facing);
			}
			Strut(copper, new Vector3(s * 3.5f, top - 0.5f, back + 1), new Vector3(s * 3.5f, top - 0.5f, EngineRoomFront - 1), 0.18f);
		}
		Handrails(p, back + 1, EngineRoomFront - 1, half, SpineFloor + 1.1f);
		CeilingLamp(p, new Vector3(-4, top, core.z), Vector3.down, false, 14, 1.1f);
		CeilingLamp(p, new Vector3(4, top, core.z), Vector3.down, false, 14, 1.1f);
		_airBoxes.Add(((min + max) / 2, (max - min) / 2));
		p.Flush();
	}

	/// Outside the spine: the corridor's skin and the truss round it, tanks, cargo modules, radiators and the engines
	/// A collar where the corridor meets a hub (Majeric, 2026-12-02: "get rid of these gaps into space"): the hub's end
	/// wall turns with its ring, so its hole is round and wider than the corridor and its skin, which left a ring of open
	/// sky round the corridor's mouth. This octagonal slab stands on the spine just outside the end wall, from inside the
	/// corridor's walls out past the hole's edge, and closes it. face is the side the hub is on (+1 fore, -1 aft); hubSide
	/// is its face nearest the end wall
	private static void Collar(Part p, Kit hull, float hubSide, float face)
	{
		float inner = (CorridorRadius + 0.05f) / Mathf.Cos(Mathf.PI / 8);
		const float outer = 2.8f;
		Vector3 e = new Vector3(Mathf.Cos(Mathf.PI / 8), Mathf.Sin(Mathf.PI / 8), 0);
		Vector3 n = new Vector3(-e.y, e.x, 0);
		Vector3 near = new Vector3(0, 0, hubSide);
		Vector3 far = new Vector3(0, 0, hubSide - face * T);
		Kit slab = new Kit();
		slab.Ring(near, e, n, inner, outer, 8, Vector3.forward * face);
		slab.Ring(far, e, n, inner, outer, 8, Vector3.back * face);
		slab.Frustum(near, far, outer, outer, 8, e, false);
		AppendKit(hull, slab);
		p.MeshCollider("Hub Collar Collider", slab);
	}

	private void Hull(Transform spine)
	{
		Part p = new Part(this, "Hull", spine);
		Kit hull = p.K("Hull", _m.Hull);
		Kit steel = p.K("Steel", _m.Steel);
		Kit dark = p.K("Dark Steel", _m.SteelDark);
		Kit panels = p.K("Radiators", _m.Panel);
		Vector3 up = Vector3.up;

		// The corridor's skin, open at its ends, and the truss round it, both stopping short of the hub
		foreach ((float r0, float r1) in SpineRuns())
		{
			float z0 = r0 == EngineRoomFront ? r0 : r0 + T;
			float z1 = r1 == BridgeSouth ? r1 : r1 - T;
			hull.Frustum(new Vector3(0, 0, z0), new Vector3(0, 0, z1), 2.25f, 2.25f, 8, up, false);
			if (r0 != EngineRoomFront)
			{
				Collar(p, hull, r0 + T + 0.02f, -1);
			}
			if (r1 != BridgeSouth)
			{
				Collar(p, hull, r1 - T - 0.02f, 1);
			}
			float t0 = z0 + 0.5f;
			float t1 = z1 - 0.5f;
			Vector3[] corners = { new(TrussHalf, TrussHalf, 0), new(-TrussHalf, TrussHalf, 0), new(-TrussHalf, -TrussHalf, 0), new(TrussHalf, -TrussHalf, 0) };
			foreach (Vector3 c in corners)
			{
				Strut(steel, c + Vector3.forward * t0, c + Vector3.forward * t1, 0.35f);
			}
			int bay = 0;
			for (float z = t0; z + 12 <= t1; z += 12, bay++)
			{
				for (int i = 0; i < 4; i++)
				{
					Vector3 a = corners[i];
					Vector3 b = corners[(i + 1) % 4];
					Strut(steel, a + Vector3.forward * z, b + Vector3.forward * z, 0.2f);
					Strut(steel, (bay % 2 == 0 ? a : b) + Vector3.forward * z, (bay % 2 == 0 ? b : a) + Vector3.forward * (z + 12), 0.14f);
				}
			}
		}

		// Spherical tanks ahead of the middle, long tanks either side of it and at the stern, cargo modules forward
		for (int k = 0; k < 6; k++)
		{
			float a = k * Mathf.PI / 3 + Mathf.PI / 6;
			Vector3 d = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0);
			foreach (float z in new[] { 38f, 64f })
			{
				Vector3 c = d * 15 + Vector3.forward * z;
				Ball(hull, c, 6, Vector3.forward);
				Strut(steel, c - d * 5.6f, d * (TrussHalf * 1.2f) + Vector3.forward * z, 0.3f);
				p.Collider(c, Vector3.one * 8.6f, Quaternion.LookRotation(Vector3.forward, d));
			}
			Vector3 l = d * 12.5f;
			Pipe(hull, l + Vector3.forward * -90, l + Vector3.forward * 20, 4, 4, 12);
			p.Collider(l + Vector3.forward * -35, new Vector3(7, 7, 110), Quaternion.LookRotation(Vector3.forward, d));
		}
		for (int k = 0; k < 8; k++)
		{
			float a = k * Mathf.PI / 4 + Mathf.PI / 8;
			Vector3 l = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0) * 8;
			Pipe(dark, l + Vector3.forward * -210, l + Vector3.forward * -120, 2.8f, 2.8f, 10);
			p.Collider(l + Vector3.forward * -165, new Vector3(5, 5, 90), Quaternion.LookRotation(Vector3.forward, l));
		}
		for (int k = 0; k < 4; k++)
		{
			float a = k * Mathf.PI / 2 + Mathf.PI / 4;
			Vector3 d = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0);
			Vector3 c = d * 13 + Vector3.forward * 224;
			Quaternion turn = Quaternion.LookRotation(Vector3.forward, d);
			Solid(p, hull, c, new Vector3(9, 9, 60), turn);
			Bx(p.K("Glass", _m.Glass), c + d * 4.52f, new Vector3(1.2f, 0.02f, 50), turn);
		}

		// Radiators: four broad panels out from the stern, edge on to the sun's plane
		foreach (float s in new[] { -1f, 1f })
		{
			foreach (float y in new[] { -3f, 3f })
			{
				Vector3 c = new Vector3(s * 28, y, -190);
				Solid(p, panels, c, new Vector3(36, 0.2f, 70));
				Strut(steel, new Vector3(s * 4, y, -190), new Vector3(s * 10, y, -190), 0.3f);
			}
		}

		// The engines: a thrust frame behind the engine room, three bells
		Solid(p, dark, new Vector3(0, 1.9f, -268), new Vector3(18, 9, 12));
		foreach (float x in new[] { -6.5f, 0f, 6.5f })
		{
			Pipe(dark, new Vector3(x, 1.9f, -274), new Vector3(x, 1.9f, -278), 1.4f, 1.6f, 14);
			Pipe(steel, new Vector3(x, 1.9f, -278), new Vector3(x, 1.9f, -296), 1.6f, 3.2f, 18);
			p.Collider(new Vector3(x, 1.9f, -287), new Vector3(5, 5, 18));
		}
		// A dish and a hoop of mooring lights round the bow, the lights' lamps real
		Pipe(steel, new Vector3(0, BridgeTop + 0.2f, BridgeSouth + 4), new Vector3(0, BridgeTop + 3, BridgeSouth + 4), 0.15f, 0.15f, 6);
		Pipe(hull, new Vector3(0, BridgeTop + 3, BridgeSouth + 4), new Vector3(0, BridgeTop + 3.8f, BridgeSouth + 4), 0.3f, 2.2f, 16);
		p.Flush();
	}
}
