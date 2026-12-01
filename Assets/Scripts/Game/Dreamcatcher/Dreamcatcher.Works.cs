using UnityEngine;
using Kit = SpaceElevator.Kit;

/// Dreamcatcher's works deck, the lower level: the industry that keeps the station up, in ribbed steel with copper pipes
/// and amber marking, clean and tidied away. Under the atrium, the gas works hall, where compressors feed the lift gas up
/// to the envelopes through a manifold in its middle; south under the conservatory, the pump corridor to the stair hall;
/// east, the sounding room, glass-floored, with an instrument hanging on a long cable into the cloud below; west, the
/// intake bay over a funnel that scoops the cloud deck's gas, seen through a glass hatch in its floor. Under it all a
/// keel, and out on outriggers four ducted fans that hold the station against the wind.
public partial class Dreamcatcher
{
	/// The works deck's floor, and its rooms' height to their ceilings
	private const float WorksFloor = -6.5f;
	private const float WorksH = 4.5f;
	/// The pump corridor's half width: as wide as the hall's door, so its walls close on the door's sides
	private const float PumpHalf = 2.15f;

	private const float GalleryEast = 19.5f;
	private const float GalleryHalf = 3.5f;
	private const float IntakeWest = -24;
	private const float IntakeHalf = 5;
	private static readonly Vector3 IntakeHatch = new(-17.5f, WorksFloor, 0);
	private const float HatchHalf = 2.2f;

	private void BuildWorks()
	{
		Transform deck = new GameObject("Works Deck") { layer = gameObject.layer }.transform;
		deck.SetParent(transform, false);
		GasWorks(deck);
		PumpCorridor(deck);
		SoundingRoom(deck);
		IntakeBay(deck);
		Undercarriage(deck);
	}

	/// The hall's door's width (a whole facet, inside)
	private static float HallDoorWidth => 2 * AtriumR * Mathf.Sin(Mathf.PI / AtriumSides);

	/// A steel roof slab over a room of the works (its ceiling at the deck's ceiling height)
	private void WorksRoof(Group g, Vector3 centre, Vector3 size)
	{
		Bx(g.K("Hull", _m.Steel), centre, size);
		g.Collider(centre, size);
	}

