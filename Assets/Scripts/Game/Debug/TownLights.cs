using System.Collections;
using System.Collections.Generic;
using Layout;
using UnityEngine;

/// The URP look test's town at night, from the cell plans: street lamps along the town's paths, bollards along its edge
/// and terrace paths, lamps along the lanes round it, and rough white terraced blocks on its plots (the layout world's
/// towns have no buildings standing yet) with lit windows. Each lamp is a real Light and a visible fitting; each lit
/// window front a real Light and emissive glass. Not the game's: rough on purpose, and the same code in the built-in
/// and URP versions, so the two are compared on the same town.
///
/// Forward+ draws at most 256 lights a camera, so the nearest MostLit in view are switched on, a few times a second.
public class TownLights : MonoBehaviour
{
	/// The most Lights on at once: Forward+'s 256 a camera, less the sun's two and the world's own lamps
	public static int MostLit = 230;

	public static TownLights Instance { get; private set; }
	public static string Report { get; private set; } = "";
	public static bool Ready { get; private set; }
	public static int LightsOn { get; private set; }
	public static Vector3 FocusLocal { get; private set; }
	public static Vector3 StreetLocal { get; private set; }
	public static Vector3 StreetAheadLocal { get; private set; }

	/// Lamp tuning, settable in play. Built-in and URP fall off differently (see Tune)
	public static float StreetIntensity = 30, StreetRange = 24, BollardIntensity = 5, BollardRange = 8, WindowIntensity = 7, WindowRange = 11, LaneIntensity = 30, LaneRange = 24;

	/// The fittings' own brightness (emission)
	public static float LampGlow = 8, WindowGlow = 3;

	/// What the last lamp choice cost, ms: this test's own overhead, at 4 Hz
	public static double ChooseMs { get; private set; }

	private const string Folder = "Assets/Generated/Layout";
	private const float StreetEvery = 21, EdgeEvery = 14, LaneEvery = 36, FloorHeight = 3.2f, WindowEvery = 3.4f;

	private enum Kind
	{
		Street,
		Bollard,
		Window,
		Lane,
	}

	private class Spot
	{
		public Kind kind;
		public Vector3 local;
		public Light light;
		public float distance;
	}

	/// One cell's mesh for one material, under building
	private class Part
	{
		public readonly List<Vector3> vertices = new List<Vector3>();
		public readonly List<Vector3> normals = new List<Vector3>();
		public readonly List<int> triangles = new List<int>();
	}

	private enum Surface
	{
		Wall,
		Planting,
		Metal,
		Lamp,
		LitWindow,
		DarkWindow,
		Count,
	}

	private readonly List<Spot> spots = new List<Spot>();
	private readonly List<(Vector3 centre, Vector3 along, Vector3 right, float length, float width)> footprints = new List<(Vector3 centre, Vector3 along, Vector3 right, float length, float width)>();
	private readonly List<Spot> chosen = new List<Spot>();
	private Material[] materials;
	private CelestialBody body;
	private float next;
	private bool night;
	private int buildings, windows;

	/// Builds the town round a settlement's cell, or round the astronaut if cell is below 0
	public static string Make(int cell = -1)
	{
		if (Instance)
		{
			return "already made: " + Report;
		}
		GameObject go = new GameObject("Town Lights");
		TownLights town = go.AddComponent<TownLights>();
		town.StartCoroutine(town.Build(cell));
		return "building";
	}

	private void Awake()
	{
		Instance = this;
		Ready = false;
		FocusLocal = Vector3.zero;
	}

