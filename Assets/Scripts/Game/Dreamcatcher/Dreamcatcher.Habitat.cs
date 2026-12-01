using UnityEngine;
using Kit = SpaceElevator.Kit;

/// Dreamcatcher's habitat deck, the upper level, in the house's solarpunk style: white curved walls, blue glass and
/// planting everywhere. A round atrium under a glass dome, with the hero in it (a lavender tree in a round bed); the
/// dock's glass chamber to the north; a glass bridge east to the observatory, a round glass room under a low dome with
/// a glass floor round its edge and a telescope in its middle; a garden walk west past four cabins to a glass lounge;
/// and a long glass-vaulted conservatory south to the stair hall, a double-height room whose stair leads down to the works.
public partial class Dreamcatcher
{
	// The atrium: a round room under a dome, in the middle of the deck
	private const float AtriumR = 11;
	private const int AtriumSides = 16;
	private const float AtriumH = 6;
	private const float AtriumDoorTop = 3;

	// The dock's chamber, north of the atrium: its half width inside, height, and the end wall with the port. The port's
	// line is as far over the floor as the collar's floor is below it, so the collar's floor and the station's are one
	private const float DockHalf = 2.15f;
	private const float DockTop = 3.6f;
	private const float DockFar = 20;

	// The observatory, east along a glass bridge
	private static readonly Vector3 ObservatoryCentre = new(27, 0, 0);
	private const float ObservatoryR = 9;
	private const int ObservatorySides = 12;
	private const float ObservatoryH = 4.5f;
	// (as wide as the doors it runs between, so its walls close on their sides: a narrower one left a slot each side)
	private const float BridgeHalf = 2.15f;

	// The garden walk west, its cabins and the lounge at its end
	private const float WalkWest = -26;
	private const float WalkHalf = 2;
	private const float WalkH = 3.6f;
	private const float CabinDepth = 5.5f;
	private const float LoungeWest = -36;
	private const float LoungeHalf = 6;

	// The conservatory south, and the stair hall past it
	private const float ConservatoryHalf = 4;
	private const float ConservatorySouth = -27;
	private const float ConservatoryH = 4.5f;
	private const float StairHallSouth = -41.5f;
	private const float LandingSouth = -29;

	private void BuildHabitat()
	{
		Transform deck = new GameObject("Habitat Deck") { layer = gameObject.layer }.transform;
		deck.SetParent(transform, false);
		Atrium(deck);
		Dock(deck);
		Observatory(deck);
		GardenWalk(deck);
		Conservatory(deck);
		StairHall(deck);
	}

	private void Atrium(Transform deck)
	{
		Group g = new Group(this, "Atrium", deck);
		Vector3 c = Vector3.zero;
		RoundFloor(g, c, AtriumR, AtriumSides, _m.Floor);
		RoundWalls(g, c, AtriumR, AtriumSides, AtriumH, Style.Window, AtriumDoorTop, 0, 90, 180, 270);
		Dome(g, c + Vector3.up * AtriumH, AtriumSides, new[] { AtriumR + T, 9.8f, 6.4f, 2.2f }, new[] { 0f, 2.4f, 4.3f, 5.1f });

		// The hero: a lavender tree in a round bed, under the dome's eye
		Prism(g.K("Planters", _m.White), c, 3.0f, 3.0f, 0.6f, 12);
		Prism(g.K("Soil", _m.Soil), c + Vector3.up * 0.6f, 2.85f, 2.85f, 0.01f, 12);
		g.Collider(c + Vector3.up * 0.3f, new Vector3(5.6f, 0.6f, 5.6f));
		Kit trunk = g.K("Trunks", _m.Trunk);
		Kit lavender = g.K(LeafName(_m.LeafLavender), _m.LeafLavender);
		Prism(trunk, c + Vector3.up * 0.6f, 0.45f, 0.28f, 3.4f, 7);
		for (int i = 0; i < 3; i++)
		{
			float a = i * 2.1f + 0.4f;
			Vector3 fork = c + Vector3.up * 3.2f;
			Vector3 branchEnd = fork + new Vector3(Mathf.Cos(a), 0.9f, Mathf.Sin(a)) * 1.7f;
			Strut(trunk, fork, branchEnd, 0.12f);
			Blob(lavender, branchEnd + Vector3.up * 0.3f, 1.8f, 2.0f, 8, a);
		}
		Blob(lavender, c + Vector3.up * 4.9f, 2.4f, 2.6f, 9, 0.2f);
		Shrubs(g, c + Vector3.up * 0.6f, new Vector2(4.2f, 4.2f), _m.Leaf, 11);
		g.Collider(c + Vector3.up * 2.4f, new Vector3(0.8f, 3.6f, 0.8f));

		// Benches round the bed, and planters against the wall between the doors
		for (int q = 0; q < 4; q++)
		{
			float a = (45 + 90 * q) * Mathf.Deg2Rad;
			Vector3 dir = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
			Quaternion facing = Quaternion.LookRotation(dir, Vector3.up);
			Vector3 bench = c + dir * 5.4f;
			Bx(g.K("Furniture", _m.Wood), bench + Vector3.up * 0.42f, new Vector3(2.6f, 0.08f, 0.55f), facing);
			Bx(g.K("Walls", _m.White), bench + Vector3.up * 0.19f, new Vector3(2.2f, 0.38f, 0.4f), facing);
			g.Collider(bench + Vector3.up * 0.23f, new Vector3(2.6f, 0.46f, 0.55f), facing);
			Planter(g, c + dir * 9.6f, new Vector3(4.2f, 0.7f, 1.0f), facing, _m.LeafDeep, 20 + q, false);
			CeilingLamp(g, c + dir * 7.5f + Vector3.up * (AtriumH - 0.6f), true, 20, 1.4f);
		}

		RoundRoom(c, AtriumR + T, AtriumH + 5);
		g.Flush();
	}