	private void GasWorks(Transform deck)
	{
		Group g = new Group(this, "Gas Works", deck);
		Vector3 c = new Vector3(0, WorksFloor, 0);
		RoundFloor(g, c, AtriumR, AtriumSides, _m.SteelDark, true);
		RoundWalls(g, c, AtriumR, AtriumSides, WorksH, Style.Works, DoorTop, 0, 180, 270);
		Prism(g.K("Hull", _m.Steel), c + Vector3.up * WorksH, AtriumR + T, AtriumR + T, Slab, AtriumSides, -Mathf.PI / AtriumSides);
		g.Collider(c + Vector3.up * (WorksH + Slab / 2), new Vector3(2 * (AtriumR + T), Slab, 2 * (AtriumR + T)));

		Kit steel = g.K("Machinery", _m.Steel);
		Kit dark = g.K("Machinery Dark", _m.SteelDark);
		Kit copper = g.K("Pipes", _m.Copper);
		Kit amber = g.K("Markings", _m.Amber);

		// The manifold: a column in the middle, up to the ceiling, where the lift gas goes up to the envelopes
		Prism(steel, c, 1.2f, 1.2f, WorksH, 12);
		foreach (float y in new[] { 0.8f, 2.4f, 3.8f })
		{
			Prism(copper, c + Vector3.up * y, 1.3f, 1.3f, 0.2f, 12);
		}
		amber.Ring(c + Vector3.up * 0.006f, Vector3.right, Vector3.forward, 1.7f, 1.9f, 16, Vector3.up);
		g.Collider(c + Vector3.up * (WorksH / 2), new Vector3(2.4f, WorksH, 2.4f));

		// Four compressors, each with its pipe up and in to the manifold, ringed in amber on the floor
		for (int q = 0; q < 4; q++)
		{
			float a = (45 + 90 * q) * Mathf.Deg2Rad;
			Vector3 dir = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
			Vector3 foot = c + dir * 6.4f;
			Prism(dark, foot, 1.3f, 1.3f, 0.3f, 10);
			Prism(steel, foot + Vector3.up * 0.3f, 1.1f, 1.1f, 2.3f, 10);
			Prism(copper, foot + Vector3.up * 2.6f, 1.1f, 0.6f, 0.4f, 10);
			foreach (float y in new[] { 0.9f, 1.8f })
			{
				Prism(dark, foot + Vector3.up * y, 1.15f, 1.15f, 0.12f, 10);
			}
			amber.Ring(foot + Vector3.up * 0.006f, Vector3.right, Vector3.forward, 1.6f, 1.8f, 16, Vector3.up);
			Vector3 up = foot + Vector3.up * 3.0f;
			Vector3 high = foot + Vector3.up * 3.7f;
			Pipe(copper, up, high, 0.18f);
			Pipe(copper, high, c + dir * 1.2f + Vector3.up * 3.7f, 0.18f);
			g.Collider(foot + Vector3.up * 1.5f, new Vector3(2.4f, 3.0f, 2.4f));
		}

		// A ring main round the hall under the ceiling, with risers to the envelopes' lines above
		const int segments = 16;
		for (int i = 0; i < segments; i++)
		{
			float a0 = 2 * Mathf.PI * i / segments;
			float a1 = 2 * Mathf.PI * (i + 1) / segments;
			Pipe(copper, Around(c + Vector3.up * 4.0f, 10.2f, a0), Around(c + Vector3.up * 4.0f, 10.2f, a1), 0.14f);
		}
		for (int q = 0; q < 4; q++)
		{
			float a = (45 + 90 * q) * Mathf.Deg2Rad;
			Pipe(copper, Around(c + Vector3.up * 4.0f, 10.2f, a), Around(c + Vector3.up * WorksH, 10.2f, a), 0.14f);
		}

		// The control desk against the north wall, its screens lit amber
		Vector3 desk = c + new Vector3(0, 0, 9.6f);
		Bx(steel, desk + Vector3.up * 0.45f, new Vector3(3.2f, 0.9f, 0.8f));
		Bx(g.K("Screens", _m.Screen), desk + new Vector3(0, 1.25f, 0.2f), new Vector3(2.8f, 0.6f, 0.05f), Quaternion.Euler(-15, 0, 0));
		g.Collider(desk + Vector3.up * 0.6f, new Vector3(3.2f, 1.2f, 0.8f));

		for (int q = 0; q < 4; q++)
		{
			float a = (90 * q) * Mathf.Deg2Rad;
			CeilingLamp(g, Around(c + Vector3.up * WorksH, 4.0f, a + Mathf.PI / 4) , false, 18, 1.1f);
		}

		RoundRoom(c, AtriumR + T, WorksH);
		g.Flush();
	}