	private IEnumerator Build(int startCell)
	{
		foreach (CelestialBody b in FindObjectsByType<CelestialBody>(FindObjectsSortMode.None))
		{
			if (b.bodyName == "Humble Abode")
			{
				body = b;
			}
		}
		CelestialBodyGenerator generator = body ? body.GetComponentInChildren<CelestialBodyGenerator>() : null;
		if (!generator)
		{
			Report = "no Humble Abode";
			yield break;
		}
		transform.SetParent(body.transform, false);
		WorldCells cells = WorldCells.FromBytes(System.IO.File.ReadAllBytes($"{Folder}/{body.bodyName} Cells.bytes"));
		WorldSettlements settlements = WorldSettlements.FromBytes(System.IO.File.ReadAllBytes($"{Folder}/{body.bodyName} Settlements.bytes"));
		using CellPack.Reader reader = new CellPack.Reader($"{Folder}/{body.bodyName} Cells Plan.pack");

		if (startCell < 0)
		{
			PlayerController player = GameWorld.CurrentOrScene.ActivePlayer;
			if (!player)
			{
				startCell = settlements.Places[0].centre;
			}
		}
		if (startCell < 0)
		{
			PlayerController player = GameWorld.CurrentOrScene.ActivePlayer;
			Vector3 local = body.transform.InverseTransformPoint(player.transform.position).normalized;
			startCell = cells.CellAt(local * cells.Seeds[0].magnitude);
		}
		int settlement = settlements.SettlementOf[startCell];
		if (settlement < 0)
		{
			Report = $"cell {startCell} is in no settlement";
			yield break;
		}
		Settlement place = settlements.Places[settlement];

		MakeMaterials();
		HashSet<Vector3Int> seen = new HashSet<Vector3Int>();
		foreach (int cell in place.cells)
		{
			CellPlan plan = reader.Read(cell);
			Part[] parts = new Part[(int)Surface.Count];
			for (int i = 0; i < parts.Length; i++)
			{
				parts[i] = new Part();
			}
			List<Vector3> directions = new List<Vector3>();
			List<(Vector2 at, Vector2 facing, Kind kind)> lamps = new List<(Vector2 at, Vector2 facing, Kind kind)>();
			PlanLamps(plan, seen, lamps);
			foreach ((Vector2 at, Vector2 facing, Kind kind) lamp in lamps)
			{
				directions.Add(plan.ToWorld(lamp.at).normalized);
			}
			int lampCount = directions.Count;
			List<(Vector2 centre, Vector2 axis, float length, float width, int ring)> blocks = PlanBlocks(plan);
			foreach ((Vector2 centre, Vector2 axis, float length, float width, int ring) block in blocks)
			{
				directions.Add(plan.ToWorld(block.centre).normalized);
			}
			if (directions.Count == 0)
			{
				continue;
			}

			// The ground as LayoutEdges asks it: the planet's planned heights, then the layout's edits
			Vector3[] directionArray = directions.ToArray();
			float[] heights = null;
			bool answered = false;
			ComputeBuffer directionBuffer = new ComputeBuffer(directionArray.Length, sizeof(float) * 3);
			ComputeBuffer heightBuffer = new ComputeBuffer(directionArray.Length, sizeof(float));
			directionBuffer.SetData(directionArray);
			generator.body.shape.RequestPlannedHeights(directionBuffer, heightBuffer, got =>
			{
				heights = got;
				answered = true;
			});
			while (!answered)
			{
				yield return null;
			}
			directionBuffer.Release();
			heightBuffer.Release();
			if (heights == null)
			{
				continue;
			}
			LayoutGround.For(body).Edit(directionArray, heights);
			float scale = generator.BodyScale;
			Vector3 origin = directionArray[0] * (heights[0] * scale);
			GameObject holder = new GameObject($"Cell {cell}");
			holder.transform.SetParent(transform, false);
			holder.transform.localPosition = origin;

			for (int i = 0; i < lampCount; i++)
			{
				Vector3 at = directionArray[i] * (heights[i] * scale);
				Vector3 up = at.normalized;
				Vector3 ahead = Vector3.ProjectOnPlane(plan.ToWorld(lamps[i].at + lamps[i].facing) - plan.ToWorld(lamps[i].at), up).normalized;
				Fitting(parts, at - origin, up, ahead, lamps[i].kind, holder.transform, i);
			}
			for (int i = 0; i < blocks.Count; i++)
			{
				int n = lampCount + i;
				Vector3 at = directionArray[n] * (heights[n] * scale);
				Vector3 up = at.normalized;
				Vector3 along = Vector3.ProjectOnPlane(plan.ToWorld(blocks[i].centre + blocks[i].axis) - plan.ToWorld(blocks[i].centre), up).normalized;
				Block(parts, at - origin, up, along, blocks[i].length, blocks[i].width, blocks[i].ring, Hash(cell, i), holder.transform);
			}
			Finish(holder, parts);
			if (cell == place.centre || FocusLocal == Vector3.zero)
			{
				FocusLocal = origin;
			}
			yield return null;
		}
		ChooseStreet();
		int lit = 0;
		foreach (Spot spot in spots)
		{
			lit += spot.kind == Kind.Window ? 0 : 1;
		}
		Report = $"settlement {settlement} ({place.kind}, {place.cells.Length} cells): {lit} lamps, {spots.Count - lit} window lights, {buildings} blocks, {windows} windows, {spots.Count} real lights; centre cell {place.centre}";
		Ready = true;
	}

