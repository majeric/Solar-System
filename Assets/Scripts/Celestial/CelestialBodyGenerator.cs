using System.Collections.Generic;
using System.Diagnostics;
using System.Threading.Tasks;
using Unity.Collections;
using Unity.Jobs;
using UnityEngine;
using Debug = UnityEngine.Debug;

[ExecuteInEditMode]
public class CelestialBodyGenerator : MonoBehaviour
{
	private static readonly int MaxStrengthId = Shader.PropertyToID("maxStrength");
	private static readonly int NumPointsId = Shader.PropertyToID("numPoints");
	private static readonly int PointsId = Shader.PropertyToID("points");

	public enum PreviewMode
	{
		LOD0,
		LOD1,
		LOD2,
		CollisionRes
	}

	public ResolutionSettings resolutionSettings;
	public PreviewMode previewMode;

	public bool logTimers;

	public CelestialBodySettings body;

	private bool debugDoubleUpdate = true;
	private int debug_numUpdates;

	// Private variables
	private Mesh previewMesh;
	private Mesh collisionMesh;
	private Mesh[] lodMeshes;

	private ComputeBuffer vertexBuffer;

	private bool shapeSettingsUpdated;
	private bool shadingNoiseSettingsUpdated;

	private Vector2 heightMinMax;

	// Game mode data 
	private int activeLODIndex = -1;
	private MeshFilter terrainMeshFilter;
	private Material terrainMatInstance;

	/// The body's one terrain mesh as drawn, with no mesh while its tiles draw instead
	public MeshFilter TerrainFilter => terrainMeshFilter;

	private static Dictionary<int, SphereMesh> sphereGenerators;

	private void Start()
	{
		if (InGameMode)
		{
			HandleGameModeGeneration();
		}
	}

	private void Update()
	{
		if (InEditMode)
		{
			HandleEditModeGeneration();
		}

		if (cutting != null && cutting.IsCompleted)
		{
			FinishCut();
		}

		if (tilesToMesh.Count > 0)
		{
			MeshTiles();
		}

		if (bakingTiles.Count > 0)
		{
			FinishTileBakes();
		}

		if (afterCut.Count > 0 && !HolesBusy)
		{
			RunAfterCut();
		}

		if (Input.GetKeyDown(KeyCode.O))
		{
			//body.shading.atmosphereSettings.useOptimVersion = !body.shading.atmosphereSettings.useOptimVersion;
		}

		if (Input.GetKeyDown(KeyCode.I))
		{
			//	var m = terrainMeshFilter.GetComponent<MeshRenderer> ();
			//m.enabled = !m.enabled;
		}
	}

	// Handles creation of celestial body when entering game mode
	// This differs from the edit-mode version in the following ways:
	// • creates all LOD meshes and stores them in mesh array (to be picked based on player position)
	// • creates its own instances of materials so multiple bodies can exist with their own shading
	// • doesn't support updating of shape/shading values once generated
	private void HandleGameModeGeneration()
	{
		if (CanGenerateMesh())
		{
			Dummy();

			// Generate LOD meshes
			lodMeshes = new Mesh[ResolutionSettings.numLODLevels];
			for (int i = 0; i < lodMeshes.Length; i++)
			{
				Vector2 lodTerrainHeightMinMax = GenerateTerrainMesh(ref lodMeshes[i], resolutionSettings.GetLODResolution(i));
				// Use min/max height of first (most detailed) LOD
				if (i == 0)
				{
					heightMinMax = lodTerrainHeightMinMax;
				}
			}

			// Generate collision mesh
			GenerateCollisionMesh(resolutionSettings.collider);

			// Create terrain renderer and set shading properties on the instanced material
			terrainMatInstance = new Material(body.shading.terrainMaterial);
			body.shading.Initialize(body.shape);
			body.shading.SetTerrainProperties(terrainMatInstance, heightMinMax, BodyScale);
			body.shading.SetPolarIceProperties(terrainMatInstance);
			GameObject terrainHolder = GetOrCreateMeshObject("Terrain Mesh", null, terrainMatInstance);
			terrainMeshFilter = terrainHolder.GetComponent<MeshFilter>();
			renderTiles = PlanetRenderTiles.Create(transform, terrainHolder.layer, lodMeshes[0], lodMeshes[1], terrainMatInstance, heightMinMax, BodyScale, NearVertices, UncutNearTriangles);

			// Add the collider (in tiles on a big planet)
			Stopwatch collisionBakeTimer = Stopwatch.StartNew();
			BuildColliders(terrainHolder);
			LogTimer(collisionBakeTimer, "Mesh collider");

			// Opt-in holes where finer ground takes over (none on most planets, which are then left as they are)
			TerrainHoles.Changed -= OnHolesChanged;
			TerrainHoles.Changed += OnHolesChanged;
			ApplyHoles();
		}
		else
		{
			Debug.Log("Could not generate mesh");
		}

		ReleaseAllBuffers();
	}

	// Handles creation of celestial body in the editor
	// This allows for updating the shape/shading settings
	private void HandleEditModeGeneration()
	{
		if (InEditMode)
		{
			ComputeHelper.shouldReleaseEditModeBuffers -= ReleaseAllBuffers;
			ComputeHelper.shouldReleaseEditModeBuffers += ReleaseAllBuffers;
		}

		if (CanGenerateMesh())
		{
			// Update shape settings and shading noise
			if (shapeSettingsUpdated)
			{
				shapeSettingsUpdated = false;
				shadingNoiseSettingsUpdated = false;
				Dummy();

				Stopwatch terrainMeshTimer = Stopwatch.StartNew();
				heightMinMax = GenerateTerrainMesh(ref previewMesh, PickTerrainRes());

				LogTimer(terrainMeshTimer, "Generate terrain mesh");
				DrawEditModeMesh();
			}
			// If only shading noise has changed, update it separately from shape to save time
			else if (shadingNoiseSettingsUpdated)
			{
				shadingNoiseSettingsUpdated = false;
				ComputeHelper.CreateStructuredBuffer(ref vertexBuffer, previewMesh.vertices);
				body.shading.Initialize(body.shape);
				Vector4[] shadingData = body.shading.GenerateShadingData(vertexBuffer);
				previewMesh.SetUVs(0, shadingData);

				// Sometimes when changing a colour property, invalid data is returned from compute shader
				// Running the shading a second time fixes it.
				// Not sure if this is my bug, or Unity's (TODO: investigate)
				debug_numUpdates++;
				if (debugDoubleUpdate && debug_numUpdates < 2)
				{
					shadingNoiseSettingsUpdated = true;
					HandleEditModeGeneration();
				}

				if (debug_numUpdates == 2)
				{
					debug_numUpdates = 0;
				}
			}
		}

		// Update shading
		if (body.shading)
		{
			// Set material properties
			body.shading.Initialize(body.shape);
			body.shading.SetTerrainProperties(body.shading.terrainMaterial, heightMinMax, BodyScale);
			body.shading.SetPolarIceProperties(body.shading.terrainMaterial);
		}

		ReleaseAllBuffers(); //
	}