	/// The pump corridor under the conservatory, lined with pipes, from the hall to the stair hall
	private void PumpCorridor(Transform deck)
	{
		Group g = new Group(this, "Pump Corridor", deck);
		float north = -Chord(AtriumR, AtriumSides);
		float south = ConservatorySouth + T;
		RectRoom(g, -PumpHalf, PumpHalf, south, north, WorksFloor, WorksH, W(Style.Works), Open, W(Style.Works), Open, _m.SteelDark, Roof.None, true);
		WorksRoof(g, new Vector3(0, WorksFloor + WorksH + Slab / 2, (south + north) / 2), new Vector3(2 * (PumpHalf + T), Slab, north - south));

		Kit copper = g.K("Pipes", _m.Copper);
		Kit steel = g.K("Pipes Steel", _m.Steel);
		Kit amber = g.K("Markings", _m.Amber);
		foreach (float s in new[] { -1f, 1f })
		{
			float x = s * (PumpHalf - 0.22f);
			Pipe(copper, new Vector3(x, WorksFloor + 0.5f, south + 0.1f), new Vector3(x, WorksFloor + 0.5f, north - 0.1f), 0.15f);
			Pipe(steel, new Vector3(x, WorksFloor + 3.4f, south + 0.1f), new Vector3(x, WorksFloor + 3.4f, north - 0.1f), 0.18f);
			Pipe(copper, new Vector3(s * (PumpHalf - 0.5f), WorksFloor + 4.1f, south + 0.1f), new Vector3(s * (PumpHalf - 0.5f), WorksFloor + 4.1f, north - 0.1f), 0.12f);
			Bx(amber, new Vector3(s * (PumpHalf - 0.55f), WorksFloor + 0.004f, (south + north) / 2), new Vector3(0.08f, 0.008f, north - south - 0.4f));
			// Valve wheels on the low line
			for (float z = south + 3; z < north - 1; z += 4.5f)
			{
				Vector3 at = new Vector3(s * (PumpHalf - 0.45f), WorksFloor + 0.5f, z);
				Pipe(steel, new Vector3(x, at.y, z), at, 0.05f, 6);
				g.K("Valves", _m.Amber).Frustum(at, at + Vector3.right * (-s * 0.06f), 0.25f, 0.25f, 10, Vector3.up);
			}
			g.Collider(new Vector3(x, WorksFloor + 0.5f, (south + north) / 2), new Vector3(0.5f, 0.5f, north - south));
		}
		CeilingLamp(g, new Vector3(0, WorksFloor + WorksH, north - 4), false, 12, 0.8f);
		CeilingLamp(g, new Vector3(0, WorksFloor + WorksH, south + 4), false, 12, 0.8f);
		Room(new Vector3(0, WorksFloor + WorksH / 2, (south + north) / 2), new Vector3(PumpHalf, WorksH / 2, (north - south) / 2));
		g.Flush();
	}

	/// The sounding room, east of the hall under the observatory's bridge: glass floor and glass walls in a steel frame,
	/// looking down into the cloud, where an instrument hangs far below on its cable
	private void SoundingRoom(Transform deck)
	{
		Group g = new Group(this, "Sounding Room", deck);
		float west = Chord(AtriumR, AtriumSides) + T;
		float y = WorksFloor;
		RectRoom(g, west, GalleryEast, -GalleryHalf, GalleryHalf, y, WorksH, W(Style.WorksGlass), W(Style.WorksGlass), W(Style.Works, Door(0, HallDoorWidth)), W(Style.WorksGlass), null, Roof.None, true);
		WorksRoof(g, new Vector3((west - T + GalleryEast + T) / 2, y + WorksH + Slab / 2, 0), new Vector3(GalleryEast - west + 2 * T, Slab, 2 * (GalleryHalf + T)));

		// The glass floor on a steel grid
		float x0 = west - T, x1 = GalleryEast + T, z0 = -GalleryHalf - T, z1 = GalleryHalf + T;
		Kit glass = g.K("Floor Glass", _m.FloorGlass);
		Kit grid = g.K("Hull Trim", _m.SteelDark);
		Vector3 lift = Vector3.up * (y - 0.02f);
		glass.Quad(new Vector3(x0, 0, z0) + lift, new Vector3(x1, 0, z0) + lift, new Vector3(x1, 0, z1) + lift, new Vector3(x0, 0, z1) + lift, Vector3.up);
		for (float x = x0; x <= x1 + 0.01f; x += (x1 - x0) / 5)
		{
			Strut(grid, new Vector3(x, y - 0.2f, z0), new Vector3(x, y - 0.2f, z1), 0.1f);
		}
		foreach (float z in new[] { z0, 0, z1 })
		{
			Strut(grid, new Vector3(x0, y - 0.2f, z), new Vector3(x1, y - 0.2f, z), 0.1f);
		}

		// The sounding winch and its instrument on a long cable, far below the glass
		Vector3 winch = new Vector3(GalleryEast - 1.2f, y, 0);
		Kit steel = g.K("Machinery", _m.Steel);
		Bx(steel, winch + Vector3.up * 0.5f, new Vector3(1.2f, 1.0f, 1.6f));
		steel.Frustum(winch + new Vector3(0, 1.35f, -0.7f), winch + new Vector3(0, 1.35f, 0.7f), 0.45f, 0.45f, 10, Vector3.up);
		Bx(g.K("Screens", _m.Screen), winch + new Vector3(-0.62f, 0.85f, 0), new Vector3(0.04f, 0.4f, 0.9f));
		g.Collider(winch + Vector3.up * 0.9f, new Vector3(1.2f, 1.8f, 1.6f));
		Vector3 hang = new Vector3((west + GalleryEast) / 2, y - 0.3f, 0);
		Strut(g.K("Cables", _m.Cable), hang, hang - Vector3.up * 22, 0.02f);
		Prism(g.K("Instrument", _m.White), hang - Vector3.up * 23.2f, 0.25f, 0.45f, 0.8f, 8);
		Prism(g.K("Instrument", _m.White), hang - Vector3.up * 22.4f, 0.45f, 0.05f, 0.4f, 8);

		CeilingLamp(g, new Vector3((west + GalleryEast) / 2, y + WorksH, 0), false, 10, 0.4f);
		Room(new Vector3((west + GalleryEast) / 2, y + WorksH / 2, 0), new Vector3((GalleryEast - west) / 2, WorksH / 2, GalleryHalf));
		g.Flush();
	}

