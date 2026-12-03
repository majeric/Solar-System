using UnityEngine;
using Kit = SpaceElevator.Kit;

/// The space elevator's glass car, built in code: its frame, glass, seats, ride panel, sliding door and colliders,
/// with the ElevatorCar on it. Shared by every lift that uses that car: the space elevator's two, and Fair Weather's
/// spoke lifts (FairWeather.FairWeatherHub). The caller places it and calls ElevatorCar.Setup.
public static class ElevatorCarKit
{
	/// The car's colours: the white frame, see-through glass, the seats, the seats' pedestals, the lit strips and the
	/// ride panel's screen
	public struct Look
	{
		public Material White, Clear, Seat, Dark, Light, Accent;
	}

	/// The lamps' colour: a cool white like their lit strips, no shadows
	private static readonly Color LampColour = new(0.86f, 0.95f, 1f);

	/// A car: a white frame round glass walls, roof and a glass floor panel, two seats facing out from the ribbon, the
	/// ride panel between them on the ribbon side, and a sliding glass door in the outward face. Built in the car's
	/// own space: floor centre at the origin, up the ribbon along y, out from the ribbon along z.
	public static ElevatorCar Build(string name, int layer, Look look)
	{
		const float w = ElevatorCar.Width / 2;
		const float d = ElevatorCar.Depth / 2;
		const float h = ElevatorCar.Height;
		const float door = ElevatorCar.Door / 2;
		const float doorHeight = ElevatorCar.DoorHeight;
		GameObject go = new GameObject(name) { layer = layer };
		Rigidbody rb = go.AddComponent<Rigidbody>();
		rb.isKinematic = true;
		rb.useGravity = false;
		rb.interpolation = RigidbodyInterpolation.Interpolate;
		rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;

		Kit frame = new Kit();
		Kit glass = new Kit();
		Kit seats = new Kit();
		Kit dark = new Kit();
		Kit lamp = new Kit();
		Kit screen = new Kit();
		void B(Kit kit, Vector3 c, Vector3 halfSize) => kit.Box(c, Vector3.right * halfSize.x, Vector3.up * halfSize.y, Vector3.forward * halfSize.z);

		// Floor: white, with a glass panel near the outward face to look down through
		B(frame, new Vector3(0, -0.15f, -0.8f), new Vector3(w, 0.15f, 1.2f));
		B(frame, new Vector3(0, -0.15f, 1.85f), new Vector3(w, 0.15f, 0.15f));
		foreach (float s in new[] { 1f, -1f })
		{
			B(frame, new Vector3(s * (w - 0.15f), -0.15f, 1.05f), new Vector3(0.15f, 0.15f, 0.65f));
		}
		B(glass, new Vector3(0, -0.15f, 1.05f), new Vector3(w - 0.3f, 0.15f, 0.65f));

		// Roof: a white rim round a glass panel
		foreach (float s in new[] { 1f, -1f })
		{
			B(frame, new Vector3(0, h + 0.15f, s * (d - 0.2f)), new Vector3(w, 0.15f, 0.2f));
			B(frame, new Vector3(s * (w - 0.2f), h + 0.15f, 0), new Vector3(0.2f, 0.15f, d - 0.4f));
		}

		B(glass, new Vector3(0, h + 0.15f, 0), new Vector3(w - 0.4f, 0.15f, d - 0.4f));

		// Corner posts, sills and head rails, glass side walls, and the outward face's glass either side of the door
		// The outward face's panes start inside the door's jambs (at their middle): started at the jambs' door-side
		// faces, each pane's end lay in that face and fought with it
		const float paneFrom = door + 0.05f;
		float pane = (w - 0.15f - paneFrom) / 2;
		foreach (float sx in new[] { 1f, -1f })
		{
			foreach (float sz in new[] { 1f, -1f })
			{
				B(frame, new Vector3(sx * (w - 0.075f), h / 2, sz * (d - 0.075f)), new Vector3(0.075f, h / 2, 0.075f));
			}
			B(frame, new Vector3(sx * (w - 0.05f), 0.05f, 0), new Vector3(0.05f, 0.05f, d));
			B(frame, new Vector3(sx * (w - 0.05f), h - 0.05f, 0), new Vector3(0.05f, 0.05f, d));
			B(glass, new Vector3(sx * (w - 0.05f), h / 2, 0), new Vector3(0.02f, h / 2 - 0.1f, d - 0.15f));
			B(glass, new Vector3(sx * (paneFrom + pane), h / 2, d - 0.05f), new Vector3(pane, h / 2 - 0.1f, 0.02f));
			B(frame, new Vector3(sx * (door + 0.05f), h / 2, d - 0.05f), new Vector3(0.05f, h / 2, 0.06f));   // door jambs
		}

		B(frame, new Vector3(0, 0.05f, d - 0.05f), new Vector3(w, 0.05f, 0.05f));
		B(frame, new Vector3(0, h - 0.05f, d - 0.05f), new Vector3(w, 0.05f, 0.05f));
		B(glass, new Vector3(0, (doorHeight + h - 0.1f) / 2, d - 0.05f), new Vector3(door, (h - 0.1f - doorHeight) / 2, 0.02f));   // over the door
		// The ribbon side: white to waist height (the panel's wall), glass above
		B(frame, new Vector3(0, 0.5f, -(d - 0.05f)), new Vector3(w, 0.5f, 0.05f));
		B(frame, new Vector3(0, h - 0.05f, -(d - 0.05f)), new Vector3(w, 0.05f, 0.05f));
		B(glass, new Vector3(0, (1 + h - 0.1f) / 2, -(d - 0.05f)), new Vector3(w - 0.15f, (h - 0.1f - 1) / 2, 0.02f));

		// Lamps along the roof's rim, each strip with a real light under it (so a car rising through the night is lit)
		foreach (float s in new[] { 1f, -1f })
		{
			B(lamp, new Vector3(0, h - 0.02f, s * (d - 0.35f)), new Vector3(w - 0.6f, 0.02f, 0.05f));
			Lamp("Car Light", go.transform, new Vector3(0, h - 0.3f, s * (d - 0.5f)), 8, 1.2f);
		}

		// The ride panel: a white console on the ribbon side with a lit screen
		B(frame, new Vector3(0, 0.55f, -(d - 0.25f)), new Vector3(0.4f, 0.55f, 0.15f));
		B(screen, new Vector3(0, 0.95f, -(d - 0.41f)), new Vector3(0.3f, 0.15f, 0.01f));

		// The seats, facing out through the glass
		float[] seatX = new[] { -1.7f, 1.7f };
		foreach (float sx in seatX)
		{
			B(seats, new Vector3(sx, 0.5f, -1.15f), new Vector3(0.32f, 0.06f, 0.3f));
			B(seats, new Vector3(sx, 0.95f, -1.47f), new Vector3(0.32f, 0.4f, 0.05f));
			B(dark, new Vector3(sx, 0.22f, -1.15f), new Vector3(0.1f, 0.22f, 0.1f));
		}

		Part("Frame", frame, look.White, go.transform);
		Part("Glass", glass, look.Clear, go.transform);
		Part("Seats", seats, look.Seat, go.transform);
		Part("Pedestals", dark, look.Dark, go.transform);
		Part("Lamps", lamp, look.Light, go.transform);
		Part("Screen", screen, look.Accent, go.transform);

		// The sliding door: a glass leaf just outside the outward face, sliding along it
		GameObject leaf = new GameObject("Door") { layer = layer };
		leaf.transform.SetParent(go.transform, false);
		Kit leafGlass = new Kit();
		Kit leafFrame = new Kit();
		// As the platform doors' leaves: the glass ends inside the stiles and the top bar, the top bar between the stiles
		B(leafGlass, new Vector3(0, doorHeight / 2 - 0.02f, d + 0.03f), new Vector3(door - 0.03f, doorHeight / 2 - 0.02f, 0.02f));
		foreach (float s in new[] { 1f, -1f })
		{
			B(leafFrame, new Vector3(s * (door - 0.03f), doorHeight / 2, d + 0.03f), new Vector3(0.03f, doorHeight / 2, 0.03f));
		}
		B(leafFrame, new Vector3(0, doorHeight - 0.04f, d + 0.03f), new Vector3(door - 0.06f, 0.04f, 0.03f));
		Part("Glass", leafGlass, look.Clear, leaf.transform);
		Part("Frame", leafFrame, look.White, leaf.transform);

		// Colliders: floor, roof and walls, the doorway left open; the door's own, switched on while it's shut
		void Wall(Vector3 centre, Vector3 size)
		{
			BoxCollider box = go.AddComponent<BoxCollider>();
			box.center = centre;
			box.size = size;
		}

		Wall(new Vector3(0, -0.15f, 0), new Vector3(2 * w, 0.3f, 2 * d));
		Wall(new Vector3(0, h + 0.15f, 0), new Vector3(2 * w, 0.3f, 2 * d));
		foreach (float s in new[] { 1f, -1f })
		{
			Wall(new Vector3(s * (w - 0.05f), h / 2, 0), new Vector3(0.1f, h, 2 * d));
		}
		Wall(new Vector3(0, h / 2, -(d - 0.05f)), new Vector3(2 * w, h, 0.1f));
		float piece = w - door;
		foreach (float s in new[] { 1f, -1f })
		{
			Wall(new Vector3(s * (door + piece / 2), h / 2, d - 0.05f), new Vector3(piece, h, 0.1f));
		}
		Wall(new Vector3(0, (doorHeight + h) / 2, d - 0.05f), new Vector3(2 * door, h - doorHeight, 0.1f));
		BoxCollider shut = go.AddComponent<BoxCollider>();
		shut.center = new Vector3(0, doorHeight / 2, d - 0.05f);
		shut.size = new Vector3(2 * door, doorHeight, 0.1f);

		ElevatorCar car = go.AddComponent<ElevatorCar>();
		car.Body = rb;
		car.SetDoor(shut, leaf.transform);

		// The ride panel's zone, in front of the console
		ElevatorPanel panel = Zone(go.transform, "Ride Panel", new Vector3(0, 1, -1.2f), new Vector3(1.2f, 2, 1.2f)).AddComponent<ElevatorPanel>();
		panel.car = car;
		panel.stop = -1;
		car.Panel = panel;

		// The seats' zones, and each seat's eye point (where the seated camera goes, facing out)
		for (int k = 0; k < seatX.Length; k++)
		{
			Transform eye = new GameObject("Eye").transform;
			eye.SetParent(go.transform, false);
			eye.localPosition = new Vector3(seatX[k], 1.25f, -1.1f);
			ElevatorSeat seat = Zone(go.transform, $"Seat {k + 1}", new Vector3(seatX[k], 1, -0.9f), new Vector3(1.1f, 2, 1.4f)).AddComponent<ElevatorSeat>();
			seat.car = car;
			seat.eye = eye;
			seat.standLocal = new Vector3(seatX[k], 1.05f, -0.4f);
			car.AddSeat(seat);
		}

		return car;
	}