	public void SetLOD(int lodIndex)
	{
		// The near level of a big body is drawn in tiles (PlanetRenderTiles), the one renderer drawing nothing
		bool tiled = renderTiles != null && PlanetRenderTiles.Enabled && lodIndex == 0;
		if ((lodIndex != activeLODIndex || tiled != tilesShown) && terrainMeshFilter)
		{
			activeLODIndex = lodIndex;
			tilesShown = tiled;
			terrainMeshFilter.sharedMesh = tiled ? null : lodMeshes[lodIndex];
			renderTiles?.Show(tiled);
			if (!tiled && lodIndex == 0 && nearCutStale)
			{
				ApplyHoles();
			}
		}
	}

	/// The near mesh's tiles, if it is drawn in them, whether they are showing, and whether the near mesh itself
	/// has missed cuts while they were (it is cut only when it is drawn)
	private PlanetRenderTiles renderTiles;

	/// The near mesh's drawing in tiles, or null (small bodies, or tiles switched off)
	public PlanetRenderTiles RenderTiles => PlanetRenderTiles.Enabled ? renderTiles : null;
	private bool tilesShown, nearCutStale;

	/// Re-reads the settings (after the body or resolution has been swapped) and regenerates in edit mode
	public void Regenerate()
	{
		OnValidate();
		OnShadingNoiseSettingChanged();
	}

	public void OnShapeSettingChanged()
	{
		shapeSettingsUpdated = true;
	}

	public void OnShadingNoiseSettingChanged()
	{
		shadingNoiseSettingsUpdated = true;
	}

	private void OnValidate()
	{
		if (body)
		{
			if (body.shape)
			{
				body.shape.OnSettingChanged -= OnShapeSettingChanged;
				body.shape.OnSettingChanged += OnShapeSettingChanged;
			}

			if (body.shading)
			{
				body.shading.OnSettingChanged -= OnShadingNoiseSettingChanged;
				body.shading.OnSettingChanged += OnShadingNoiseSettingChanged;
			}
		}

		if (resolutionSettings != null)
		{
			resolutionSettings.ClampResolutions();
		}

		OnShapeSettingChanged();
	}

	private void Dummy()
	{
		// Crude fix for a problem I was having where the values in the vertex buffer were *occasionally* all zero at start of game
		// This function runs the compute shader once with single dummy input, after which it seems the problem doesn't occur
		// (Waiting until Time.frameCount > 3 before generating is another gross hack that seems to fix the problem)
		// I don't know why...
		Vector3[] vertices = { Vector3.zero };
		ComputeHelper.CreateStructuredBuffer(ref vertexBuffer, vertices);
		body.shape.CalculateHeights(vertexBuffer);
	}

	// Generates terrain mesh based on heights generated by the Shape object
	// Shading data from the Shading object is stored in the mesh uvs
	// Returns the min/max height of the terrain
	private Vector2 GenerateTerrainMesh(ref Mesh mesh, int resolution)
	{
		(Vector3[] vertices, int[] triangles) = CreateSphereVertsAndTris(resolution);
		ComputeHelper.CreateStructuredBuffer(ref vertexBuffer, vertices);

		float edgeLength = (vertices[triangles[0]] - vertices[triangles[1]]).magnitude;

		// Perturb vertices to give terrain a less perfectly smooth appearance: moved first (up to half an edge times the
		// strength), so each takes the height where it ends up. Moved after its height, a vertex on a slope kept the
		// height of a spot metres away, and the fine ground round it (its own points at their true heights) showed a
		// bump or a dip at every vertex (Majeric, 2026-10-28: "those regular bumps and divots in my scene")
		if (body.shape.perturbVertices && body.shape.perturbCompute)
		{
			ComputeShader perturbShader = body.shape.perturbCompute;
			float maxperturbStrength = body.shape.perturbStrength * edgeLength / 2;

			perturbShader.SetBuffer(0, PointsId, vertexBuffer);
			perturbShader.SetInt(NumPointsId, vertices.Length);
			perturbShader.SetFloat(MaxStrengthId, maxperturbStrength);

			ComputeHelper.Run(perturbShader, vertices.Length);
			vertexBuffer.GetData(vertices);
		}

		// Set heights, at the moved vertices
		body.shape.MeshSpacing = edgeLength * (1 + (body.shape.perturbVertices ? body.shape.perturbStrength : 0) * 0.5f) * 1.2f;
		float[] heights = body.shape.CalculateHeights(vertexBuffer);
		body.shape.MeshSpacing = 0;

		// Calculate terrain min/max height and set heights of vertices
		float minHeight = float.PositiveInfinity;
		float maxHeight = float.NegativeInfinity;
		for (int i = 0; i < heights.Length; i++)
		{
			float height = heights[i];
			vertices[i] *= height;
			minHeight = Mathf.Min(minHeight, height);
			maxHeight = Mathf.Max(maxHeight, height);
		}

		// Create mesh
		CreateMesh(ref mesh, vertices.Length);
		mesh.SetVertices(vertices);
		mesh.SetTriangles(triangles, 0, true);
		mesh.RecalculateNormals(); //

		// Shading noise data
		body.shading.Initialize(body.shape);
		Vector4[] shadingData = body.shading.GenerateShadingData(vertexBuffer);
		mesh.SetUVs(0, shadingData);

		// Create crude tangents (vectors perpendicular to surface normal)
		// This is needed (even though normal mapping is being done with triplanar)
		// because surfaceshader wants normals in tangent space
		Vector3[] normals = mesh.normals;
		Vector4[] crudeTangents = new Vector4[vertices.Length];
		for (int i = 0; i < vertices.Length; i++)
		{
			Vector3 normal = normals[i];
			crudeTangents[i] = new Vector4(-normal.z, 0, normal.x, 1);
		}

		mesh.SetTangents(crudeTangents);

		return new Vector2(minHeight, maxHeight);
	}