	/// The intake bay, west of the hall under the garden walk: two tanks, and a glass hatch over the intake funnel
	private void IntakeBay(Transform deck)
	{
		Group g = new Group(this, "Intake Bay", deck);
		float east = -Chord(AtriumR, AtriumSides) - T;
		float y = WorksFloor;
		RectRoom(g, IntakeWest, east, -IntakeHalf, IntakeHalf, y, WorksH, W(Style.Works, Door(0, HallDoorWidth)), W(Style.WorksWindow), W(Style.WorksWindow), W(Style.WorksWindow), null, Roof.None, true);
		WorksRoof(g, new Vector3((IntakeWest - T + east + T) / 2, y + WorksH + Slab / 2, 0), new Vector3(east - IntakeWest + 2 * T, Slab, 2 * (IntakeHalf + T)));

		// The floor round the hatch, and the hatch's glass in an amber frame
		float x0 = IntakeWest - T, x1 = east + T, z0 = -IntakeHalf - T, z1 = IntakeHalf + T;
		float hx0 = IntakeHatch.x - HatchHalf, hx1 = IntakeHatch.x + HatchHalf;
		Kit floor = g.K("Floor", _m.SteelDark);
		void Slab4(float a0, float a1, float b0, float b1) => Bx(floor, new Vector3((a0 + a1) / 2, y - Slab / 2, (b0 + b1) / 2), new Vector3(a1 - a0, Slab, b1 - b0));
		Slab4(x0, hx0, z0, z1);
		Slab4(hx1, x1, z0, z1);
		Slab4(hx0, hx1, HatchHalf, z1);
		Slab4(hx0, hx1, z0, -HatchHalf);
		Vector3 lift = Vector3.up * (y - 0.02f);
		g.K("Floor Glass", _m.FloorGlass).Quad(new Vector3(hx0, 0, -HatchHalf) + lift, new Vector3(hx1, 0, -HatchHalf) + lift, new Vector3(hx1, 0, HatchHalf) + lift, new Vector3(hx0, 0, HatchHalf) + lift, Vector3.up);
		Kit amber = g.K("Markings", _m.Amber);
		foreach ((Vector3 a, Vector3 b) in new[] { (new Vector3(hx0, y, -HatchHalf), new Vector3(hx1, y, -HatchHalf)), (new Vector3(hx1, y, -HatchHalf), new Vector3(hx1, y, HatchHalf)), (new Vector3(hx1, y, HatchHalf), new Vector3(hx0, y, HatchHalf)), (new Vector3(hx0, y, HatchHalf), new Vector3(hx0, y, -HatchHalf)) })
		{
			Strut(amber, a, b, 0.06f);
		}

		// Two tanks on saddles, piped through to the hall
		Kit steel = g.K("Machinery", _m.Steel);
		Kit dark = g.K("Machinery Dark", _m.SteelDark);
		Kit copper = g.K("Pipes", _m.Copper);
		foreach (float s in new[] { -1f, 1f })
		{
			float z = s * (IntakeHalf - 1.25f);
			Vector3 a = new Vector3(IntakeWest + 1.0f, y + 1.35f, z);
			Vector3 b = new Vector3(east - 2.2f, y + 1.35f, z);
			steel.Frustum(a, b, 1.05f, 1.05f, 14, Vector3.up);
			foreach (float t in new[] { 0.2f, 0.8f })
			{
				Bx(dark, Vector3.Lerp(a, b, t) - Vector3.up * 0.85f, new Vector3(0.4f, 1.0f, 1.8f));
			}
			Pipe(copper, b + Vector3.up * 0.6f, new Vector3(east - 0.1f, y + 3.6f, z * 0.5f), 0.14f);
			g.Collider((a + b) / 2 - Vector3.up * 0.1f, new Vector3((b - a).magnitude, 2.5f, 2.2f));
		}

		CeilingLamp(g, new Vector3(IntakeHatch.x + 3, y + WorksH, 0), false, 14, 0.9f);
		CeilingLamp(g, new Vector3(IntakeHatch.x - 3, y + WorksH, 0), false, 14, 0.9f);
		Room(new Vector3((IntakeWest + east) / 2, y + WorksH / 2, 0), new Vector3((east - IntakeWest) / 2, WorksH / 2, IntakeHalf));
		g.Flush();
	}

