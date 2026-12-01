using System.Collections.Generic;
using UnityEngine;
using Kit = SpaceElevator.Kit;

/// What holds Dreamcatcher up, and lights it at night: a cluster of five gas envelopes (one great one over the atrium,
/// fed by the works' lift-gas line through the dome's eye, and four smaller ones over the observatory and the lounge),
/// gored in cream and lavender with white load tapes, tethered down to the decks; and the flood lights that come on at
/// night, shining out and down into the cloud from the fans and the keel and up onto the great envelope, so the cloud
/// round the station shows (Majeric, 2026-11-30: "when it's on the night side, there should be flood lights that show
/// the atmosphere"). Their light scatters in the clouds through CloudLocals; the envelopes carry red beacons.
public partial class Dreamcatcher
{
	private static readonly Vector3 MainEnvelope = new(0, 44, 0);
	private const float MainRadius = 20;
	private const float MainHeight = 16;
	private const float SideRadius = 11;

	private static readonly Color FloodColour = new(1f, 0.95f, 0.85f);

	/// Glowing parts that are lit only at night (the flood lights' lenses, the beacons), and their lit and unlit looks
	private readonly List<(Renderer renderer, Material on, Material off)> _nightGlows = new();
	private bool _nightShown;

	private void BuildSky()
	{
		Transform sky = new GameObject("Envelopes") { layer = gameObject.layer }.transform;
		sky.SetParent(transform, false);

		// The great envelope over the atrium, its gas line down to the dome's eye, and eight tethers to the dome's ring
		Group main = Envelope(sky, "Great Envelope", MainEnvelope, MainRadius, MainHeight, 18, 12);
		Kit cables = main.K("Tethers", _m.Cable);
		Kit white = main.K("Fittings", _m.White);
		Pipe(main.K("Gas Line", _m.Copper), MainEnvelope - Vector3.up * (MainHeight + 1.6f), new Vector3(0, AtriumH + 5.5f, 0), 0.3f);
		for (int i = 0; i < 8; i++)
		{
			float a = (22.5f + 45 * i) * Mathf.Deg2Rad;
			Vector3 high = EnvelopePoint(MainEnvelope, MainRadius, MainHeight, -35, a);
			Vector3 low = Around(new Vector3(0, AtriumH + 0.25f, 0), AtriumR + 0.3f, a);
			Strut(cables, high, low, 0.06f);
			Bx(white, high, new Vector3(0.6f, 0.3f, 0.6f), Quaternion.LookRotation(high - MainEnvelope));
			Bx(white, low, new Vector3(0.4f, 0.3f, 0.4f));
		}
		main.Flush();

		// Four smaller envelopes, tethered to the observatory's ring and the lounge's and cabins' roofs, and tied to the
		// great one
		(Vector3 centre, Vector3[] anchors, string name)[] sides =
		{
			(new Vector3(26, 28, 19), new[] { Around(ObservatoryCentre + Vector3.up * ObservatoryH, ObservatoryR + 0.35f, 60 * Mathf.Deg2Rad), Around(ObservatoryCentre + Vector3.up * ObservatoryH, ObservatoryR + 0.35f, 120 * Mathf.Deg2Rad) }, "North-east Envelope"),
			(new Vector3(26, 28, -19), new[] { Around(ObservatoryCentre + Vector3.up * ObservatoryH, ObservatoryR + 0.35f, -60 * Mathf.Deg2Rad), Around(ObservatoryCentre + Vector3.up * ObservatoryH, ObservatoryR + 0.35f, -120 * Mathf.Deg2Rad) }, "South-east Envelope"),
			(new Vector3(-26, 28, 19), new[] { new Vector3(WalkWest - T, 4.5f, LoungeHalf + T), new Vector3(-22.4f, WalkH + 0.3f, WalkHalf + T + CabinDepth) }, "North-west Envelope"),
			(new Vector3(-26, 28, -19), new[] { new Vector3(WalkWest - T, 4.5f, -LoungeHalf - T), new Vector3(-22.4f, WalkH + 0.3f, -WalkHalf - T - CabinDepth) }, "South-west Envelope"),
		};
		foreach ((Vector3 centre, Vector3[] anchors, string name) in sides)
		{
			Group g = Envelope(sky, name, centre, SideRadius, SideRadius, 14, 10);
			Kit tethers = g.K("Tethers", _m.Cable);
			Kit fittings = g.K("Fittings", _m.White);
			float toward = Mathf.Atan2(-centre.z, -centre.x);
			for (int i = 0; i < anchors.Length; i++)
			{
				Vector3 flat = anchors[i] - centre;
				float a = Mathf.Atan2(flat.z, flat.x);
				Vector3 high = EnvelopePoint(centre, SideRadius, SideRadius, -40, a);
				Strut(tethers, high, anchors[i], 0.05f);
				Bx(fittings, high, new Vector3(0.45f, 0.25f, 0.45f), Quaternion.LookRotation(high - centre));
				Bx(fittings, anchors[i], new Vector3(0.35f, 0.25f, 0.35f));
			}
			// Tied to the great envelope, side to side
			Vector3 near = EnvelopePoint(centre, SideRadius, SideRadius, 10, toward);
			Vector3 far = EnvelopePoint(MainEnvelope, MainRadius, MainHeight, -20, Mathf.Atan2(centre.z, centre.x));
			Strut(tethers, near, far, 0.05f);
			g.Flush();
		}

		FloodLights();
	}