	private void GenerateCollisionMesh(int resolution)
	{
		// At the near mesh's resolution, the collider is the near mesh itself (its perturbed vertices, its triangles):
		// made separately, at Humble Abode's 200 against 300, the ground walked on lay up to 2-3 m from the ground
		// drawn, and crewmates, trees and players' feet sank into it or floated over it
		if (resolution == resolutionSettings.lod0 && lodMeshes != null && lodMeshes[0])
		{
			// Its arrays are the near mesh's too, read once and shared by everything that reads either (never written)
			Mesh near = lodMeshes[0];
			nearVertices = colliderVertices = near.vertices;
			uncutNear = colliderTriangles = near.triangles;
			CreateMesh(ref collisionMesh, near.vertexCount);
			collisionMesh.vertices = colliderVertices;
			collisionMesh.triangles = colliderTriangles;
			return;
		}

		(Vector3[] vertices, int[] triangles) = CreateSphereVertsAndTris(resolution);
		ComputeHelper.CreateStructuredBuffer(ref vertexBuffer, vertices);

		// Set heights
		body.shape.MeshSpacing = (vertices[triangles[0]] - vertices[triangles[1]]).magnitude * 1.2f;
		float[] heights = body.shape.CalculateHeights(vertexBuffer);
		body.shape.MeshSpacing = 0;
		for (int i = 0; i < vertices.Length; i++)
		{
			float height = heights[i];
			vertices[i] *= height;
		}

		// Create mesh
		CreateMesh(ref collisionMesh, vertices.Length);
		collisionMesh.vertices = vertices;
		collisionMesh.triangles = triangles;
	}

	private void CreateMesh(ref Mesh mesh, int numVertices)
	{
		const int vertexLimit16Bit = 1 << (16 - 1); // 65535
		if (mesh == null)
		{
			// Generated meshes are rebuilt whenever the scene loads, so never write them into the scene file
			mesh = new Mesh { hideFlags = HideFlags.DontSave };
		}
		else
		{
			mesh.Clear();
		}

		mesh.indexFormat = numVertices < vertexLimit16Bit ? UnityEngine.Rendering.IndexFormat.UInt16 : UnityEngine.Rendering.IndexFormat.UInt32;
	}

	private void DrawEditModeMesh()
	{
		GetOrCreateMeshObject("Terrain Mesh", previewMesh, body.shading.terrainMaterial);
	}

	// Gets child object with specified name.
	// If it doesn't exist, then creates object with that name, adds mesh renderer/filter and attaches mesh and material
	private GameObject GetOrCreateMeshObject(string name, Mesh mesh, Material material)
	{
		// Find/create object
		Transform child = transform.Find(name);
		if (!child)
		{
			child = new GameObject(name).transform;
			child.parent = transform;
			child.localPosition = Vector3.zero;
			child.localRotation = Quaternion.identity;
			child.localScale = Vector3.one;
			child.gameObject.layer = gameObject.layer;
		}

		// Add mesh components
		MeshFilter filter;
		if (!child.TryGetComponent(out filter))
		{
			filter = child.gameObject.AddComponent<MeshFilter>();
		}

		filter.sharedMesh = mesh;

		MeshRenderer renderer;
		if (!child.TryGetComponent(out renderer))
		{
			renderer = child.gameObject.AddComponent<MeshRenderer>();
		}

		renderer.sharedMaterial = material;

		return child.gameObject;
	}

	public int PickTerrainRes()
	{
		if (!Application.isPlaying)
		{
			switch (previewMode)
			{
				case PreviewMode.LOD0:
					return resolutionSettings.lod0;
				case PreviewMode.LOD1:
					return resolutionSettings.lod1;
				case PreviewMode.LOD2:
					return resolutionSettings.lod2;
				case PreviewMode.CollisionRes:
					return resolutionSettings.collider;
			}
		}

		return 0;
	}

	// Radius of the ocean (0 if no ocean exists)
	public float GetOceanRadius()
	{
		if (!body.shading.hasOcean)
		{
			return 0;
		}

		return UnscaledOceanRadius * BodyScale;
	}

	private float UnscaledOceanRadius => Mathf.Lerp(heightMinMax.x, 1, body.shading.oceanLevel);

	public float BodyScale =>
		// Body radius is determined by the celestial body class,
		// which sets the local scale of the generator object (this object)
		transform.localScale.x;

	// Generate sphere (or reuse if already generated) and return a copy of the vertices and triangles
	private (Vector3[] vertices, int[] triangles) CreateSphereVertsAndTris(int resolution)
	{
		if (sphereGenerators == null)
		{
			sphereGenerators = new Dictionary<int, SphereMesh>();
		}

		if (!sphereGenerators.ContainsKey(resolution))
		{
			sphereGenerators.Add(resolution, new SphereMesh(resolution));
		}

		SphereMesh generator = sphereGenerators[resolution];

		Vector3[] vertices = new Vector3[generator.Vertices.Length];
		int[] triangles = new int[generator.Triangles.Length];
		System.Array.Copy(generator.Vertices, vertices, vertices.Length);
		System.Array.Copy(generator.Triangles, triangles, triangles.Length);
		return (vertices, triangles);
	}

	private void ReleaseAllBuffers()
	{
		ComputeHelper.Release(vertexBuffer);
		if (body.shape)
		{
			body.shape.ReleaseBuffers();
		}

		if (body.shading)
		{
			body.shading.ReleaseBuffers();
		}
	}

	/// The near mesh (LOD0) and the collider's mesh, as generated (in the generator's unit space), for ground that
	/// has to meet them at a hole's edge. Null until generated in play.
	public Mesh NearMesh => lodMeshes != null && lodMeshes.Length > 0 ? lodMeshes[0] : null;

	public Mesh ColliderMesh => collisionMesh;

	/// A level of detail's whole mesh as generated (0 near, 1 coarse, 2 far), or null: for checks of what is drawn
	public Mesh LodMesh(int level) => lodMeshes != null && level >= 0 && level < lodMeshes.Length ? lodMeshes[level] : null;

	/// The terrain's material instance (for ground that must shade exactly like the planet's)
	public Material TerrainMaterial => terrainMatInstance;

	/// The near mesh's triangles before any hole was cut (read once; where the collider is the near mesh, its array)
	private int[] uncutNear;