	/// Outside, under and between the decks: posts and pipes in the gap between the decks, the keel, the intake funnel,
	/// and the four ducted fans on their outriggers
	private void Undercarriage(Transform deck)
	{
		Group g = new Group(this, "Undercarriage", deck);
		Kit steel = g.K("Hull", _m.Steel);
		Kit dark = g.K("Hull Trim", _m.SteelDark);
		Kit copper = g.K("Pipes", _m.Copper);
		float gapLow = WorksFloor + WorksH + Slab;
		float gapHigh = -Slab - 0.02f;

		// Posts between the decks: round under the atrium, and along the corridors
		for (int i = 0; i < AtriumSides; i++)
		{
			Vector3 p = Around(new Vector3(0, gapLow, 0), AtriumR - 0.3f, 2 * Mathf.PI * i / AtriumSides);
			Bx(steel, p + Vector3.up * ((gapHigh - gapLow) / 2), new Vector3(0.3f, gapHigh - gapLow, 0.3f));
		}
		for (float z = -13; z > ConservatorySouth; z -= 3.5f)
		{
			foreach (float s in new[] { -1f, 1f })
			{
				Vector3 p = new Vector3(s * (PumpHalf + 0.1f), gapLow, z);
				Bx(steel, p + Vector3.up * ((gapHigh - gapLow) / 2), new Vector3(0.25f, gapHigh - gapLow, 0.25f));
			}
		}
		foreach (float x in new[] { 13f, 16f, 18.5f })
		{
			foreach (float s in new[] { -1f, 1f })
			{
				Vector3 p = new Vector3(x, gapLow, s * 1.8f);
				Bx(steel, p + Vector3.up * ((gapHigh - gapLow) / 2), new Vector3(0.25f, gapHigh - gapLow, 0.25f));
			}
		}
		for (float x = -13; x > WalkWest; x -= 3.5f)
		{
			foreach (float s in new[] { -1f, 1f })
			{
				Vector3 p = new Vector3(x, gapLow, s * 1.8f);
				Bx(steel, p + Vector3.up * ((gapHigh - gapLow) / 2), new Vector3(0.25f, gapHigh - gapLow, 0.25f));
			}
		}
		// The lift gas's lines along the gap to the south, and up outside the atrium to the roof
		foreach (float s in new[] { -1f, 1f })
		{
			float mid = (gapLow + gapHigh) / 2;
			Pipe(copper, new Vector3(s * 3.3f, mid, -10.6f), new Vector3(s * 3.3f, mid, ConservatorySouth + 0.5f), 0.2f);
		}
		for (int q = 0; q < 4; q++)
		{
			float a = (45 + 90 * q) * Mathf.Deg2Rad;
			Vector3 low = Around(new Vector3(0, gapLow - 1.0f, 0), AtriumR + 0.55f, a);
			Vector3 high = Around(new Vector3(0, AtriumH + 0.3f, 0), AtriumR + 0.55f, a);
			Pipe(copper, low, high, 0.2f);
			Pipe(copper, low, Around(new Vector3(0, gapLow - 1.0f, 0), AtriumR + T, a), 0.2f);
		}

		// The keel: two beams under the works, cross beams, and hangers up to the floors
		float keelY = WorksFloor - Slab - 0.7f;
		foreach (float s in new[] { -1f, 1f })
		{
			Strut(dark, new Vector3(IntakeWest, keelY, s * 3), new Vector3(GalleryEast, keelY, s * 3), 0.25f);
		}
		for (float x = IntakeWest + 1; x <= GalleryEast; x += 4)
		{
			if (Mathf.Abs(x - IntakeHatch.x) < 3.4f)
			{
				continue;
			}
			Strut(dark, new Vector3(x, keelY, -3), new Vector3(x, keelY, 3), 0.18f);
			foreach (float s in new[] { -1f, 1f })
			{
				Strut(dark, new Vector3(x, keelY, s * 3), new Vector3(x, WorksFloor - Slab, s * 3), 0.12f);
			}
		}
		g.Collider(new Vector3((IntakeWest + GalleryEast) / 2, keelY, 0), new Vector3(GalleryEast - IntakeWest, 0.5f, 6.5f));

		// The intake funnel under the hatch, open at the bottom, with a grille across its mouth
		Vector3 top = IntakeHatch - Vector3.up * (Slab + 0.02f);
		Vector3 mouth = top - Vector3.up * 8.5f;
		const int sides = 16;
		Kit inside = g.K("Funnel Inside", _m.SteelDark);
		for (int i = 0; i < sides; i++)
		{
			float a0 = 2 * Mathf.PI * i / sides;
			float a1 = 2 * Mathf.PI * (i + 1) / sides;
			Vector3 t0 = Around(top, 2.7f, a0), t1 = Around(top, 2.7f, a1), m0 = Around(mouth, 6.4f, a0), m1 = Around(mouth, 6.4f, a1);
			Vector3 outward = Around(Vector3.zero, 1, (a0 + a1) / 2) + Vector3.up * 0.45f;
			steel.Quad(t0, t1, m1, m0, outward);
			inside.Quad(t0, t1, m1, m0, -outward);
			Strut(dark, t0, m0, 0.08f);
		}
		Prism(dark, mouth - Vector3.up * 0.15f, 6.5f, 6.5f, 0.3f, sides, 0, false);
		for (int i = -2; i <= 2; i++)
		{
			float off = i * 2.2f;
			float half = Mathf.Sqrt(Mathf.Max(0, 6.4f * 6.4f - off * off));
			Strut(dark, mouth + new Vector3(off, 0, -half), mouth + new Vector3(off, 0, half), 0.06f);
		}
		g.Collider(top - Vector3.up * 4.25f, new Vector3(9, 8.5f, 9));
		g.Flush();

		// The fans: ducts on outriggers, two each side, turning slowly
		int n = 0;
		foreach (float sx in new[] { 1f, -1f })
		{
			foreach (float sz in new[] { 1f, -1f })
			{
				n++;
				Fan(deck, n, new Vector3(sx * 19, -4.3f, sz * 13), sx, sz);
			}
		}
	}