	private static void Part(string name, Kit kit, Material material, Transform parent)
	{
		GameObject go = new GameObject(name) { layer = parent.gameObject.layer };
		go.transform.SetParent(parent, false);
		go.AddComponent<MeshFilter>().sharedMesh = kit.Mesh(name);
		go.AddComponent<MeshRenderer>().sharedMaterial = material;
	}

	/// A real light at a lamp: a point light, local to its parent
	private static void Lamp(string name, Transform parent, Vector3 localPosition, float range, float intensity)
	{
		GameObject go = new GameObject(name) { layer = parent.gameObject.layer };
		go.transform.SetParent(parent, false);
		go.transform.localPosition = localPosition;
		Light light = go.AddComponent<Light>();
		light.type = LightType.Point;
		light.color = LampColour;
		light.range = range;
		light.intensity = intensity;
		light.shadows = LightShadows.None;
	}

	private static GameObject Zone(Transform parent, string name, Vector3 centre, Vector3 size)
	{
		GameObject zone = new GameObject(name) { layer = parent.gameObject.layer };
		zone.transform.SetParent(parent, false);
		zone.transform.localPosition = centre;
		BoxCollider box = zone.AddComponent<BoxCollider>();
		box.isTrigger = true;
		box.size = size;
		return zone;
	}
}
