using System.Collections.Generic;
using UnityEngine;

/// A camera for agents to look round with, free of the player's physics (Majeric, 2026-10-27: "You need an accurate
/// means of looking around when landscaping"). It takes the game's own camera (its near/far split and effects) off the
/// astronaut and holds it at a place in a body's frame, so it turns with the planet and the floating origin follows it.
/// The astronaut is held where it stood, in the body's frame, until the camera lets go. The camera can fly a straight
/// line over the ground at a set height and speed, for fly-overs that can be repeated exactly (the refresh log).
/// Driven by `python tools/unity.py cam ...`
[DefaultExecutionOrder(10000)]
public class TestCamera : MonoBehaviour
{
	/// The one holding the camera, or null
	public static TestCamera Active { get; private set; }

	/// What the last call did, or why it couldn't
	public static string Report { get; private set; } = "";

	/// Whether a fly-over is under way
	public static bool Flying => Active && Active.flying;

	/// The frame times of the last fly-over or hold, once it is done: average, 95th percentile and worst (ms), and
	/// how many frames were over 33 ms (the red) and over 100 ms
	public static string Stats { get; private set; } = "";

	/// Whether a hold is being measured
	public static bool Holding => Active && Active.holdUntil > 0;

	/// Whether everything built round the camera has been
	public static bool WorldSettled
	{
		get
		{
			Layout.LayoutCellGround ground = Layout.LayoutCellGround.For(Planet());
			Layout.LayoutEdges edges = FindFirstObjectByType<Layout.LayoutEdges>();
			Layout.LayoutRivers rivers = FindFirstObjectByType<Layout.LayoutRivers>();
			return (!ground || ground.Settled) && (!edges || edges.Settled) && (!rivers || rivers.Settled);
		}
	}

	/// How quickly the height over the ground follows the ground below (per second): smooth, but never far behind
	private const float HeightFollow = 3;

	private CelestialBody body;
	private IRotatingFrame frame;
	private Camera cam;
	private Transform oldParent;
	private Vector3 oldLocalPosition;
	private Quaternion oldLocalRotation;
	private readonly List<Behaviour> paused = new List<Behaviour>();
	private Rigidbody held;
	private bool heldWasKinematic;
	private Vector3 heldLocal;
	private Quaternion heldLocalRotation;

	/// The camera's place and turn in the body's frame
	private Vector3 position;
	private Quaternion rotation;

	private bool flying;
	private readonly List<float> frameMs = new List<float>();
	private float holdUntil;
	private Vector3 flyStart, flyAxis;
	private float flyTravelled, flyDistance, flySpeed, flyHeight, flyPitch, flyAbove;

	/// Held over a cell: the way up there, and how high over the ground (0: not)
	private Vector3 cellUp;
	private float cellHeight;

	/// As high over the planet's radius as the camera goes over a cell: the layout stops building past 1500 m
	private const float HighestOverCell = 1400;

	/// Takes the camera and holds it over the astronaut: height (m) over the ground, heading (degrees from north),
	/// pitch (degrees down)
	public static string AboveAstronaut(float height, float heading, float pitch)
	{
		PlayerController player = GameWorld.CurrentOrScene.ActivePlayer;
		if (!player)
		{
			return Report = "no astronaut";
		}
		if (!Take(player.transform.position))
		{
			return Report;
		}
		Vector3 up = Active.body.transform.InverseTransformPoint(player.transform.position).normalized;
		return Active.Hover(up, height, heading, pitch);
	}

	/// Takes the camera and holds it at a body-local position, looking at a body-local point (on the body nearest
	/// the astronaut)
	public static string Place(Vector3 local, Vector3 target)
	{
		PlayerController player = GameWorld.CurrentOrScene.ActivePlayer;
		if (!Take(player ? player.transform.position : Vector3.zero))
		{
			return Report;
		}
		Active.flying = false;
		Active.cellHeight = 0;
		Active.position = local;
		Active.rotation = Quaternion.LookRotation(target - local, local.normalized);
		return Report = $"placed at {local}, looking at {target}";
	}