	/// A point on an envelope at a latitude (degrees) and an angle round it (radians, from east towards north)
	private static Vector3 EnvelopePoint(Vector3 centre, float radius, float height, float latitude, float angle)
	{
		float lat = latitude * Mathf.Deg2Rad;
		return centre + new Vector3(Mathf.Cos(lat) * Mathf.Cos(angle) * radius, Mathf.Sin(lat) * height, Mathf.Cos(lat) * Mathf.Sin(angle) * radius);
	}

	/// A gas envelope: gores of two colours between white load tapes, a belt round its middle, a collar and valve at the
	/// bottom and a beacon on top; a simple convex collider of its shape
	private Group Envelope(Transform parent, string name, Vector3 centre, float radius, float height, int lon, int lat)
	{
		Group g = new Group(this, name, parent);
		Kit goresA = g.K("Gores", _m.GoreA);
		Kit goresB = g.K("Lavender Gores", _m.GoreB);
		Kit tapes = g.K("Load Tapes", _m.White);
		Vector3 P(int i, int j) => EnvelopePoint(centre, radius, height, -90 + 180f * i / lat, 2 * Mathf.PI * j / lon);
		for (int i = 0; i < lat; i++)
		{
			for (int j = 0; j < lon; j++)
			{
				Vector3 p0 = P(i, j), p1 = P(i, j + 1), q1 = P(i + 1, j + 1), q0 = P(i + 1, j);
				(j % 2 == 0 ? goresA : goresB).Quad(p0, p1, q1, q0, (p0 + p1 + q0 + q1) / 4 - centre);
				if (i > 0 && i < lat - 1)
				{
					Strut(tapes, p0, q0, 0.05f);
				}
			}
		}
		// The belt round the middle
		for (int j = 0; j < lon; j++)
		{
			Strut(tapes, EnvelopePoint(centre, radius + 0.08f, height, 0, 2 * Mathf.PI * j / lon), EnvelopePoint(centre, radius + 0.08f, height, 0, 2 * Mathf.PI * (j + 1) / lon), 0.18f);
		}
		// The collar and valve underneath, and the beacon on top
		Vector3 bottom = centre - Vector3.up * height;
		Prism(g.K("Fittings", _m.White), bottom - Vector3.up * 0.6f, radius * 0.12f, radius * 0.18f, 1.0f, 12);
		Prism(g.K("Valve", _m.Copper), bottom - Vector3.up * 1.6f, 0.8f, 0.8f, 1.0f, 10);
		Vector3 top = centre + Vector3.up * height;
		Prism(g.K("Fittings", _m.White), top - Vector3.up * 0.1f, 0.6f, 0.4f, 0.3f, 8);
		Prism(g.K("Beacon", _m.Beacon), top + Vector3.up * 0.2f, 0.22f, 0.22f, 0.25f, 8);
		Lamp(g, "Beacon Light", top + Vector3.up * 0.6f, new Color(1f, 0.25f, 0.2f), 10, 1.2f, _nightLamps);

		// A convex collider of the envelope's shape, coarser than the drawn one
		Kit hull = new Kit();
		const int cLon = 10, cLat = 6;
		for (int i = 0; i < cLat; i++)
		{
			for (int j = 0; j < cLon; j++)
			{
				Vector3 Q(int a, int b) => EnvelopePoint(centre, radius, height, -90 + 180f * a / cLat, 2 * Mathf.PI * b / cLon);
				hull.Quad(Q(i, j), Q(i, j + 1), Q(i + 1, j + 1), Q(i + 1, j), (Q(i, j) + Q(i + 1, j + 1)) / 2 - centre);
			}
		}
		GameObject go = new GameObject("Envelope Collider") { layer = gameObject.layer };
		go.transform.SetParent(g.Root, false);
		MeshCollider collider = go.AddComponent<MeshCollider>();
		collider.sharedMesh = hull.Mesh($"{name} Collider");
		collider.convex = true;
		return g;
	}