	/// The near mesh's and the collider's vertices and whole triangle lists, holes or not, read once and shared: each is
	/// a copy of millions of numbers, and reading them again for every reader filled the managed heap, which never
	/// gives memory back. Read only: nothing may write into them
	public int[] UncutNearTriangles => uncutNear ??= NearMesh?.triangles;

	public int[] UncutColliderTriangles => colliderTriangles ??= collisionMesh?.triangles;

	public Vector3[] NearVertices => nearVertices ??= NearMesh?.vertices;

	public Vector3[] ColliderVertices => colliderVertices ??= collisionMesh?.vertices;

	/// The near mesh's and the collider's normals and shading data (UV0), read once and shared like the vertices, for
	/// fine ground that meets them (ground patches read them on worker threads)
	public Vector3[] NearNormals => nearNormals ??= NearMesh?.normals;

	public Vector3[] ColliderNormals => colliderNormals ??= collisionMesh?.normals;

	public List<Vector4> NearShading => nearShading ??= ReadShading(NearMesh);

	public List<Vector4> ColliderShading => colliderShading ??= ReadShading(collisionMesh);

	private Vector3[] nearNormals, colliderNormals;
	private List<Vector4> nearShading, colliderShading;

	private static List<Vector4> ReadShading(Mesh mesh)
	{
		if (!mesh)
		{
			return null;
		}
		List<Vector4> uvs = new List<Vector4>(mesh.vertexCount);
		mesh.GetUVs(0, uvs);
		return uvs;
	}

	private Vector3[] nearVertices, colliderVertices;
	private int[] colliderTriangles;

	/// The group of a big planet's collider tiles, and its tiles' names ("Terrain Collider 1".."Terrain Collider 24")
	public const string CollidersName = "Terrain Colliders";

	/// A collider with more triangles than this is split into tiles: one MeshCollider of Humble Abode's whole near
	/// mesh (2.9 million triangles) needed about 277 MB for its tree, and cutting a hole meant baking a second one
	/// beside it; the editor ran out of memory doing that at a village
	private const int TiledAbove = 300000;

	/// Tiles across each face of the cube the sphere is made from: 2 gives 24 tiles of about 120,000 triangles. Few
	/// and big, so a body seldom crosses a seam
	private const int TileGrid = 2;

	/// One piece of the planet's collider: its own mesh (the uncut one, and a cut copy while a hole touches it), its
	/// vertices and triangles as cut from the whole (in the generator's unit space), and the cone of directions it
	/// covers, so a hole far from it is never looked at
	private class ColliderTile
	{
		public MeshCollider collider;
		public Mesh uncut, cut, baking;
		public Vector3[] vertices;
		public int[] triangles, cutBuffer;
		/// Which of its vertices it shares with another tile
		public bool[] seam;
		/// Two buffers for cuts, taken in turn: the contacts' fix (ModifyTerrainContacts) reads the triangles of the mesh
		/// in use while the next cut is written into the other
		public readonly int[][] cutBuffers = new int[2][];
		public int nextBuffer;
		public int cutCount;
		public Vector3 centre;
		public float reach;
		public JobHandle bake;
		public readonly List<TerrainHoles.Hole> applied = new(), pending = new();
		public TerrainHoles.Hole[] cuts;

		/// Whether a hole could hold any of the tile's triangles: the hole's cone of directions (its rectangle's
		/// furthest corner from its centre) meets the tile's
		public bool Touches(TerrainHoles.Hole hole)
		{
			float x = Mathf.Max(Mathf.Abs(hole.x.x), Mathf.Abs(hole.x.y));
			float y = Mathf.Max(Mathf.Abs(hole.y.x), Mathf.Abs(hole.y.y));
			float holeReach = Mathf.Atan(Mathf.Sqrt(x * x + y * y));
			float apart = Mathf.Acos(Mathf.Clamp(Vector3.Dot(centre, hole.centre.normalized), -1, 1));
			return apart <= reach + holeReach + 0.01f;
		}
	}

	private ColliderTile[] tiles;
	private readonly List<ColliderTile> bakingTiles = new();
	private readonly List<ColliderTile> recut = new();

	/// Whether the planet's collider is in place (made in its first frames in play)
	public bool TerrainReady => tiles != null;

	/// Whether a collider is a planet's own ground: its whole collider ("Terrain Mesh") or one of its tiles
	public static bool IsTerrain(Collider collider)
	{
		return collider && (IsTerrainTile(collider) || collider.name == "Terrain Mesh");
	}

	/// Whether a collider is one of a big planet's collider tiles (cheap: no name read, for every physics step)
	public static bool IsTerrainTile(Collider collider)
	{
		return collider && Shapes.ContainsKey(collider.GetInstanceID());
	}

	/// Which tile a direction (in the generator's unit space) falls in: the cube face its largest axis points to,
	/// then the cell of a TileGrid by TileGrid grid on that face. A triangle belongs to the tile of its centre
	public static int TileOf(Vector3 direction)
	{
		float ax = Mathf.Abs(direction.x), ay = Mathf.Abs(direction.y), az = Mathf.Abs(direction.z);
		int face;
		float u, v;
		if (ax >= ay && ax >= az)
		{
			face = direction.x > 0 ? 0 : 1;
			u = direction.y / ax;
			v = direction.z / ax;
		}
		else if (ay >= az)
		{
			face = direction.y > 0 ? 2 : 3;
			u = direction.x / ay;
			v = direction.z / ay;
		}
		else
		{
			face = direction.z > 0 ? 4 : 5;
			u = direction.x / az;
			v = direction.y / az;
		}

		int i = Mathf.Clamp((int)((u + 1) * 0.5f * TileGrid), 0, TileGrid - 1);
		int j = Mathf.Clamp((int)((v + 1) * 0.5f * TileGrid), 0, TileGrid - 1);
		return (face * TileGrid + j) * TileGrid + i;
	}

	/// The tile collider a direction (in the generator's unit space) falls in, or the whole collider
	public MeshCollider TerrainColliderAt(Vector3 direction)
	{
		if (tiles == null)
		{
			return null;
		}
		return tiles.Length == 1 ? tiles[0].collider : tiles[TileOf(direction)].collider;
	}