	/// Flies from where the camera is now along a heading (degrees from north) for a distance (m) at a speed (m/s),
	/// height (m) over the ground, looking ahead and pitch (degrees) down
	public static string Fly(float heading, float distance, float speed, float height, float pitch)
	{
		if (!Active)
		{
			return Report = "take the camera first (AboveAstronaut or Place)";
		}
		TestCamera t = Active;
		Vector3 up = t.position.normalized;
		Vector3 ahead = Ahead(up, heading);
		t.flyStart = up;
		t.flyAxis = Vector3.Cross(up, ahead).normalized;
		t.flyTravelled = 0;
		t.flyDistance = distance;
		t.flySpeed = Mathf.Max(0.1f, speed);
		t.flyHeight = height;
		t.flyPitch = pitch;
		t.flyAbove = t.position.magnitude - t.GroundRadius(up);
		t.flying = true;
		t.cellHeight = 0;
		t.frameMs.Clear();
		RefreshLog.Write("test camera", $"flying {distance:F0} m at {speed:F0} m/s, {height:F0} m up, heading {heading:F0}");
		return Report = $"flying {distance:F0} m on heading {heading:F0} at {speed:F0} m/s, {height:F0} m over the ground ({distance / t.flySpeed:F0} s)";
	}

	/// Takes the camera and holds it straight above a cell of Humble Abode's world layout, north at the top, high enough
	/// for all of the cell to fit a square view of this field of view (degrees). Whether it could; Report says
	public static bool OverCell(int cell, float fieldOfView)
	{
		Layout.WorldCells cells = TestSites.LayoutCells();
		if (cells == null || cell < 0 || cell >= cells.Count)
		{
			Report = cells == null ? "the world layout's cells aren't made" : $"no cell {cell}";
			return false;
		}
		CelestialBody planet = Planet();
		if (!planet)
		{
			Report = "no Humble Abode";
			return false;
		}
		if (Active && Active.body != planet)
		{
			Report = "not while the camera is held over another body: give it back first";
			return false;
		}
		if (!Take(planet.transform.position))
		{
			return false;
		}

		TestCamera t = Active;
		t.flying = false;
		t.cellHeight = CellView(cells, cell, fieldOfView, out t.cellUp, out float across);
		t.rotation = Look(t.cellUp, Ahead(t.cellUp, 0), 90);
		Report = $"over cell {cell}, {across:F0} m across, {t.cellHeight:F0} m up";
		return true;
	}

	/// Where to see the cell the player is in from straight above, north at the top, in a square view of this field of
	/// view (degrees), in the world's space: nothing is moved, and the cell round the player is built already. Whether
	/// the player is over the world layout; Report says
	public static bool AbovePlayersCell(float fieldOfView, out int cell, out Vector3 eye, out Quaternion look)
	{
		cell = -1;
		eye = Vector3.zero;
		look = Quaternion.identity;
		Layout.WorldCells cells = TestSites.LayoutCells();
		CelestialBody planet = Planet();
		if (cells == null || !planet)
		{
			Report = "the world layout isn't here";
			return false;
		}
		PlayerController player = GameWorld.CurrentOrScene.ActivePlayer;
		Ship ship = Ship.Flown;
		Vector3 at = player ? player.transform.position : ship ? ship.transform.position : Camera.main.transform.position;
		Vector3 local = planet.transform.InverseTransformPoint(at);
		if (local.magnitude > planet.radius + HighestOverCell)
		{
			Report = "not over Humble Abode";
			return false;
		}

		cell = cells.CellAt(local.normalized * cells.Seeds[0].magnitude);
		float height = CellView(cells, cell, fieldOfView, out Vector3 up, out float across);
		eye = planet.transform.TransformPoint(up * Mathf.Min(GroundRadius(planet, up) + height, planet.radius + HighestOverCell));
		look = planet.transform.rotation * Look(up, Ahead(up, 0), 90);
		Report = $"cell {cell}, {across:F0} m across, seen from {height:F0} m up";
		return true;
	}

