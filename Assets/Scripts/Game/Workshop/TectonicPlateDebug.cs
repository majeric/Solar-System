using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// The plate debug view for a planet with a TectonicShape: while the shape's Show Plates is ticked, an overlay just
/// above the ground tints each plate (warm for continental, cool for oceanic), draws the boundaries by type (red
/// collision, magenta subduction, cyan divergent, yellow transform) and an arrow from each plate's centre along its
/// drift. It samples the shape's own compute shader, so the lines follow the warped boundaries the terrain uses. The
/// overlay is never saved, and only bodies carrying this component (the Planet Workshop's) show it.
/// </summary>
[ExecuteAlways]
public class TectonicPlateDebug : MonoBehaviour
{
	private const string OverlayName = "Plate Debug";

	[Tooltip("Overlay vertices along each cube face's edge")]
	[Range(32, 400)] public int resolution = 220;
	[Tooltip("Half-width of the boundary lines (unit-sphere distance)")]
	public float lineWidth = 0.007f;
	[Tooltip("Height of the overlay above the ground or sea (share of the radius)")]
	public float lift = 0.006f;
	[Range(0, 1)] public float tintOpacity = 0.35f;
	[Tooltip("Closing speed (share of the shape's speed scale) beyond which a boundary counts as convergent or divergent")]
	public float typeThreshold = 0.25f;

	private GameObject overlay;
	private TectonicShape builtShape;
	private string builtSettings;

	/// The planet's generator, found once, and whether the overlay is known to be gone: looking for either through
	/// everything under the planet each frame cost about 1 ms with the plates not shown (measured 2026-11-29)
	private CelestialBodyGenerator found;
	private bool cleared;

	private void Update()
	{
		if (!found)
		{
			found = GetComponentInChildren<CelestialBodyGenerator>();
		}
		CelestialBodyGenerator generator = found;
		TectonicShape shape = generator && generator.body ? generator.body.shape as TectonicShape : null;
		if (!shape || !shape.showPlates || !shape.heightMapCompute)
		{
			if (!cleared)
			{
				Clear();
				cleared = true;
			}
			return;
		}
		cleared = false;

		string settings = JsonUtility.ToJson(shape) + resolution + lineWidth + lift + tintOpacity + typeThreshold;
		if (overlay && builtShape == shape && builtSettings == settings)
		{
			overlay.transform.localScale = generator.transform.localScale;
			return;
		}

		Clear();
		overlay = Build(shape);
		overlay.transform.SetParent(transform, false);
		overlay.transform.localScale = generator.transform.localScale;
		builtShape = shape;
		builtSettings = settings;
	}

	private void OnDisable()
	{
		Clear();
		cleared = false;
	}

	private void Clear()
	{
		if (overlay)
		{
			foreach (MeshFilter filter in overlay.GetComponentsInChildren<MeshFilter>())
			{
				DestroyImmediate(filter.sharedMesh);
			}

			foreach (MeshRenderer meshRenderer in overlay.GetComponentsInChildren<MeshRenderer>())
			{
				DestroyImmediate(meshRenderer.sharedMaterial);
			}

			DestroyImmediate(overlay);
		}

		// One left over from before a script reload
		Transform stale = transform.Find(OverlayName);
		if (stale)
		{
			DestroyImmediate(stale.gameObject);
		}

		overlay = null;
		builtShape = null;
	}

	private GameObject Build(TectonicShape shape)
	{
		// The plate surface: a cube sphere; then the drift arrows, sampled in the same pass
		List<Vector3> points = new List<Vector3>();
		List<int> surfaceTriangles = new List<int>();
		AddCubeSphere(points, surfaceTriangles, resolution);
		int surfaceCount = points.Count;

		// The plates are built as the shape's data is set: probe one point first, for their centres and drifts
		ComputeBuffer probe = ProbeBuffer(new List<Vector3> { Vector3.up });
		shape.SamplePlates(probe);
		probe.Release();
		Vector4[] plates = shape.Plates;
		Vector4[] motion = shape.PlateMotions;
		List<int> arrowTriangles = new List<int>();
		for (int i = 0; i < plates.Length; i++)
		{
			Vector3 centre = plates[i];
			Vector3 velocity = Vector3.Cross(motion[i], centre);
			AddArrow(points, arrowTriangles, centre, velocity);
		}

		ComputeBuffer buffer = ProbeBuffer(points);
		float[] heights = shape.CalculateHeights(buffer);
		Vector4[] info = shape.SamplePlates(buffer);
		buffer.Release();

		Color32[] colours = new Color32[points.Count];
		Vector3[] vertices = new Vector3[points.Count];
		for (int v = 0; v < points.Count; v++)
		{
			bool arrow = v >= surfaceCount;
			vertices[v] = points[v] * (Mathf.Max(heights[v], 1) + (arrow ? lift * 2.5f : lift));
			colours[v] = arrow ? new Color32(255, 255, 255, 255) : SurfaceColour(info[v], plates);
		}

		GameObject root = new GameObject(OverlayName) { hideFlags = HideFlags.DontSave };
		root.layer = gameObject.layer;
		AddPart(root, "Plates", vertices, colours, surfaceTriangles, 3000);
		AddPart(root, "Drift Arrows", vertices, colours, arrowTriangles, 3001);
		return root;
	}