	/// The centres of the four fans' ducts, for the flood lights on them
	private static Vector3 FanCentre(float sx, float sz) => new(sx * 19, -4.3f, sz * 13);
	private const float DuctR = 2.1f;

	/// A ducted fan on an outrigger from the works' side wall: steel duct with amber lips, a hub and stators, and a fan
	/// that turns
	private void Fan(Transform deck, int n, Vector3 centre, float sx, float sz)
	{
		Group g = new Group(this, $"Fan {n}", deck);
		Kit steel = g.K("Duct", _m.Steel);
		Kit inside = g.K("Duct Inside", _m.SteelDark);
		Kit amber = g.K("Markings", _m.Amber);
		const float length = 2.6f;
		const int sides = 16;
		Vector3 back = centre - Vector3.forward * (length / 2);
		Vector3 front = centre + Vector3.forward * (length / 2);
		for (int i = 0; i < sides; i++)
		{
			float a0 = 2 * Mathf.PI * i / sides;
			float a1 = 2 * Mathf.PI * (i + 1) / sides;
			Vector3 d0 = new Vector3(Mathf.Cos(a0), Mathf.Sin(a0), 0);
			Vector3 d1 = new Vector3(Mathf.Cos(a1), Mathf.Sin(a1), 0);
			steel.Quad(back + d0 * (DuctR + 0.15f), front + d0 * (DuctR + 0.15f), front + d1 * (DuctR + 0.15f), back + d1 * (DuctR + 0.15f), d0 + d1);
			inside.Quad(back + d0 * DuctR, front + d0 * DuctR, front + d1 * DuctR, back + d1 * DuctR, -(d0 + d1));
			foreach ((Vector3 at, Vector3 facing) in new[] { (back, Vector3.back), (front, Vector3.forward) })
			{
				amber.Quad(at + d0 * DuctR, at + d0 * (DuctR + 0.15f), at + d1 * (DuctR + 0.15f), at + d1 * DuctR, facing);
			}
		}
		Kit hub = g.K("Hub", _m.White);
		hub.Frustum(back - Vector3.forward * 0.6f, front + Vector3.forward * 0.2f, 0.25f, 0.55f, 10, Vector3.up);
		foreach (float a in new[] { 45f, 135f, 225f, 315f })
		{
			Vector3 d = new Vector3(Mathf.Cos(a * Mathf.Deg2Rad), Mathf.Sin(a * Mathf.Deg2Rad), 0);
			Strut(inside, back + d * 0.5f, back + d * DuctR, 0.05f);
		}

		// The outrigger, in from the duct to the works' side
		float wallZ = sx > 0 ? sz * (GalleryHalf + T) : sz * (IntakeHalf + T);
		Vector3 root = new Vector3(centre.x, centre.y, wallZ);
		Vector3 tip = centre + new Vector3(0, 0, -sz * (DuctR + 0.15f));
		Strut(g.K("Outrigger", _m.SteelDark), root, tip, 0.22f);
		Strut(g.K("Outrigger", _m.SteelDark), root + Vector3.up * 1.4f, tip + Vector3.up * 0.9f, 0.12f);
		g.Collider(centre, new Vector3(2 * (DuctR + 0.2f), 2 * (DuctR + 0.2f), length));
		g.Flush();

		// The fan itself, on its own, so it can turn
		Group fan = new Group(this, "Fan Blades", g.Root);
		fan.Root.localPosition = centre;
		Kit blades = fan.K("Blades", _m.White);
		for (int b = 0; b < 5; b++)
		{
			// Each blade out along its own radius, pitched about it
			Quaternion spoke = Quaternion.Euler(0, 0, b * 72);
			Bx(blades, spoke * new Vector3(1.15f, 0, 0), new Vector3(1.6f, 0.5f, 0.06f), spoke * Quaternion.Euler(28, 0, 0));
		}
		fan.Flush();
		_fans.Add(fan.Root);
	}
}