	/// How high over a cell all of it fits a square view, the way up over its middle, and how far across it is (m)
	private static float CellView(Layout.WorldCells cells, int cell, float fieldOfView, out Vector3 up, out float across)
	{
		int count = cells.CornerCount(cell);
		Vector3 sum = Vector3.zero;
		for (int k = 0; k < count; k++)
		{
			sum += cells.Corner(cell, k);
		}
		Vector3 middle = sum / count;
		float reach = 0;
		for (int k = 0; k < count; k++)
		{
			reach = Mathf.Max(reach, Vector3.Distance(cells.Corner(cell, k), middle));
		}
		up = middle.normalized;
		across = reach * 2;
		return reach * 1.1f / Mathf.Tan(fieldOfView * 0.5f * Mathf.Deg2Rad);
	}

	/// The way up over a cell's middle, in the planet's frame
	public static Vector3 CellMiddle(int cell)
	{
		CellView(TestSites.LayoutCells(), cell, 60, out Vector3 up, out float _);
		return up;
	}

	/// Takes the camera and holds it over the middle of a cell of Humble Abode's world layout, for a cell too full to stand
	/// in (TestSites finds no flat ground there): height (m) over the ground, heading (degrees from north), pitch (degrees
	/// down). Whether it could; Report says
	public static bool AboveCell(int cell, float height, float heading, float pitch)
	{
		if (!OverCell(cell, 60))
		{
			return false;
		}
		Active.Hover(CellMiddle(cell), height, heading, pitch);
		return true;
	}

	/// Moves the held astronaut (world space, physics pose), who carries on from there when the camera lets go
	public static void PutHeld(Vector3 position, Quaternion rotation)
	{
		if (!Active || !Active.held)
		{
			return;
		}
		TestCamera t = Active;
		t.held.transform.SetPositionAndRotation(position, rotation);
		t.held.position = position;
		t.held.rotation = rotation;
		t.heldLocal = t.frame.ToLocal(position);
		t.heldLocalRotation = Quaternion.Inverse(t.frame.PhysicsRotation) * rotation;
		Physics.SyncTransforms();
	}

	public static CelestialBody Planet()
	{
		foreach (CelestialBody b in Object.FindObjectsByType<CelestialBody>(FindObjectsSortMode.None))
		{
			if (b.bodyName == "Humble Abode")
			{
				return b;
			}
		}
		return null;
	}

	/// The sun's height where the camera is (-1 midnight, 1 overhead)
	public static float SunHeight()
	{
		if (!Active)
		{
			return 0;
		}
		Vector3 up = (Active.cam.transform.position - Active.body.transform.position).normalized;
		foreach (CelestialBody b in Object.FindObjectsByType<CelestialBody>(FindObjectsSortMode.None))
		{
			if (b.bodyType == CelestialBody.BodyType.Sun)
			{
				return Vector3.Dot(up, (b.Position - Active.cam.transform.position).normalized);
			}
		}
		return 0;
	}

	/// Measures the frame times for a while with the camera where it is
	public static string Hold(float seconds)
	{
		if (!Active)
		{
			return Report = "take the camera first (AboveAstronaut or Place)";
		}
		Active.frameMs.Clear();
		Active.holdUntil = Time.unscaledTime + seconds;
		return Report = $"holding for {seconds:F0} s";
	}

	private void Measured(string what)
	{
		if (frameMs.Count == 0)
		{
			Stats = what + ": no frames";
			return;
		}
		List<float> sorted = new List<float>(frameMs);
		sorted.Sort();
		float sum = 0;
		int red = 0, stalls = 0;
		foreach (float ms in frameMs)
		{
			sum += ms;
			red += ms > 33.3f ? 1 : 0;
			stalls += ms > 100 ? 1 : 0;
		}
		Stats = $"{what}: {frameMs.Count} frames, average {sum / frameMs.Count:F1} ms, 95th percentile {sorted[(int)(sorted.Count * 0.95f)]:F1} ms, worst {sorted[sorted.Count - 1]:F1} ms, {red} over 33 ms, {stalls} over 100 ms";
		RefreshLog.Write("test camera", Stats);
	}