	/// A ray against the planet's own collider only (all its tiles), never anything standing on it: the nearest hit.
	/// The tile under the ray's start is tried first (most rays come down from above), then only tiles whose boxes
	/// the ray enters before that hit
	public bool RaycastTerrain(Ray ray, out RaycastHit hit, float maxDistance)
	{
		hit = default;
		if (tiles == null)
		{
			return false;
		}
		MeshCollider first = tiles.Length == 1 ? tiles[0].collider : tiles[TileOf(transform.InverseTransformPoint(ray.origin))].collider;
		bool found = first.Raycast(ray, out hit, maxDistance);
		foreach (ColliderTile tile in tiles)
		{
			float reach = found ? hit.distance : maxDistance;
			if (tile.collider == first || !tile.collider.bounds.IntersectRay(ray, out float entry) || entry > reach)
			{
				continue;
			}
			if (tile.collider.Raycast(ray, out RaycastHit tileHit, reach))
			{
				hit = tileHit;
				found = true;
			}
		}

		return found;
	}

	/// The collider: one MeshCollider on "Terrain Mesh" for a small body, or for a big one tiles under "Terrain
	/// Colliders", each its own mesh of the triangles whose centres fall in it (their vertices copied, so the seams
	/// are exactly the same points on both sides), baked together on jobs
	private void BuildColliders(GameObject terrainHolder)
	{
		Stopwatch timer = Stopwatch.StartNew();
		int[] triangles = UncutColliderTriangles;
		if (triangles.Length / 3 <= TiledAbove)
		{
			MeshCollider single = terrainHolder.TryGetComponent(out MeshCollider existing) ? existing : terrainHolder.AddComponent<MeshCollider>();
			MeshBaker.BakeMeshImmediate(collisionMesh);
			single.sharedMesh = collisionMesh;
			tiles = new[] { new ColliderTile { collider = single, uncut = collisionMesh, centre = Vector3.up, reach = Mathf.PI } };
			return;
		}

		if (terrainHolder.TryGetComponent(out MeshCollider whole))
		{
			Destroy(whole);
		}

		Vector3[] vertices = ColliderVertices;
		int count = 6 * TileGrid * TileGrid;
		int[] sizes = new int[count];
		for (int t = 0; t < triangles.Length; t += 3)
		{
			sizes[TileOf(vertices[triangles[t]] + vertices[triangles[t + 1]] + vertices[triangles[t + 2]])] += 3;
		}

		int[][] tileTriangles = new int[count][];
		for (int k = 0; k < count; k++)
		{
			tileTriangles[k] = new int[sizes[k]];
			sizes[k] = 0;
		}
		for (int t = 0; t < triangles.Length; t += 3)
		{
			int k = TileOf(vertices[triangles[t]] + vertices[triangles[t + 1]] + vertices[triangles[t + 2]]);
			int[] into = tileTriangles[k];
			into[sizes[k]++] = triangles[t];
			into[sizes[k]++] = triangles[t + 1];
			into[sizes[k]++] = triangles[t + 2];
		}

		// The vertices on the seams, used by more than one tile: only contacts on faces touching them can meet another
		// tile's edge (ModifyTerrainContacts)
		int[] firstTile = new int[vertices.Length];
		System.Array.Fill(firstTile, -1);
		bool[] onSeam = new bool[vertices.Length];
		for (int k = 0; k < count; k++)
		{
			foreach (int global in tileTriangles[k])
			{
				if (firstTile[global] < 0)
				{
					firstTile[global] = k;
				}
				else if (firstTile[global] != k)
				{
					onSeam[global] = true;
				}
			}
		}

		// Each tile's vertices, renumbered: local[] maps the whole mesh's index to the tile's, put back to -1 after
		int[] local = new int[vertices.Length];
		System.Array.Fill(local, -1);
		List<int> used = new List<int>();
		Transform group = new GameObject(CollidersName).transform;
		group.SetParent(transform, false);
		group.gameObject.layer = terrainHolder.layer;
		group.gameObject.tag = terrainHolder.tag;
		tiles = new ColliderTile[count];
		for (int k = 0; k < count; k++)
		{
			int[] tileTris = tileTriangles[k];
			used.Clear();
			for (int i = 0; i < tileTris.Length; i++)
			{
				int global = tileTris[i];
				if (local[global] < 0)
				{
					local[global] = used.Count;
					used.Add(global);
				}
				tileTris[i] = local[global];
			}

			Vector3[] tileVertices = new Vector3[used.Count];
			bool[] tileSeam = new bool[used.Count];
			Vector3 sum = Vector3.zero;
			for (int i = 0; i < used.Count; i++)
			{
				tileVertices[i] = vertices[used[i]];
				tileSeam[i] = onSeam[used[i]];
				sum += tileVertices[i].normalized;
				local[used[i]] = -1;
			}
			Vector3 centre = sum.normalized;
			float nearest = 1;
			foreach (Vector3 vertex in tileVertices)
			{
				nearest = Mathf.Min(nearest, Vector3.Dot(vertex.normalized, centre));
			}

			string tileName = "Terrain Collider " + (k + 1);
			Mesh mesh = TileMesh(tileName, tileVertices, tileTris, tileTris.Length);
			GameObject tileObject = new GameObject(tileName) { layer = terrainHolder.layer, tag = terrainHolder.tag };
			tileObject.transform.SetParent(group, false);
			tiles[k] = new ColliderTile
			{
				collider = tileObject.AddComponent<MeshCollider>(),
				uncut = mesh,
				vertices = tileVertices,
				triangles = tileTris,
				seam = tileSeam,
				centre = centre,
				reach = Mathf.Acos(Mathf.Clamp(nearest, -1, 1)),
			};
		}

		// One after another: baked all at once on jobs, the physics engine's working memory for 24 trees at a time stayed
		// reserved after (about 300 MB more at the start of play)
		foreach (ColliderTile tile in tiles)
		{
			MeshBaker.BakeMeshImmediate(tile.uncut);
			tile.collider.sharedMesh = tile.uncut;
			tile.collider.hasModifiableContacts = true;
			Shapes[tile.collider.GetInstanceID()] = new TileShape(tile.vertices, tile.triangles, tile.triangles.Length, tile.seam);
		}
		Physics.ContactModifyEvent -= ModifyTerrainContacts;
		Physics.ContactModifyEvent += ModifyTerrainContacts;
		LastCut = $"collider made in {count} tiles in {timer.ElapsedMilliseconds} ms";
	}