	/// The flood lights: one on the outer side of each fan, shining out and down; one at each end of the keel, shining
	/// down; and two on the atrium's roof shining up onto the great envelope
	private void FloodLights()
	{
		Group g = new Group(this, "Flood Lights", transform);
		foreach (float sx in new[] { 1f, -1f })
		{
			foreach (float sz in new[] { 1f, -1f })
			{
				Vector3 at = FanCentre(sx, sz) + new Vector3(sx * (DuctR + 0.5f), -0.6f, 0);
				FloodLight(g, at, new Vector3(sx * 0.75f, -0.6f, sz * 0.25f), 55, 450);
			}
		}
		float keelY = WorksFloor - Slab - 0.9f;
		FloodLight(g, new Vector3(GalleryEast + 0.4f, keelY, 0), new Vector3(0.45f, -0.9f, 0), 70, 500);
		FloodLight(g, new Vector3(IntakeWest - 0.4f, keelY, 0), new Vector3(-0.45f, -0.9f, 0), 70, 500);
		foreach (float s in new[] { 1f, -1f })
		{
			Vector3 at = new Vector3(s * (AtriumR + T + 0.45f), AtriumH + 0.5f, 0);
			FloodLight(g, at, MainEnvelope - Vector3.up * 4 - at, 40, 120);
		}
		g.Flush();
		foreach (string glow in new[] { "Lenses" })
		{
			Transform part = g.Root.Find(glow);
			if (part)
			{
				_nightGlows.Add((part.GetComponent<Renderer>(), _m.FloodLens, _m.FloodLensOff));
			}
		}
		foreach (Transform envelope in transform.Find("Envelopes"))
		{
			Transform beacon = envelope.Find("Beacon");
			if (beacon)
			{
				_nightGlows.Add((beacon.GetComponent<Renderer>(), _m.Beacon, _m.BeaconOff));
			}
		}
		ShowNight(false);
	}

	/// A flood light: a dark housing with a glowing lens, and a real spot light whose light also scatters in the cloud
	/// out to its reach
	private void FloodLight(Group g, Vector3 at, Vector3 dir, float angle, float reach)
	{
		dir.Normalize();
		Quaternion turn = Quaternion.LookRotation(dir, Mathf.Abs(dir.y) > 0.9f ? Vector3.forward : Vector3.up);
		Bx(g.K("Housings", _m.SteelDark), at - dir * 0.25f, new Vector3(0.7f, 0.7f, 0.5f), turn);
		Bx(g.K("Lenses", _m.FloodLens), at + dir * 0.005f, new Vector3(0.58f, 0.58f, 0.02f), turn);
		Light light = Lamp(g, "Flood Light", at + dir * 0.15f, FloodColour, 160, 8, _nightLamps);
		light.type = LightType.Spot;
		light.spotAngle = angle;
		light.innerSpotAngle = angle * 0.6f;
		light.transform.localRotation = turn;
		_cloudLamps.Add(new CloudLocals.Lamp { Light = light, Reach = reach, Strength = 1.4f, Full = light.intensity });
	}

	/// The lenses and beacons glow only at night, with their lamps
	private void ShowNight(bool night)
	{
		_nightShown = night;
		foreach ((Renderer renderer, Material on, Material off) in _nightGlows)
		{
			if (renderer)
			{
				renderer.sharedMaterial = night ? on : off;
			}
		}
	}
}