	private static uint Hash(int a, int b)
	{
		uint h = (uint)(a * 73856093) ^ (uint)(b * 19349663);
		h ^= h >> 13;
		h *= 0x5bd1e995;
		return h ^ (h >> 15);
	}

	/// Where the fittings stand: staggered along the streets, bollards along the edge and terrace paths, lamps along the lanes
	private static void PlanLamps(CellPlan plan, HashSet<Vector3Int> seen, List<(Vector2 at, Vector2 facing, Kind kind)> lamps)
	{
		foreach (CellPath way in plan.paths)
		{
			Vector2 along = way.b - way.a;
			if (along.magnitude < 5 || !seen.Add(Vector3Int.RoundToInt(plan.ToWorld((way.a + way.b) / 2))))
			{
				continue;
			}
			Vector2 dir = along.normalized;
			Vector2 side = new Vector2(-dir.y, dir.x);
			bool street = way.kind == PathKind.Street;
			float every = street ? StreetEvery : EdgeEvery;
			int count = Mathf.Max(1, Mathf.RoundToInt(along.magnitude / every));
			for (int i = 0; i < count; i++)
			{
				float sign = i % 2 == 0 ? 1 : -1;
				Vector2 at = way.a + along * ((i + 0.5f) / count) + side * (sign * (way.width / 2 + 1));
				lamps.Add((at, side * -sign, street ? Kind.Street : Kind.Bollard));
			}
		}
		for (int k = 0; k < plan.corners.Length; k++)
		{
			if (plan.edges[k] != EdgeKind.Lane || plan.cell > plan.neighbours[k])
			{
				continue;
			}
			Vector2 a = plan.NodeAt(k), b = plan.NodeAt((k + 1) % plan.corners.Length);
			Vector2 along = b - a;
			if (along.magnitude < 10)
			{
				continue;
			}
			Vector2 side = new Vector2(-along.y, along.x).normalized;
			int count = Mathf.Max(1, Mathf.RoundToInt(along.magnitude / LaneEvery));
			for (int i = 0; i < count; i++)
			{
				lamps.Add((a + along * ((i + 0.5f) / count) + side * (plan.laneWidth / 2 + 1.5f), -side, Kind.Lane));
			}
		}
	}

	private static List<(Vector2 centre, Vector2 axis, float length, float width, int ring)> PlanBlocks(CellPlan plan)
	{
		List<(Vector2 centre, Vector2 axis, float length, float width, int ring)> blocks = new List<(Vector2 centre, Vector2 axis, float length, float width, int ring)>();
		foreach (CellPlot plot in plan.plots)
		{
			WorldStreets.Bounds2(new List<Vector2>(plot.corners), out Vector2 axis, out Vector2 centre, out float length, out float width);
			float along = Mathf.Min(length - 3, 44), across = Mathf.Min(width - 3, 18);
			if (along >= 7 && across >= 6)
			{
				blocks.Add((centre, axis, along, across, plot.ring));
			}
		}
		return blocks;
	}