	/// A tile's triangles as its collider has them now (the face indices of its contacts count into these), and which
	/// of its vertices it shares with another tile
	private sealed class TileShape
	{
		public readonly Vector3[] vertices;
		public readonly int[] triangles;
		public readonly int count;
		public readonly bool[] seam;

		public TileShape(Vector3[] vertices, int[] triangles, int count, bool[] seam)
		{
			this.vertices = vertices;
			this.triangles = triangles;
			this.count = count;
			this.seam = seam;
		}
	}

	/// The tiles' shapes by their colliders' instance IDs, and the walkers' colliders whose contacts with them are put
	/// right. Read on the physics engine's threads during a step and only changed between steps, so plain collections
	/// are safe
	private static readonly Dictionary<int, TileShape> Shapes = new();
	private static readonly HashSet<int> Walkers = new();

	/// A contact this far (cosine) from the face it's on is on an edge or corner, not the face (a face's own contacts
	/// have its normal to within rounding)
	private static readonly float EdgeContactCos = Mathf.Cos(2 * Mathf.Deg2Rad);

	/// Puts right a walker's contacts with the planets' collider tiles where they meet (ModifyTerrainContacts): the
	/// astronaut's capsule
	public static void SmoothSeamsFor(Collider walker)
	{
		if (walker)
		{
			Walkers.Add(walker.GetInstanceID());
		}
	}

	/// Separate colliders share no edges, so where a walker crossing a seam touches the next tile's boundary edge, the
	/// physics engine gives the contact the edge's normal, tilted up to tens of degrees off the ground (inside one mesh
	/// it knows the faces either side and drops such contacts). Walking past a corner of the next tile, the astronaut
	/// met its edge at 34 degrees off the ground and was stopped 1 m/s in a step and thrown 3.5 m/s up. Each of a
	/// walker's contacts on a face at a seam is given that face's normal instead. Only walkers': the ships park across
	/// seams without it, and their skids' contacts are left as the engine makes them
	private static void ModifyTerrainContacts(PhysicsScene scene, NativeArray<ModifiableContactPair> pairs)
	{
		for (int p = 0; p < pairs.Length; p++)
		{
			ModifiableContactPair pair = pairs[p];
			Quaternion rotation;
			if (Walkers.Contains(pair.otherColliderInstanceID) && Shapes.TryGetValue(pair.colliderInstanceID, out TileShape shape))
			{
				rotation = pair.rotation;
			}
			else if (Walkers.Contains(pair.colliderInstanceID) && Shapes.TryGetValue(pair.otherColliderInstanceID, out shape))
			{
				rotation = pair.otherRotation;
			}
			else
			{
				continue;
			}

			for (int i = 0; i < pair.contactCount; i++)
			{
				int face = (int)pair.GetFaceIndex(i);
				if (face < 0 || face * 3 + 2 >= shape.count)
				{
					continue;
				}
				int ia = shape.triangles[face * 3], ib = shape.triangles[face * 3 + 1], ic = shape.triangles[face * 3 + 2];
				// Away from the seams the engine knows the faces either side: left alone
				if (!shape.seam[ia] && !shape.seam[ib] && !shape.seam[ic])
				{
					continue;
				}
				// (normalised by hand: the generator's space is the unit sphere, where a triangle's cross product is about
				// 1e-5 long, and Vector3.normalized turns anything that short into zero)
				Vector3 a = shape.vertices[ia], b = shape.vertices[ib], c = shape.vertices[ic];
				Vector3 cross = Vector3.Cross(b - a, c - a);
				float length = cross.magnitude;
				if (length <= 0)
				{
					continue;
				}
				Vector3 faceNormal = rotation * (cross / length);
				Vector3 normal = pair.GetNormal(i);
				float along = Vector3.Dot(normal, faceNormal);
				if (Mathf.Abs(along) < EdgeContactCos)
				{
					pair.SetNormal(i, along >= 0 ? faceNormal : -faceNormal);
				}
			}
		}
	}

	private static Mesh TileMesh(string meshName, Vector3[] vertices, int[] triangles, int triangleCount)
	{
		Mesh mesh = new Mesh
		{
			name = meshName,
			hideFlags = HideFlags.DontSave,
			indexFormat = vertices.Length < 65535 ? UnityEngine.Rendering.IndexFormat.UInt16 : UnityEngine.Rendering.IndexFormat.UInt32,
		};
		mesh.SetVertices(vertices);
		mesh.SetTriangles(triangles, 0, triangleCount, 0, true);
		return mesh;
	}

	private void OnHolesChanged(CelestialBody changed)
	{
		if (changed && changed == GetComponentInParent<CelestialBody>())
		{
			ApplyHoles();
		}
	}

	/// The cut running on a worker thread (the near mesh's triangles kept, into nearCut; and the tiles' in recut), and
	/// whether the holes changed again while it ran or the tiles baked. One cut at a time, so the buffers are reused:
	/// a fresh 35 MB array for every cut piled up in the managed heap
	private Task<int> cutting;
	private int[] nearCut;
	private bool cutAgain, everCut;
	private Stopwatch cutTimer;
	private double cutMainMs;

	/// The last cut's timings (ms): the main thread's share and the whole cut, start to the colliders swapped in, and
	/// how many collider tiles it re-baked (before any cut, how long the tiles took to make)
	public string LastCut { get; private set; } = "";