	/// The dock: a glass chamber north from the atrium to the end wall where the airlock's port is, as the space
	/// elevator's top station has it
	private void Dock(Transform deck)
	{
		Group g = new Group(this, "Dock", deck);
		float near = Chord(AtriumR, AtriumSides);
		RectRoom(g, -DockHalf, DockHalf, near, DockFar, 0, DockTop, W(Style.Window), Open, W(Style.Window), Open, _m.Floor, Roof.Flat);

		// The end wall, with the round opening the collar slides out through (its outline the port's flange's, which lines it)
		float axis = AirlockPort.FloorBelowAxis;
		Vector3 wallCentre = new Vector3(0, axis, DockFar);
		Kit white = g.K("Walls", _m.White);
		Kit solid = new Kit();
		SpaceElevator.RoundHoledWall(white, wallCentre, Vector3.right, Vector3.up, Vector3.forward, DockHalf + T, axis, DockTop - axis, AirlockPort.OpeningRadius, 0.1f, AirlockPort.FlangeSides);
		SpaceElevator.RoundHoledWall(solid, wallCentre, Vector3.right, Vector3.up, Vector3.forward, DockHalf + T, axis, DockTop - axis, AirlockPort.OpeningRadius, 0.1f);
		g.MeshCollider("End Wall Collider", solid);

		// A planter each side of the chamber, and a lamp
		foreach (float s in new[] { -1f, 1f })
		{
			Planter(g, new Vector3(s * (DockHalf - 0.35f), 0, (near + DockFar) / 2 - 1.5f), new Vector3(0.6f, 0.6f, 3.5f), Quaternion.identity, _m.Leaf, s > 0 ? 31 : 32);
		}
		CeilingLamp(g, new Vector3(0, DockTop, (near + DockFar) / 2), true, 12, 1);

		// The port, facing out along the chamber (north), its floor level with the station's (not in a preview, which has
		// no planet to turn with)
		if (!_body)
		{
			g.Flush();
			return;
		}
		Vector3 local = new Vector3(0, axis, DockFar);
		Quaternion facing = Quaternion.LookRotation(Vector3.forward, Vector3.up);
		GameObject go = new GameObject("Airlock Port") { layer = gameObject.layer };
		go.transform.SetParent(g.Root, false);
		go.transform.localPosition = local;
		go.transform.localRotation = facing;
		Port = go.AddComponent<AirlockPort>();
		Port.portName = "Dreamcatcher airlock";
		Port.Setup(RotatingFrame.Of(_body), PlanetLocal(local), transform.localRotation * facing, _m.White, _m.PortGlass, _m.SteelDark);

		Room(new Vector3(0, DockTop / 2, (near + DockFar) / 2), new Vector3(DockHalf, DockTop / 2, (DockFar - near) / 2));
		g.Flush();
	}