	/// A lamp's post and head, and its Light
	private void Fitting(Part[] parts, Vector3 at, Vector3 up, Vector3 ahead, Kind kind, Transform holder, int number)
	{
		Vector3 right = Vector3.Cross(up, ahead);
		float height = kind == Kind.Bollard ? 0.9f : 5.2f;
		Box(parts[(int)Surface.Metal], at + up * (height / 2 - 0.5f), right, up, ahead, 0.05f, height / 2 + 0.5f, 0.05f);
		Vector3 head;
		if (kind == Kind.Bollard)
		{
			head = at + up * (height + 0.07f);
			Box(parts[(int)Surface.Lamp], head, right, up, ahead, 0.08f, 0.07f, 0.08f);
		}
		else
		{
			head = at + up * (height - 0.05f) + ahead * 0.75f;
			Box(parts[(int)Surface.Metal], at + up * (height + 0.02f) + ahead * 0.4f, right, up, ahead, 0.04f, 0.03f, 0.45f);
			Box(parts[(int)Surface.Lamp], head, right, up, ahead, 0.13f, 0.04f, 0.26f);
		}
		string label = kind == Kind.Bollard ? $"Bollard {number}" : kind == Kind.Lane ? $"Lane Lamp {number}" : $"Street Lamp {number}";
		AddLight(kind, head - up * 0.1f, holder, label);
	}

	private void AddLight(Kind kind, Vector3 localToCell, Transform holder, string label)
	{
		GameObject go = new GameObject(label);
		go.transform.SetParent(holder, false);
		go.transform.localPosition = localToCell;
		Light light = go.AddComponent<Light>();
		light.type = LightType.Point;
		light.shadows = LightShadows.None;
		light.renderMode = LightRenderMode.ForcePixel;
		light.enabled = false;
		Spot spot = new Spot { kind = kind, local = holder.localPosition + localToCell, light = light };
		spots.Add(spot);
		Tune(spot);
	}

	/// Built-in lights fall off roughly as 1/(1+25(d/r)^2), URP's by the inverse square with a smooth end at the range,
	/// so the same lamp is given the same brightness at 5 m on both
	private static void Tune(Spot spot)
	{
		bool urp = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline;
		float intensity, range;
		Color colour;
		switch (spot.kind)
		{
			case Kind.Bollard:
				intensity = BollardIntensity;
				range = BollardRange;
				colour = new Color(0.5f, 0.95f, 1);
				break;
			case Kind.Window:
				intensity = WindowIntensity;
				range = WindowRange;
				colour = new Color(1, 0.82f, 0.58f);
				break;
			case Kind.Lane:
				intensity = LaneIntensity;
				range = LaneRange;
				colour = new Color(1, 0.86f, 0.68f);
				break;
			default:
				intensity = StreetIntensity;
				range = StreetRange;
				colour = new Color(1, 0.86f, 0.68f);
				break;
		}
		spot.light.range = range;
		spot.light.color = colour;
		spot.light.intensity = urp ? intensity : intensity / 25 * (1 + 625 / (range * range));
	}

	/// Every lamp's tuning again, after changing the numbers in play
	public static string Retune()
	{
		foreach (Spot spot in Instance.spots)
		{
			Tune(spot);
		}
		Instance.night = false;
		return "retuned";
	}