	/// Leave out the triangles of the near mesh and the collider whose centres fall inside a registered hole
	/// (TerrainHoles). The far meshes (LOD1, LOD2) keep theirs: from that far the finer ground is under a pixel.
	/// Does nothing on a body that has never had a hole. Only the collider tiles a hole can reach are cut and baked
	/// again; the rest keep their meshes. The cut runs on a worker thread (it took over 100 ms on the main thread, a
	/// hitch each time a settlement came into reach), is put in by FinishCut, and the tiles' bakes by FinishTileBakes,
	/// both from Update.
	private void ApplyHoles()
	{
		IReadOnlyList<TerrainHoles.Hole> holes = TerrainHoles.For(GetComponentInParent<CelestialBody>());
		if (holes.Count == 0 && !everCut)
		{
			return;
		}
		if (NearMesh == null || tiles == null)
		{
			return;
		}
		if (HolesBusy)
		{
			if (!cutAgain)
			{
				RefreshLog.Write("planet", "holes changed while cutting: cut again after");
			}
			cutAgain = true;
			return;
		}

		everCut = true;
		cutTimer = Stopwatch.StartNew();
		TerrainHoles.Hole[] cuts = new TerrainHoles.Hole[holes.Count];
		for (int i = 0; i < cuts.Length; i++)
		{
			cuts[i] = holes[i];
		}

		recut.Clear();
		foreach (ColliderTile tile in tiles)
		{
			tile.pending.Clear();
			foreach (TerrainHoles.Hole hole in cuts)
			{
				if (tile.Touches(hole))
				{
					tile.pending.Add(hole);
				}
			}
			if (SameHoles(tile.pending, tile.applied))
			{
				continue;
			}

			// (only the single collider of a small body has no arrays of its own: they are the whole collider's)
			tile.vertices ??= ColliderVertices;
			tile.triangles ??= UncutColliderTriangles;
			if (tile.pending.Count > 0)
			{
				tile.cutBuffer = tile.cutBuffers[tile.nextBuffer] ??= new int[tile.triangles.Length];
				tile.nextBuffer ^= 1;
			}
			tile.cuts = tile.pending.ToArray();
			recut.Add(tile);
		}

		Vector3[] near = NearVertices;
		int[] nearTriangles = UncutNearTriangles;
		nearCut ??= new int[nearTriangles.Length];
		int[] into = nearCut;
		ColliderTile[] work = recut.ToArray();
		PlanetRenderTiles render = renderTiles;
		render?.PrepareCut(cuts);
		bool cutNear = render == null || !PlanetRenderTiles.Enabled;
		RefreshLog.Write("planet", $"cutting {cuts.Length} holes, {work.Length} collider tiles to cut again");
		cutting = Task.Run(() =>
		{
			render?.RunCut();
			foreach (ColliderTile tile in work)
			{
				if (tile.cuts.Length > 0)
				{
					tile.cutCount = CutHoles(tile.vertices, tile.triangles, tile.cuts, tile.cutBuffer);
				}
			}
			return cutNear ? CutHoles(near, nearTriangles, cuts, into) : -1;
		});
	}

	private static bool SameHoles(List<TerrainHoles.Hole> a, List<TerrainHoles.Hole> b)
	{
		if (a.Count != b.Count)
		{
			return false;
		}
		foreach (TerrainHoles.Hole hole in a)
		{
			if (!b.Contains(hole))
			{
				return false;
			}
		}

		return true;
	}

	/// Put a finished cut in: the near mesh's triangles now, each re-cut tile's mesh once it has baked on a job
	/// (FinishTileBakes); a tile no hole touches any more goes back to its uncut mesh
	private void FinishCut()
	{
		Task<int> task = cutting;
		cutting = null;
		Stopwatch timer = Stopwatch.StartNew();
		if (task.IsFaulted)
		{
			Debug.LogException(task.Exception);
			recut.Clear();
		}
		else if (NearMesh != null)
		{
			// (-1: drawn in tiles, so the near mesh's own cut was skipped)
			nearCutStale = task.Result < 0;
			if (!nearCutStale)
			{
				NearMesh.SetTriangles(nearCut, 0, task.Result, 0, true);
			}
			renderTiles?.FinishCut();
			tilesToMesh.AddRange(recut);
			recut.Clear();
		}

		cutMainMs = timer.Elapsed.TotalMilliseconds;
		cutTilesBaked = 0;
		LogTimer(timer, "Terrain holes (main thread)");
		if (tilesToMesh.Count == 0)
		{
			FinishedCutting(0);
		}
	}

	/// Main-thread time a frame may spend making re-cut tiles' meshes, and swapping baked ones in (ms): at least one
	/// tile a frame either way. All at once, a teleport's dozen re-cut tiles were frames of hundreds of ms
	private const double TileSliceMs = 2;

	/// Off: re-cut tiles are meshed in one go and swapped in together once all have baked, as before 2026-10-24 (a
	/// switch to rule the slicing out when ground misbehaves)
	public static bool SliceTileWork = true;

	/// Re-cut tiles waiting for their meshes, the number swapped in so far in this cut, and what to do once the holes
	/// are all in (WhenHolesCut)
	private readonly List<ColliderTile> tilesToMesh = new();
	private int cutTilesBaked;
	private readonly List<System.Action> afterCut = new();

	/// Whether holes are being cut or the cut tiles baked and swapped in
	public bool HolesBusy => cutting != null || tilesToMesh.Count > 0 || bakingTiles.Count > 0 || cutAgain;

	/// Run an action once the holes changed now are cut into the near mesh and every collider tile (next frame at the
	/// soonest): a patch whose hole is closed keeps its ground and collider until the planet's own are back under it,
	/// so nothing falls through between
	public void WhenHolesCut(System.Action action)
	{
		afterCut.Add(action);
	}

	private void RunAfterCut()
	{
		System.Action[] run = afterCut.ToArray();
		afterCut.Clear();
		foreach (System.Action action in run)
		{
			action();
		}
	}

	/// Make re-cut tiles' meshes and start their bakes on jobs, a slice a frame
	private void MeshTiles()
	{
		Stopwatch timer = Stopwatch.StartNew();
		int made = 0;
		while (tilesToMesh.Count > 0 && (made == 0 || !SliceTileWork || timer.Elapsed.TotalMilliseconds < TileSliceMs))
		{
			ColliderTile tile = tilesToMesh[0];
			tilesToMesh.RemoveAt(0);
			tile.baking = tile.cuts.Length == 0 ? tile.uncut : TileMesh(tile.uncut.name + " (holes)", tile.vertices, tile.cutBuffer, tile.cutCount);
			tile.bake = new BakeJob(tile.baking.GetInstanceID()).Schedule();
			bakingTiles.Add(tile);
			made++;
		}
		JobHandle.ScheduleBatchedJobs();
		cutMainMs += timer.Elapsed.TotalMilliseconds;
	}