	/// The observatory: a glass bridge east from the atrium, and a round room of glass under a low glass dome, its floor
	/// glass round the edge so the cloud deck shows underfoot; a telescope in the middle
	private void Observatory(Transform deck)
	{
		Group bridge = new Group(this, "Observatory Bridge", deck);
		float west = Chord(AtriumR, AtriumSides);
		float east = ObservatoryCentre.x - Chord(ObservatoryR, ObservatorySides);
		RectRoom(bridge, west, east, -BridgeHalf, BridgeHalf, 0, 3.2f, Open, W(Style.Glass), Open, W(Style.Glass), _m.Floor, Roof.Vault);
		CeilingLamp(bridge, new Vector3((west + east) / 2, 3.2f, 0), true, 10, 0.6f);
		Room(new Vector3((west + east) / 2, 1.6f, 0), new Vector3((east - west) / 2, 1.6f, BridgeHalf));
		bridge.Flush();

		Group g = new Group(this, "Observatory", deck);
		Vector3 c = ObservatoryCentre;
		float outer = ObservatoryR + T;
		float a0 = -Mathf.PI / ObservatorySides;
		RoundWalls(g, c, ObservatoryR, ObservatorySides, ObservatoryH, Style.Glass, DoorTop + 0.4f, 180);
		Dome(g, c + Vector3.up * ObservatoryH, ObservatorySides, new[] { outer, 6.6f, 2.4f }, new[] { 0f, 1.7f, 2.6f });

		// The floor: white in the middle, glass round the edge on white beams, and one collider for the whole of it
		const float inner = 4.6f;
		Prism(g.K("Floor", _m.Floor), c - Vector3.up * Slab, inner, inner, Slab, ObservatorySides, a0);
		Kit glass = g.K("Floor Glass", _m.FloorGlass);
		Kit white = g.K("Walls", _m.White);
		for (int i = 0; i < ObservatorySides; i++)
		{
			float b0 = a0 + 2 * Mathf.PI * i / ObservatorySides;
			float b1 = a0 + 2 * Mathf.PI * (i + 1) / ObservatorySides;
			Vector3 lift = -Vector3.up * 0.03f;
			glass.Quad(Around(c, inner, b0) + lift, Around(c, outer, b0) + lift, Around(c, outer, b1) + lift, Around(c, inner, b1) + lift, Vector3.up);
			// The beams under the glass, radial and round its rim
			Strut(white, Around(c, inner, b0) - Vector3.up * 0.25f, Around(c, outer, b0) - Vector3.up * 0.25f, 0.1f);
			Strut(white, Around(c, outer - 0.1f, b0) - Vector3.up * 0.25f, Around(c, outer - 0.1f, b1) - Vector3.up * 0.25f, 0.12f);
			Strut(white, Around(c, inner, b0) - Vector3.up * 0.2f, Around(c, inner, b1) - Vector3.up * 0.2f, 0.1f);
		}
		g.Collider(c - Vector3.up * (Slab / 2), new Vector3(outer * 2, Slab, outer * 2));

		// The hero: a white telescope on a pedestal, aimed up over the eastern clouds
		Kit scope = g.K("Telescope", _m.White);
		Kit brass = g.K("Telescope Fittings", _m.Copper);
		Prism(scope, c, 0.7f, 0.5f, 1.0f, 8);
		Prism(brass, c + Vector3.up * 1.0f, 0.55f, 0.55f, 0.12f, 8);
		foreach (float s in new[] { -1f, 1f })
		{
			Bx(scope, c + new Vector3(0, 1.55f, s * 0.42f), new Vector3(0.25f, 1.0f, 0.12f));
		}
		Vector3 aim = new Vector3(Mathf.Cos(40 * Mathf.Deg2Rad), Mathf.Sin(40 * Mathf.Deg2Rad), 0);
		Vector3 pivot = c + Vector3.up * 1.9f;
		scope.Frustum(pivot - aim * 1.1f, pivot + aim * 2.1f, 0.3f, 0.38f, 10, Vector3.forward);
		foreach (float t in new[] { -0.9f, 0.6f, 2.0f })
		{
			brass.Frustum(pivot + aim * t, pivot + aim * (t + 0.12f), 0.4f, 0.4f, 10, Vector3.forward);
		}
		g.Collider(c + Vector3.up * 1.0f, new Vector3(1.4f, 2.0f, 1.4f));

		// Low benches round the glass, facing out
		for (int q = 0; q < 4; q++)
		{
			float a = (45 + 90 * q) * Mathf.Deg2Rad;
			Vector3 dir = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
			Quaternion facing = Quaternion.LookRotation(-dir, Vector3.up);
			Vector3 bench = c + dir * 6.4f;
			Bx(g.K("Furniture", _m.Fabric), bench + Vector3.up * 0.38f, new Vector3(2.4f, 0.16f, 0.7f), facing);
			Bx(white, bench + Vector3.up * 0.15f, new Vector3(2.2f, 0.3f, 0.6f), facing);
			g.Collider(bench + Vector3.up * 0.23f, new Vector3(2.4f, 0.46f, 0.7f), facing);
		}

		// Dim lamps under the dome's eye, so the view outside stays the brightest thing at night
		CeilingLamp(g, c + Vector3.up * (ObservatoryH + 2.4f), true, 14, 0.6f);

		RoundRoom(c, outer, ObservatoryH + 2.6f);
		g.Flush();
	}