	/// A white terraced block: a lower block, an upper one set back, planting on each roof, windows on every face
	private void Block(Part[] parts, Vector3 at, Vector3 up, Vector3 along, float length, float width, int ring, uint hash, Transform holder)
	{
		buildings++;
		Vector3 right = Vector3.Cross(up, along);
		footprints.Add((holder.localPosition + at, along, right, length / 2 + 1, width / 2 + 1));
		int lower = ring <= 1 ? 3 + (int)(hash % 3) : 2 + (int)(hash % 2);
		int upper = ring <= 1 ? 1 + (int)(hash / 7 % 3) : (int)(hash / 7 % 2);
		float h1 = lower * FloorHeight;
		float back = Mathf.Min(3, width * 0.2f);
		Box(parts[(int)Surface.Wall], at + up * (h1 / 2 - 1.5f), along, up, right, length / 2, h1 / 2 + 1.5f, width / 2);
		Box(parts[(int)Surface.Planting], at + up * (h1 + 0.2f), along, up, right, length / 2 - 0.4f, 0.22f, width / 2 - 0.4f);
		Windows(parts, at, up, along, right, length, width, 0, lower, hash, holder, true);
		if (upper > 0)
		{
			float h2 = upper * FloorHeight;
			float l2 = length - back * 2, w2 = width - back * 2;
			Box(parts[(int)Surface.Wall], at + up * (h1 + h2 / 2), along, up, right, l2 / 2, h2 / 2, w2 / 2);
			Box(parts[(int)Surface.Planting], at + up * (h1 + h2 + 0.2f), along, up, right, l2 / 2 - 0.4f, 0.22f, w2 / 2 - 0.4f);
			Windows(parts, at, up, along, right, l2, w2, lower, upper, hash * 31, holder, false);
		}
	}

	private void Windows(Part[] parts, Vector3 at, Vector3 up, Vector3 along, Vector3 right, float length, float width, int firstFloor, int floors, uint hash, Transform holder, bool lightsOutside)
	{
		for (int face = 0; face < 4; face++)
		{
			bool longFace = face % 2 == 0;
			float sign = face < 2 ? 1 : -1;
			Vector3 normal = (longFace ? right : along) * sign;
			Vector3 tangent = (longFace ? along : right) * sign;
			float span = longFace ? length : width, depth = longFace ? width : length;
			int columns = Mathf.Max(1, Mathf.FloorToInt((span - 1.5f) / WindowEvery));
			int litHere = 0;
			Vector3 litAt = Vector3.zero;
			for (int floor = 0; floor < floors; floor++)
			{
				for (int c = 0; c < columns; c++)
				{
					bool lit = Hash((int)hash + face, floor * 100 + c) % 100 < 45;
					Vector3 centre = at + normal * (depth / 2 + 0.04f) + tangent * ((c - (columns - 1) / 2f) * WindowEvery) + up * ((firstFloor + floor + 0.55f) * FloorHeight);
					Quad(parts[(int)(lit ? Surface.LitWindow : Surface.DarkWindow)], centre, tangent, up, normal, 1.1f, 0.85f);
					windows++;
					if (lit)
					{
						litHere++;
						litAt += centre;
					}
				}
			}
			// The light those windows throw, standing just outside them: one for each long face of the lower block
			if (lightsOutside && longFace && litHere > 0)
			{
				AddLight(Kind.Window, litAt / litHere + normal * 1.5f, holder, $"Window Light {spots.Count}");
			}
		}
	}

	private static void Box(Part part, Vector3 centre, Vector3 x, Vector3 y, Vector3 z, float hx, float hy, float hz)
	{
		Quad(part, centre + y * hy, x, z, y, hx, hz);
		Quad(part, centre - y * hy, x, z, -y, hx, hz);
		Quad(part, centre + z * hz, x, y, z, hx, hy);
		Quad(part, centre - z * hz, x, y, -z, hx, hy);
		Quad(part, centre + x * hx, z, y, x, hz, hy);
		Quad(part, centre - x * hx, z, y, -x, hz, hy);
	}

	/// A quad facing along normal, whichever way round u and v are
	private static void Quad(Part part, Vector3 centre, Vector3 u, Vector3 v, Vector3 normal, float hu, float hv)
	{
		int n = part.vertices.Count;
		part.vertices.Add(centre - u * hu - v * hv);
		part.vertices.Add(centre + u * hu - v * hv);
		part.vertices.Add(centre + u * hu + v * hv);
		part.vertices.Add(centre - u * hu + v * hv);
		for (int i = 0; i < 4; i++)
		{
			part.normals.Add(normal);
		}
		if (Vector3.Dot(Vector3.Cross(u, v), normal) < 0)
		{
			part.triangles.AddRange(new[] { n, n + 1, n + 2, n, n + 2, n + 3 });
		}
		else
		{
			part.triangles.AddRange(new[] { n, n + 2, n + 1, n, n + 3, n + 2 });
		}
	}