	/// Gives the camera back to the astronaut, who carries on from where it stood
	public static string Release()
	{
		if (!Active)
		{
			return Report = "not holding the camera";
		}
		if (Application.isPlaying)
		{
			Destroy(Active);
		}
		else
		{
			// Destroy is refused outside play, and OnDestroy doesn't run there
			GameObject go = Active.gameObject;
			Active.GiveBack();
			DestroyImmediate(go);
		}
		return Report = "camera given back";
	}

	/// The camera's place now, in the body's frame, and how high over the ground
	public static string Where()
	{
		if (!Active)
		{
			return "not holding the camera";
		}
		Vector3 up = Active.position.normalized;
		return $"at {Active.position} on {Active.body.name}, {Active.position.magnitude - Active.GroundRadius(up):F0} m over the ground" +
		       (Active.flying ? $", flying ({Active.flyTravelled:F0} of {Active.flyDistance:F0} m)" : "");
	}

	private static bool Take(Vector3 near)
	{
		// Outside play it would stay in the open scene, the astronaut switched off, and every Play would copy that
		if (!Application.isPlaying)
		{
			Report = "the test camera only works in play";
			return false;
		}
		if (Active)
		{
			return true;
		}
		Camera main = Camera.main;
		if (!main)
		{
			Report = "no main camera";
			return false;
		}
		CelestialBody nearest = null;
		float best = float.MaxValue;
		foreach (CelestialBody b in Object.FindObjectsByType<CelestialBody>(FindObjectsSortMode.None))
		{
			float d = Vector3.Distance(b.transform.position, near) - b.radius;
			if (d < best)
			{
				best = d;
				nearest = b;
			}
		}
		if (!nearest)
		{
			Report = "no body";
			return false;
		}

		GameObject go = new GameObject("Test Camera");
		TestCamera t = go.AddComponent<TestCamera>();
		Active = t;
		t.body = nearest;
		t.frame = CrewFrames.Of(nearest);
		t.cam = main;
		t.oldParent = main.transform.parent;
		t.oldLocalPosition = main.transform.localPosition;
		t.oldLocalRotation = main.transform.localRotation;
		t.position = nearest.transform.InverseTransformPoint(main.transform.position);
		t.rotation = Quaternion.Inverse(nearest.transform.rotation) * main.transform.rotation;

		// The astronaut still, and nothing of theirs steering the camera
		PlayerController player = GameWorld.CurrentOrScene.ActivePlayer;
		if (player)
		{
			if (player.enabled)
			{
				player.enabled = false;
				t.paused.Add(player);
			}
			t.held = player.GetComponent<Rigidbody>();
			if (t.held)
			{
				t.heldWasKinematic = t.held.isKinematic;
				t.heldLocal = t.frame.ToLocal(t.held.position);
				t.heldLocalRotation = Quaternion.Inverse(t.frame.PhysicsRotation) * t.held.rotation;
				t.held.isKinematic = true;
			}
		}
		main.transform.SetParent(nearest.transform, true);
		RefreshLog.Body = nearest.transform;
		RefreshLog.Write("test camera", "taken");
		return true;
	}

	private string Hover(Vector3 up, float height, float heading, float pitch)
	{
		flying = false;
		cellHeight = 0;
		position = up * (GroundRadius(up) + height);
		rotation = Look(up, Ahead(up, heading), pitch);
		return Report = $"over the astronaut, {height:F0} m up, heading {heading:F0}, {pitch:F0} down";
	}

	/// North along the ground at a point (towards the body's own up axis), turned by a heading
	private static Vector3 Ahead(Vector3 up, float heading)
	{
		Vector3 north = Vector3.ProjectOnPlane(Vector3.up, up);
		if (north.sqrMagnitude < 1e-6f)
		{
			north = Vector3.ProjectOnPlane(Vector3.forward, up);
		}
		return Quaternion.AngleAxis(heading, up) * north.normalized;
	}