	/// Swap baked tiles in as their bakes finish, a slice a frame, and drop the cut copies they replace. Each tile is
	/// whole by itself: a hole's own ground and collider are in before it is cut (GroundPatch), and stay until the
	/// tiles are back (WhenHolesCut)
	private void FinishTileBakes()
	{
		Stopwatch timer = Stopwatch.StartNew();
		int swapped = 0;
		if (!SliceTileWork && (tilesToMesh.Count > 0 || bakingTiles.Exists(t => !t.bake.IsCompleted)))
		{
			return;
		}
		for (int i = 0; i < bakingTiles.Count && (swapped == 0 || !SliceTileWork || timer.Elapsed.TotalMilliseconds < TileSliceMs); i++)
		{
			ColliderTile tile = bakingTiles[i];
			if (!tile.bake.IsCompleted)
			{
				continue;
			}
			bakingTiles.RemoveAt(i--);
			swapped++;
			tile.bake.Complete();
			tile.collider.sharedMesh = tile.baking;
			if (tile.collider.hasModifiableContacts)
			{
				bool whole = tile.baking == tile.uncut;
				Shapes[tile.collider.GetInstanceID()] = new TileShape(tile.vertices, whole ? tile.triangles : tile.cutBuffer, whole ? tile.triangles.Length : tile.cutCount, tile.seam);
			}
			if (tile.cut && tile.cut != tile.baking)
			{
				DestroyGenerated(tile.cut);
			}
			tile.cut = tile.baking == tile.uncut ? null : tile.baking;
			tile.baking = null;
			tile.applied.Clear();
			tile.applied.AddRange(tile.pending);
		}
		cutTilesBaked += swapped;
		cutMainMs += timer.Elapsed.TotalMilliseconds;
		if (bakingTiles.Count == 0 && tilesToMesh.Count == 0)
		{
			FinishedCutting(cutTilesBaked);
		}
	}

	private void FinishedCutting(int tilesBaked)
	{
		double total = cutTimer != null ? cutTimer.Elapsed.TotalMilliseconds : 0;
		LastCut = $"main thread {cutMainMs:F1} ms, in all {total:F0} ms, {tilesBaked} of {tiles.Length} collider tiles baked";
		RefreshLog.Write("planet", "holes cut: " + LastCut);
		if (logTimers)
		{
			Debug.Log("Terrain holes: " + LastCut);
		}
		if (cutAgain)
		{
			cutAgain = false;
			ApplyHoles();
		}
	}

	/// The same test as TerrainHoles.Hole.Contains, written out in floats: it runs for every one of the near mesh's
	/// three million triangles, where the vector maths took half a second. The triangle's centre needs no normalising,
	/// as the test is the same for any length of the direction. The triangles kept go into kept (as long as
	/// triangles); returns how many indices it holds
	private static int CutHoles(Vector3[] vertices, int[] triangles, TerrainHoles.Hole[] holes, int[] kept)
	{
		int count = 0;
		for (int t = 0; t < triangles.Length; t += 3)
		{
			int a = triangles[t], b = triangles[t + 1], c = triangles[t + 2];
			Vector3 va = vertices[a], vb = vertices[b], vc = vertices[c];
			float x = va.x + vb.x + vc.x, y = va.y + vb.y + vc.y, z = va.z + vb.z + vc.z;
			bool inside = false;
			for (int h = 0; h < holes.Length && !inside; h++)
			{
				TerrainHoles.Hole hole = holes[h];
				float along = x * hole.centre.x + y * hole.centre.y + z * hole.centre.z;
				if (along <= 0)
				{
					continue;
				}
				float u = (x * hole.east.x + y * hole.east.y + z * hole.east.z) / along;
				float v = (x * hole.north.x + y * hole.north.y + z * hole.north.z) / along;
				inside = u >= hole.x.x && u <= hole.x.y && v >= hole.y.x && v <= hole.y.y && (hole.Only == null || hole.Only(new Vector3(x, y, z)));
			}

			if (inside)
			{
				continue;
			}
			kept[count++] = a;
			kept[count++] = b;
			kept[count++] = c;
		}

		return count;
	}

	private void OnDestroy()
	{
		TerrainHoles.Changed -= OnHolesChanged;
		renderTiles?.Dispose();
		renderTiles = null;
		cutting = null;
		foreach (ColliderTile tile in bakingTiles)
		{
			tile.bake.Complete();
			if (tile.baking != tile.uncut)
			{
				DestroyGenerated(tile.baking);
			}
		}
		bakingTiles.Clear();
		if (tiles != null)
		{
			foreach (ColliderTile tile in tiles)
			{
				if (tile.collider)
				{
					Shapes.Remove(tile.collider.GetInstanceID());
				}
				DestroyGenerated(tile.cut);
				if (tile.uncut != collisionMesh)
				{
					DestroyGenerated(tile.uncut);
				}
			}
			tiles = null;
		}
		ReleaseAllBuffers();

		// Generated meshes and materials are marked DontSave, which also means Unity never frees them by itself: without
		// this every play session leaked the planets' meshes (hundreds of MB) until the editor ran out of memory
		if (lodMeshes != null)
		{
			foreach (Mesh mesh in lodMeshes)
			{
				DestroyGenerated(mesh);
			}

			lodMeshes = null;
		}

		DestroyGenerated(collisionMesh);
		DestroyGenerated(previewMesh);
		DestroyGenerated(terrainMatInstance);
	}

	private static void DestroyGenerated(Object generated)
	{
		if (generated == null)
		{
			return;
		}

		if (Application.isPlaying)
		{
			Destroy(generated);
		}
		else
		{
			DestroyImmediate(generated);
		}
	}

	private bool CanGenerateMesh()
	{
		return ComputeHelper.CanRunEditModeCompute && body.shape && body.shape.heightMapCompute;
	}

	private void LogTimer(Stopwatch sw, string text)
	{
		if (logTimers)
		{
			Debug.Log(text + " " + sw.ElapsedMilliseconds + " ms.");
		}
	}

	private bool InGameMode => Application.isPlaying;

	private bool InEditMode => !Application.isPlaying;

	public class TerrainData
	{
		public float[] heights;
		public Vector4[] uvs;
	}

	[System.Serializable]
	public class ResolutionSettings
	{
		public const int numLODLevels = 3;
		private const int maxAllowedResolution = 500;

		public int lod0 = 300;
		public int lod1 = 100;
		public int lod2 = 50;
		public int collider = 100;

		public int GetLODResolution(int lodLevel)
		{
			switch (lodLevel)
			{
				case 0:
					return lod0;
				case 1:
					return lod1;
				case 2:
					return lod2;
			}

			return lod2;
		}

		public void ClampResolutions()
		{
			lod0 = Mathf.Min(maxAllowedResolution, lod0);
			lod1 = Mathf.Min(maxAllowedResolution, lod1);
			lod2 = Mathf.Min(maxAllowedResolution, lod2);
			collider = Mathf.Min(maxAllowedResolution, collider);
		}
	}
}