	/// The garden walk west from the atrium: planters along it, two cabins each side, and the glass lounge at its end
	private void GardenWalk(Transform deck)
	{
		Group g = new Group(this, "Garden Walk", deck);
		float east = -Chord(AtriumR, AtriumSides);
		float cabinA = (WalkWest + T + -19f) / 2;
		float cabinB = (-18.75f + -12f) / 2;
		Opening[] doors = { Door(cabinA, 1.4f, 2.4f), Door(cabinB, 1.4f, 2.4f) };
		RectRoom(g, WalkWest, east, -WalkHalf, WalkHalf, 0, WalkH, Open, W(Style.Solid, doors), Open, W(Style.Solid, doors), _m.Floor, Roof.Vault);
		foreach (float s in new[] { -1f, 1f })
		{
			// Planters between the doors and past them
			foreach ((float x0, float x1) in new[] { (WalkWest + 0.3f, cabinA - 1.0f), (cabinA + 1.0f, cabinB - 1.0f), (cabinB + 1.0f, east - 0.8f) })
			{
				Planter(g, new Vector3((x0 + x1) / 2, 0, s * (WalkHalf - 0.3f)), new Vector3(x1 - x0, 0.5f, 0.5f), Quaternion.identity, (int)(x0 * 7) % 2 == 0 ? _m.Leaf : _m.LeafDeep, (int)(x0 * 13 + s * 5));
			}
		}
		CeilingLamp(g, new Vector3(cabinA, WalkH, 0), true, 12, 0.9f);
		CeilingLamp(g, new Vector3(cabinB, WalkH, 0), true, 12, 0.9f);
		Room(new Vector3((WalkWest + east) / 2, WalkH / 2, 0), new Vector3((east - WalkWest) / 2, WalkH / 2, WalkHalf));
		g.Flush();

		// The cabins: a bed, a desk, a planter and a window each
		int n = 0;
		foreach (float s in new[] { 1f, -1f })
		{
			foreach ((float x0, float x1, bool westWall) in new[] { (WalkWest + T, -19f, true), (-18.75f, -12f, false) })
			{
				n++;
				Group cabin = new Group(this, $"Cabin {n}", deck);
				float zNear = s * (WalkHalf + T);
				float zFar = s * (WalkHalf + T + CabinDepth);
				float z0 = Mathf.Min(zNear, zFar), z1 = Mathf.Max(zNear, zFar);
				Side outer = W(Style.Window);
				Side west = westWall ? W(Style.Solid) : Open;
				RectRoom(cabin, x0, x1, z0, z1, 0, WalkH, W(Style.Solid), s > 0 ? outer : Open, west, s > 0 ? Open : outer, _m.Floor, Roof.Flat);

				float xm = (x0 + x1) / 2;
				float far = s > 0 ? z1 : z0;
				Vector3 bedFoot = new Vector3(xm + 1.2f, 0, far - s * 1.05f);
				Bx(cabin.K("Walls", _m.White), bedFoot + Vector3.up * 0.2f, new Vector3(2.0f, 0.4f, 1.6f));
				Bx(cabin.K("Furniture", _m.Fabric), bedFoot + Vector3.up * 0.5f, new Vector3(1.9f, 0.2f, 1.5f));
				Bx(cabin.K("Pillows", _m.GoreB), bedFoot + new Vector3(0.75f, 0.68f, 0), new Vector3(0.35f, 0.14f, 1.2f));
				cabin.Collider(bedFoot + Vector3.up * 0.3f, new Vector3(2.0f, 0.6f, 1.6f));
				Vector3 desk = new Vector3(xm - 2.0f, 0, far - s * 0.45f);
				Bx(cabin.K("Furniture Wood", _m.Wood), desk + Vector3.up * 0.75f, new Vector3(1.4f, 0.06f, 0.6f));
				Bx(cabin.K("Walls", _m.White), desk + Vector3.up * 0.36f, new Vector3(0.5f, 0.72f, 0.55f));
				cabin.Collider(desk + Vector3.up * 0.39f, new Vector3(1.4f, 0.78f, 0.6f));
				Planter(cabin, new Vector3(x0 + 0.45f, 0, (z0 + z1) / 2 + s * 0.5f), new Vector3(0.6f, 0.8f, 0.6f), Quaternion.identity, _m.Leaf, 40 + n);
				CeilingLamp(cabin, new Vector3(xm, WalkH, (z0 + z1) / 2), true, 10, 0.7f);
				Room(new Vector3(xm, WalkH / 2, (z0 + z1) / 2), new Vector3((x1 - x0) / 2, WalkH / 2, CabinDepth / 2));
				// A roof garden on top
				Shrubs(cabin, new Vector3(xm, WalkH + 0.3f, (z0 + z1) / 2), new Vector2(x1 - x0 - 1.5f, CabinDepth - 1.5f), n % 2 == 0 ? _m.Leaf : _m.LeafDeep, 50 + n);
				cabin.Flush();
			}
		}

		// The lounge at the walk's end: glass on three sides, sofas facing out west
		Group lounge = new Group(this, "Lounge", deck);
		float lx1 = WalkWest - T;
		RectRoom(lounge, LoungeWest, lx1, -LoungeHalf, LoungeHalf, 0, 4.2f, W(Style.Solid, Door(0, WalkHalf * 2, WalkH)), W(Style.Glass), W(Style.Glass), W(Style.Glass), _m.Floor, Roof.Flat);
		for (int i = -1; i <= 1; i++)
		{
			Vector3 sofa = new Vector3(LoungeWest + 3.2f, 0, i * 3.4f);
			Bx(lounge.K("Furniture", _m.Fabric), sofa + Vector3.up * 0.25f, new Vector3(1.0f, 0.5f, 2.6f));
			Bx(lounge.K("Furniture", _m.Fabric), sofa + new Vector3(0.45f, 0.6f, 0), new Vector3(0.22f, 0.6f, 2.6f));
			lounge.Collider(sofa + Vector3.up * 0.45f, new Vector3(1.0f, 0.9f, 2.6f));
		}
		Vector3 table = new Vector3(LoungeWest + 1.6f, 0, 0);
		Prism(lounge.K("Furniture Wood", _m.Wood), table + Vector3.up * 0.4f, 0.7f, 0.7f, 0.06f, 10);
		Prism(lounge.K("Walls", _m.White), table, 0.15f, 0.15f, 0.4f, 6);
		foreach (float s in new[] { -1f, 1f })
		{
			Planter(lounge, new Vector3(lx1 - 1.0f, 0, s * (LoungeHalf - 1.3f)), new Vector3(1.2f, 0.8f, 1.6f), Quaternion.identity, _m.LeafDeep, s > 0 ? 61 : 62);
			CeilingLamp(lounge, new Vector3((LoungeWest + lx1) / 2, 4.2f, s * 2.5f), true, 14, 0.8f);
		}
		Shrubs(lounge, new Vector3((LoungeWest + lx1) / 2, 4.5f, 0), new Vector2(lx1 - LoungeWest - 2, LoungeHalf * 2 - 2), _m.Leaf, 63);
		Room(new Vector3((LoungeWest + lx1) / 2, 2.1f, 0), new Vector3((lx1 - LoungeWest) / 2, 2.1f, LoungeHalf));
		lounge.Flush();
	}