	private static Quaternion Look(Vector3 up, Vector3 ahead, float pitch)
	{
		return Quaternion.AngleAxis(pitch, Vector3.Cross(up, ahead)) * Quaternion.LookRotation(ahead, up);
	}

	/// The ground's distance from the body's centre under a direction (body-local), by a ray down from high above;
	/// the body's radius if nothing is hit
	private float GroundRadius(Vector3 up) => GroundRadius(body, up);

	private static float GroundRadius(CelestialBody body, Vector3 up)
	{
		float top = body.radius + 5000;
		Vector3 from = body.transform.TransformPoint(up * top);
		Vector3 down = body.transform.TransformDirection(-up);
		RaycastHit[] hits = Physics.RaycastAll(from, down, top, ~0, QueryTriggerInteraction.Ignore);
		float nearest = float.MaxValue;
		foreach (RaycastHit hit in hits)
		{
			// (not the astronaut, the ship or anything else that moves)
			if ((hit.rigidbody && !hit.rigidbody.isKinematic) || hit.collider.GetComponentInParent<PlayerController>())
			{
				continue;
			}
			nearest = Mathf.Min(nearest, hit.distance);
		}
		return nearest == float.MaxValue ? body.radius : top - nearest;
	}

	private void FixedUpdate()
	{
		if (held && frame != null)
		{
			held.MovePosition(frame.ToWorld(heldLocal));
			held.MoveRotation(frame.PhysicsRotation * heldLocalRotation);
		}
	}

	private void LateUpdate()
	{
		if (!cam)
		{
			Destroy(this);
			return;
		}
		if (holdUntil > 0)
		{
			frameMs.Add(Time.unscaledDeltaTime * 1000);
			if (Time.unscaledTime >= holdUntil)
			{
				holdUntil = 0;
				Measured("hold");
			}
		}
		if (flying)
		{
			frameMs.Add(Time.unscaledDeltaTime * 1000);
			flyTravelled = Mathf.Min(flyDistance, flyTravelled + flySpeed * Time.unscaledDeltaTime);
			float angle = flyTravelled / body.radius * Mathf.Rad2Deg;
			Vector3 up = Quaternion.AngleAxis(angle, flyAxis) * flyStart;
			Vector3 ahead = Vector3.Cross(flyAxis, up).normalized;
			flyAbove = Mathf.Lerp(flyAbove, flyHeight, 1 - Mathf.Exp(-HeightFollow * Time.unscaledDeltaTime));
			float ground = GroundRadius(up);
			position = up * (ground + Mathf.Max(flyAbove, 2));
			rotation = Look(up, ahead, flyPitch);
			if (flyTravelled >= flyDistance)
			{
				flying = false;
				RefreshLog.Write("test camera", "fly-over done");
				Measured("fly-over");
			}
		}
		if (cellHeight > 0)
		{
			// (each frame: the ground under it may only just have arrived)
			position = cellUp * Mathf.Min(GroundRadius(cellUp) + cellHeight, body.radius + HighestOverCell);
		}
		if (cam.transform.parent != body.transform)
		{
			cam.transform.SetParent(body.transform, false);
		}
		cam.transform.localPosition = position;
		cam.transform.localRotation = rotation;
	}

	private void OnDestroy()
	{
		GiveBack();
		Destroy(gameObject);
	}

	private void GiveBack()
	{
		if (Active == this)
		{
			Active = null;
		}
		if (cam)
		{
			cam.transform.SetParent(oldParent, false);
			cam.transform.localPosition = oldLocalPosition;
			cam.transform.localRotation = oldLocalRotation;
		}
		if (held)
		{
			held.isKinematic = heldWasKinematic;
			if (!heldWasKinematic && frame != null)
			{
				held.linearVelocity = frame.VelocityAt(held.position);
			}
		}
		foreach (Behaviour b in paused)
		{
			if (b)
			{
				b.enabled = true;
			}
		}
		RefreshLog.Write("test camera", "given back");
	}
}