	private ComputeBuffer ProbeBuffer(List<Vector3> points)
	{
		ComputeBuffer buffer = new ComputeBuffer(points.Count, sizeof(float) * 3);
		buffer.SetData(points);
		return buffer;
	}

	private Color32 SurfaceColour(Vector4 info, Vector4[] plates)
	{
		int first = Mathf.Clamp(Mathf.RoundToInt(info.x), 0, plates.Length - 1);
		int second = Mathf.Clamp(Mathf.RoundToInt(info.y), 0, plates.Length - 1);
		bool firstContinental = plates[first].w > 0.5f;
		if (info.z < lineWidth)
		{
			bool bothContinental = firstContinental && plates[second].w > 0.5f;
			Color line;
			if (info.w > typeThreshold)
			{
				line = bothContinental ? new Color(1, 0.15f, 0.1f) : new Color(1, 0.2f, 0.9f);
			}
			else if (info.w < -typeThreshold)
			{
				line = new Color(0.1f, 0.9f, 1);
			}
			else
			{
				line = new Color(1, 0.95f, 0.2f);
			}

			return line;
		}

		// Warm hues for continental plates, cool for oceanic, each plate its own
		float spread = Mathf.Repeat(first * 0.618034f, 1);
		Color tint = firstContinental ? Color.HSVToRGB(spread * 0.16f, 0.85f, 1) : Color.HSVToRGB(0.5f + spread * 0.28f, 0.75f, 1);
		tint.a = tintOpacity;
		return tint;
	}

	private static void AddPart(GameObject root, string name, Vector3[] vertices, Color32[] colours, List<int> triangles, int queue)
	{
		GameObject part = new GameObject(name) { hideFlags = HideFlags.DontSave };
		part.layer = root.layer;
		part.transform.SetParent(root.transform, false);
		Mesh mesh = new Mesh { name = name, indexFormat = IndexFormat.UInt32, hideFlags = HideFlags.DontSave };
		mesh.vertices = vertices;
		mesh.colors32 = colours;
		mesh.SetTriangles(triangles, 0);
		mesh.RecalculateBounds();
		part.AddComponent<MeshFilter>().sharedMesh = mesh;
		Material material = new Material(Shader.Find("Sprites/Default")) { hideFlags = HideFlags.DontSave, renderQueue = queue };
		MeshRenderer meshRenderer = part.AddComponent<MeshRenderer>();
		meshRenderer.sharedMaterial = material;
		meshRenderer.shadowCastingMode = ShadowCastingMode.Off;
		meshRenderer.receiveShadows = false;
	}

	private static void AddCubeSphere(List<Vector3> points, List<int> triangles, int resolution)
	{
		Vector3[] faces = { Vector3.up, Vector3.down, Vector3.left, Vector3.right, Vector3.forward, Vector3.back };
		foreach (Vector3 face in faces)
		{
			Vector3 axisA = new Vector3(face.y, face.z, face.x);
			Vector3 axisB = Vector3.Cross(face, axisA);
			int start = points.Count;
			for (int y = 0; y <= resolution; y++)
			{
				for (int x = 0; x <= resolution; x++)
				{
					Vector2 t = new Vector2(x, y) / resolution * 2 - Vector2.one;
					points.Add((face + axisA * t.x + axisB * t.y).normalized);
				}
			}

			for (int y = 0; y < resolution; y++)
			{
				for (int x = 0; x < resolution; x++)
				{
					int i = start + y * (resolution + 1) + x;
					triangles.Add(i);
					triangles.Add(i + resolution + 2);
					triangles.Add(i + resolution + 1);
					triangles.Add(i);
					triangles.Add(i + 1);
					triangles.Add(i + resolution + 2);
				}
			}
		}
	}

	// A flat arrow on the sphere from the plate's centre along its drift, longer for faster plates, with a dot at the centre
	private static void AddArrow(List<Vector3> points, List<int> triangles, Vector3 centre, Vector3 velocity)
	{
		Vector3 direction = velocity.sqrMagnitude > 1e-8f ? velocity.normalized : Vector3.Cross(centre, Vector3.up).normalized;
		Vector3 side = Vector3.Cross(centre, direction).normalized;
		float length = 0.08f + 0.22f * velocity.magnitude;
		const float shaft = 0.012f;
		const float headLength = 0.05f;
		const float headWidth = 0.035f;
		const float dot = 0.02f;

		Vector3 At(float along, float across)
		{
			return (centre + direction * along + side * across).normalized;
		}

		void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
		{
			int i = points.Count;
			points.Add(a);
			points.Add(b);
			points.Add(c);
			points.Add(d);
			triangles.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 });
		}

		Quad(At(-dot, -dot), At(dot, -dot), At(dot, dot), At(-dot, dot));
		Quad(At(0, -shaft), At(length - headLength, -shaft), At(length - headLength, shaft), At(0, shaft));
		int head = points.Count;
		points.Add(At(length - headLength, -headWidth));
		points.Add(At(length, 0));
		points.Add(At(length - headLength, headWidth));
		triangles.AddRange(new[] { head, head + 1, head + 2 });
	}
}