	/// The conservatory: a long garden under a glass vault, beds of fruit trees and shrubs either side of the path
	private void Conservatory(Transform deck)
	{
		Group g = new Group(this, "Conservatory", deck);
		float north = -Chord(AtriumR, AtriumSides) - T;
		float doorWidth = 2 * AtriumR * Mathf.Sin(Mathf.PI / AtriumSides);
		RectRoom(g, -ConservatoryHalf, ConservatoryHalf, ConservatorySouth, north, 0, ConservatoryH, W(Style.Glass), W(Style.Solid, Door(0, doorWidth, AtriumDoorTop)), W(Style.Glass), Open, _m.Floor, Roof.Vault);
		foreach (float s in new[] { -1f, 1f })
		{
			Planter(g, new Vector3(s * 2.65f, 0, (ConservatorySouth + north) / 2 + 0.6f), new Vector3(2.1f, 0.55f, 12.5f), Quaternion.identity, _m.Leaf, s > 0 ? 71 : 72, true);
		}
		for (int i = 0; i < 3; i++)
		{
			CeilingLamp(g, new Vector3(0, ConservatoryH + 1.2f, north - 2.5f - i * 5.5f), true, 14, 0.8f);
		}
		Room(new Vector3(0, (ConservatoryH + 2) / 2, (ConservatorySouth + north) / 2), new Vector3(ConservatoryHalf, (ConservatoryH + 2) / 2, (north - ConservatorySouth) / 2));
		g.Flush();
	}