	private void Finish(GameObject holder, Part[] parts)
	{
		string[] names = { "Walls", "Planting", "Posts", "Lamp Heads", "Lit Windows", "Dark Windows" };
		for (int i = 0; i < parts.Length; i++)
		{
			if (parts[i].vertices.Count == 0)
			{
				continue;
			}
			Mesh mesh = new Mesh { name = names[i], indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
			mesh.SetVertices(parts[i].vertices);
			mesh.SetNormals(parts[i].normals);
			mesh.SetTriangles(parts[i].triangles, 0);
			GameObject go = new GameObject(names[i]);
			go.transform.SetParent(holder.transform, false);
			go.layer = body.gameObject.layer;
			go.AddComponent<MeshFilter>().sharedMesh = mesh;
			MeshRenderer renderer = go.AddComponent<MeshRenderer>();
			renderer.sharedMaterial = materials[i];
			if (i >= (int)Surface.Lamp || i == (int)Surface.Metal)
			{
				renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
			}
		}
	}

	private void MakeMaterials()
	{
		bool urp = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline;
		Shader shader = Shader.Find(urp ? "Universal Render Pipeline/Lit" : "Standard");
		materials = new Material[(int)Surface.Count];
		Colour(Surface.Wall, new Color(0.93f, 0.93f, 0.9f), 0.25f, shader);
		Colour(Surface.Planting, new Color(0.3f, 0.5f, 0.24f), 0.1f, shader);
		Colour(Surface.Metal, new Color(0.16f, 0.17f, 0.18f), 0.4f, shader);
		Colour(Surface.Lamp, new Color(0.9f, 0.9f, 0.85f), 0.5f, shader);
		Colour(Surface.LitWindow, new Color(0.22f, 0.36f, 0.5f), 0.85f, shader);
		Colour(Surface.DarkWindow, new Color(0.13f, 0.24f, 0.36f), 0.85f, shader);
	}

	private void Colour(Surface surface, Color colour, float smoothness, Shader shader)
	{
		Material m = new Material(shader) { name = "Town " + surface };
		m.color = colour;
		if (m.HasProperty("_BaseColor"))
		{
			m.SetColor("_BaseColor", colour);
		}
		m.SetFloat("_Smoothness", smoothness);
		m.SetFloat("_Glossiness", smoothness);
		materials[(int)surface] = m;
	}

	/// The street lamp nearest the town's middle with a clear view at eye level along a path to another lamp, the
	/// longest such view, for the eye-level shot
	private void ChooseStreet()
	{
		List<Spot> streets = spots.FindAll(spot => spot.kind == Kind.Street);
		streets.Sort((a, b) => (a.local - FocusLocal).sqrMagnitude.CompareTo((b.local - FocusLocal).sqrMagnitude));
		for (int i = 0; i < Mathf.Min(streets.Count, 60); i++)
		{
			Spot from = streets[i];
			List<(Vector3 centre, Vector3 along, Vector3 right, float length, float width)> near = footprints.FindAll(f => (f.centre - from.local).magnitude < 200);
			Spot best = null;
			float longest = 39;
			foreach (Spot to in streets)
			{
				float d = (to.local - from.local).magnitude;
				if (d > longest && d < 160 && Clear(from.local, to.local, near))
				{
					longest = d;
					best = to;
				}
			}
			if (best != null)
			{
				StreetLocal = from.local;
				StreetAheadLocal = best.local;
				return;
			}
		}
		StreetLocal = streets.Count > 0 ? streets[0].local : FocusLocal;
		StreetAheadLocal = StreetLocal + Vector3.forward * 60;
	}

	/// The ground's radius under a direction, in LastGround
	public static float LastGround { get; private set; }

	public IEnumerator Ground(Vector3 direction)
	{
		CelestialBodyGenerator generator = body.GetComponentInChildren<CelestialBodyGenerator>();
		Vector3[] one = { direction.normalized };
		float[] heights = null;
		bool answered = false;
		ComputeBuffer directionBuffer = new ComputeBuffer(1, sizeof(float) * 3);
		ComputeBuffer heightBuffer = new ComputeBuffer(1, sizeof(float));
		directionBuffer.SetData(one);
		generator.body.shape.RequestPlannedHeights(directionBuffer, heightBuffer, got =>
		{
			heights = got;
			answered = true;
		});
		while (!answered)
		{
			yield return null;
		}
		directionBuffer.Release();
		heightBuffer.Release();
		if (heights != null)
		{
			LayoutGround.For(body).Edit(one, heights);
			LastGround = heights[0] * generator.BodyScale;
		}
	}

	private static bool Clear(Vector3 a, Vector3 b, List<(Vector3 centre, Vector3 along, Vector3 right, float length, float width)> near)
	{
		int steps = Mathf.CeilToInt((b - a).magnitude / 2);
		for (int i = 0; i <= steps; i++)
		{
			Vector3 p = Vector3.Lerp(a, b, (float)i / steps);
			foreach ((Vector3 centre, Vector3 along, Vector3 right, float length, float width) f in near)
			{
				Vector3 d = p - f.centre;
				if (Mathf.Abs(Vector3.Dot(d, f.along)) < f.length && Mathf.Abs(Vector3.Dot(d, f.right)) < f.width)
				{
					return false;
				}
			}
		}
		return true;
	}

	private void Update()
	{
		if (!Ready || Time.unscaledTime < next)
		{
			return;
		}
		next = Time.unscaledTime + 0.25f;
		System.Diagnostics.Stopwatch watch = System.Diagnostics.Stopwatch.StartNew();
		Sync();
		Choose();
		ChooseMs = watch.Elapsed.TotalMilliseconds;
	}

	/// Lamps on when the sun is below the town's horizon, windows with them
	private void Sync()
	{
		bool dark = LookSun.Height() < 0.02f;
		if (dark == night)
		{
			return;
		}
		night = dark;
		foreach (Surface surface in new[] { Surface.Lamp, Surface.LitWindow })
		{
			Material m = materials[(int)surface];
			if (dark)
			{
				m.EnableKeyword("_EMISSION");
				m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
				m.SetColor("_EmissionColor", surface == Surface.Lamp ? new Color(1, 0.88f, 0.7f) * LampGlow : new Color(1, 0.76f, 0.46f) * WindowGlow);
			}
			else
			{
				m.DisableKeyword("_EMISSION");
				m.SetColor("_EmissionColor", Color.black);
			}
		}
		if (!dark)
		{
			foreach (Spot spot in spots)
			{
				spot.light.enabled = false;
			}
			LightsOn = 0;
		}
	}

	/// The nearest lights in view on, the rest off
	private void Choose()
	{
		Camera camera = Camera.main;
		if (!night || !camera)
		{
			return;
		}
		Vector3 from = transform.InverseTransformPoint(camera.transform.position);
		Vector3 forward = transform.InverseTransformDirection(camera.transform.forward);
		float limit = Mathf.Cos(Mathf.Min(89, camera.fieldOfView * 0.5f * Mathf.Max(1, camera.aspect) + 12) * Mathf.Deg2Rad);
		chosen.Clear();
		foreach (Spot spot in spots)
		{
			Vector3 to = spot.local - from;
			spot.distance = to.magnitude * (spot.kind == Kind.Window ? 4 : spot.kind == Kind.Bollard ? 1.5f : 1);
			if (to.magnitude < 30 || Vector3.Dot(to, forward) > limit * to.magnitude)
			{
				chosen.Add(spot);
			}
			else
			{
				spot.light.enabled = false;
			}
		}
		chosen.Sort((a, b) => a.distance.CompareTo(b.distance));
		LightsOn = Mathf.Min(MostLit, chosen.Count);
		for (int i = 0; i < chosen.Count; i++)
		{
			chosen[i].light.enabled = i < MostLit;
		}
	}
}