	/// The stair hall: a double-height room where the two decks meet, white and glass above and steel below, glazed
	/// full height on its south side. A landing off the conservatory, and a stair down its east side to the works
	private void StairHall(Transform deck)
	{
		Group g = new Group(this, "Stair Hall", deck);
		float low = WorksFloor;
		float top = ConservatoryH;
		float x = ConservatoryHalf;
		float north = ConservatorySouth;
		float south = StairHallSouth;

		// The lower floor, the landing, and the roof
		Vector3 floorCentre = new Vector3(0, low - Slab / 2, (south - T + north + T) / 2);
		Vector3 floorSize = new Vector3(2 * (x + T), Slab, north + T - (south - T));
		Bx(g.K("Floor", _m.SteelDark), floorCentre, floorSize);
		g.Collider(floorCentre, floorSize);
		Vector3 landing = new Vector3(0, -Slab / 2, (north + LandingSouth) / 2);
		Vector3 landingSize = new Vector3(2 * (x + T), Slab, north - LandingSouth);
		Bx(g.K("Floor Landing", _m.Floor), landing, landingSize);
		g.Collider(landing, landingSize);
		Vector3 roof = new Vector3(0, top + 0.15f, (south - T + north) / 2);
		Vector3 roofSize = new Vector3(2 * (x + T), 0.3f, north - (south - T));
		Bx(g.K("Roof", _m.White), roof, roofSize);
		g.Collider(roof, roofSize);

		// The walls: steel below the habitat's floor, glass above it; glass the whole height to the south; to the north,
		// under the landing, a steel wall with the door through to the works' corridor
		foreach (float s in new[] { 1f, -1f })
		{
			Vector2 a = new Vector2(s * x, south - T);
			Vector2 b = new Vector2(s * x, north);
			Vector2 outside = new Vector2(s, 0);
			Wall(g, a, b, outside, low, -Slab - low, Style.Works);
			Wall(g, a, b, outside, -Slab, top + Slab, Style.Glass);
		}
		Wall(g, new Vector2(-x, south), new Vector2(x, south), Vector2.down, low, top - low, Style.Glass);
		Wall(g, new Vector2(-x, north), new Vector2(x, north), Vector2.up, low, -Slab - low, Style.Works, Door(0, PumpHalf * 2, AtriumDoorTop));

		// The stair down the east side, and railings along the landing's edge and the stair's open side
		const float width = 3.2f;
		const float stairX = 2.2f;
		Stair(g, new Vector3(stairX, 0, LandingSouth), Vector3.back, width, -low);
		float run = -low / Mathf.Tan(30 * Mathf.Deg2Rad);
		float railX = stairX - width / 2 - 0.1f;
		Rail(g, new Vector3(-x + 0.05f, 0, LandingSouth - 0.05f), new Vector3(railX, 0, LandingSouth - 0.05f));
		Rail(g, new Vector3(railX, 0, LandingSouth - 0.05f), new Vector3(railX, low, LandingSouth - run));

		// Planting at the foot of the glass, and lamps high in the hall
		Planter(g, new Vector3(-x + 1.2f, low, south + 1.0f), new Vector3(2.0f, 0.7f, 1.2f), Quaternion.identity, _m.LeafDeep, 81, false);
		CeilingLamp(g, new Vector3(-1.5f, top, (north + south) / 2), true, 18, 1.0f);
		CeilingLamp(g, new Vector3(0, -Slab, (north + LandingSouth) / 2), false, 10, 0.8f);

		Room(new Vector3(0, (low + top) / 2, (north + south) / 2), new Vector3(x, (top - low) / 2, (north - south) / 2));
		g.Flush();
	}
}
