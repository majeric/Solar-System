using System.Collections.Generic;
using Unity.Jobs;
using UnityEngine;

[ExecuteInEditMode]
public class CelestialBodyGenerator : MonoBehaviour
{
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
	private Camera cam;

	private Vector2 heightMinMax;

	// Game mode data 
	private int activeLODIndex = -1;
	private MeshFilter terrainMeshFilter;
	private Material terrainMatInstance;

	private static Dictionary<int, SphereMesh> sphereGenerators;

	private void Start()
	{
		if (InGameMode)
		{
			cam = Camera.main;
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

		if (bakingCollider && colliderBake.IsCompleted)
		{
			FinishColliderBake(true);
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
			for (var i = 0; i < lodMeshes.Length; i++)
			{
				var lodTerrainHeightMinMax = GenerateTerrainMesh(ref lodMeshes[i], resolutionSettings.GetLODResolution(i));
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
			var terrainHolder = GetOrCreateMeshObject("Terrain Mesh", null, terrainMatInstance);
			terrainMeshFilter = terrainHolder.GetComponent<MeshFilter>();

			// Add collider
			MeshCollider collider;
			if (!terrainHolder.TryGetComponent(out collider))
			{
				collider = terrainHolder.AddComponent<MeshCollider>();
			}

			var collisionBakeTimer = System.Diagnostics.Stopwatch.StartNew();
			MeshBaker.BakeMeshImmediate(collisionMesh);
			collider.sharedMesh = collisionMesh;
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

				var terrainMeshTimer = System.Diagnostics.Stopwatch.StartNew();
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
				var shadingData = body.shading.GenerateShadingData(vertexBuffer);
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
		if (lodIndex != activeLODIndex && terrainMeshFilter)
		{
			activeLODIndex = lodIndex;
			terrainMeshFilter.sharedMesh = lodMeshes[lodIndex];
		}
	}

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
		var vertices = new Vector3[] { Vector3.zero };
		ComputeHelper.CreateStructuredBuffer(ref vertexBuffer, vertices);
		body.shape.CalculateHeights(vertexBuffer);
	}

	// Generates terrain mesh based on heights generated by the Shape object
	// Shading data from the Shading object is stored in the mesh uvs
	// Returns the min/max height of the terrain
	private Vector2 GenerateTerrainMesh(ref Mesh mesh, int resolution)
	{
		var (vertices, triangles) = CreateSphereVertsAndTris(resolution);
		ComputeHelper.CreateStructuredBuffer(ref vertexBuffer, vertices);

		var edgeLength = (vertices[triangles[0]] - vertices[triangles[1]]).magnitude;

		// Set heights
		var heights = body.shape.CalculateHeights(vertexBuffer);

		// Perturb vertices to give terrain a less perfectly smooth appearance
		if (body.shape.perturbVertices && body.shape.perturbCompute)
		{
			var perturbShader = body.shape.perturbCompute;
			var maxperturbStrength = body.shape.perturbStrength * edgeLength / 2;

			perturbShader.SetBuffer(0, "points", vertexBuffer);
			perturbShader.SetInt("numPoints", vertices.Length);
			perturbShader.SetFloat("maxStrength", maxperturbStrength);

			ComputeHelper.Run(perturbShader, vertices.Length);
			var pertData = new Vector3[vertices.Length];
			vertexBuffer.GetData(vertices);
		}

		// Calculate terrain min/max height and set heights of vertices
		var minHeight = float.PositiveInfinity;
		var maxHeight = float.NegativeInfinity;
		for (var i = 0; i < heights.Length; i++)
		{
			var height = heights[i];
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
		var shadingData = body.shading.GenerateShadingData(vertexBuffer);
		mesh.SetUVs(0, shadingData);

		// Create crude tangents (vectors perpendicular to surface normal)
		// This is needed (even though normal mapping is being done with triplanar)
		// because surfaceshader wants normals in tangent space
		var normals = mesh.normals;
		var crudeTangents = new Vector4[mesh.vertices.Length];
		for (var i = 0; i < vertices.Length; i++)
		{
			var normal = normals[i];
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
			var near = lodMeshes[0];
			CreateMesh(ref collisionMesh, near.vertexCount);
			collisionMesh.vertices = near.vertices;
			collisionMesh.triangles = near.triangles;
			return;
		}

		var (vertices, triangles) = CreateSphereVertsAndTris(resolution);
		ComputeHelper.CreateStructuredBuffer(ref vertexBuffer, vertices);

		// Set heights
		var heights = body.shape.CalculateHeights(vertexBuffer);
		for (var i = 0; i < vertices.Length; i++)
		{
			var height = heights[i];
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
		var terrainHolder = GetOrCreateMeshObject("Terrain Mesh", previewMesh, body.shading.terrainMaterial);
	}

	// Gets child object with specified name.
	// If it doesn't exist, then creates object with that name, adds mesh renderer/filter and attaches mesh and material
	private GameObject GetOrCreateMeshObject(string name, Mesh mesh, Material material)
	{
		// Find/create object
		var child = transform.Find(name);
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

		var generator = sphereGenerators[resolution];

		var vertices = new Vector3[generator.Vertices.Length];
		var triangles = new int[generator.Triangles.Length];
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

	/// The terrain's material instance (for ground that must shade exactly like the planet's)
	public Material TerrainMaterial => terrainMatInstance;

	/// The near mesh's triangles before any hole was cut, kept once the first hole is cut
	private int[] uncutNear;

	/// The near mesh's and the collider's whole triangle lists, holes or not (the generated collider mesh is never cut:
	/// the collider takes a cut copy of it)
	public int[] UncutNearTriangles => uncutNear ?? NearMesh?.triangles;

	public int[] UncutColliderTriangles => collisionMesh?.triangles;

	/// The collider's cut copy while it bakes on a job, and the one in use once it's done. Baking the whole planet's
	/// collider on the main thread held the game up for a quarter of a second
	private Mesh bakingCollider, cutCollider;

	private JobHandle colliderBake;

	private void OnHolesChanged(CelestialBody changed)
	{
		if (changed && changed == GetComponentInParent<CelestialBody>()) ApplyHoles();
	}

	/// The near mesh's and the collider's vertices and the collider's triangles as generated, read once when the first
	/// hole is cut: the cut runs on a worker thread from these. Reading them from the meshes each time cost more than
	/// the cut itself
	private Vector3[] nearVertices, colliderVertices;
	private int[] colliderTriangles;

	/// The cut running on a worker thread (the near mesh's triangles, the collider's), and whether the holes changed
	/// again while it ran
	private System.Threading.Tasks.Task<(int[] near, int[] collider)> cutting;
	private bool cutAgain;
	private System.Diagnostics.Stopwatch cutTimer;

	/// Leave out the triangles of the near mesh and the collider whose centres fall inside a registered hole
	/// (TerrainHoles). The far meshes (LOD1, LOD2) keep theirs: from that far the finer ground is under a pixel.
	/// Does nothing on a body that has never had a hole. The cut runs on a worker thread (it took over 100 ms on the
	/// main thread, a hitch each time a settlement came into reach) and is put in by FinishCut, from Update.
	private void ApplyHoles()
	{
		var holes = TerrainHoles.For(GetComponentInParent<CelestialBody>());
		if (holes.Count == 0 && uncutNear == null) return;
		if (NearMesh == null || collisionMesh == null) return;
		if (cutting != null)
		{
			cutAgain = true;
			return;
		}

		cutTimer = System.Diagnostics.Stopwatch.StartNew();
		var cuts = new TerrainHoles.Hole[holes.Count];
		for (var i = 0; i < cuts.Length; i++)
		{
			cuts[i] = holes[i];
		}

		uncutNear ??= NearMesh.triangles;
		nearVertices ??= NearMesh.vertices;
		colliderVertices ??= collisionMesh.vertices;
		colliderTriangles ??= collisionMesh.triangles;
		var near = nearVertices;
		var nearTriangles = uncutNear;
		var collider = colliderVertices;
		var triangles = colliderTriangles;
		cutting = System.Threading.Tasks.Task.Run(() => (CutHoles(near, nearTriangles, cuts), CutHoles(collider, triangles, cuts)));
	}

	/// Put a finished cut in: the near mesh's triangles now, the collider's cut copy once it has baked on a job
	/// (FinishColliderBake). Then cut again if the holes changed meanwhile
	private void FinishCut()
	{
		var task = cutting;
		cutting = null;
		if (task.IsFaulted)
		{
			Debug.LogException(task.Exception);
		}
		else if (NearMesh != null && collisionMesh != null)
		{
			var (near, collider) = task.Result;
			var timer = System.Diagnostics.Stopwatch.StartNew();
			NearMesh.SetTriangles(near, 0, true);

			// The collider keeps its old mesh until the cut copy has baked (FinishColliderBake, from Update)
			FinishColliderBake(false);
			bakingCollider = new Mesh { name = collisionMesh.name + " (holes)", hideFlags = collisionMesh.hideFlags, indexFormat = collisionMesh.indexFormat };
			bakingCollider.vertices = colliderVertices;
			bakingCollider.triangles = collider;
			colliderBake = new BakeJob(bakingCollider.GetInstanceID()).Schedule();
			LogTimer(timer, "Terrain holes (main thread)");
			if (cutTimer != null) LogTimer(cutTimer, "Terrain holes (in all)");
		}

		if (cutAgain)
		{
			cutAgain = false;
			ApplyHoles();
		}
	}

	/// Puts the collider's cut copy in once its bake is done, or (use false) throws away one still baking
	private void FinishColliderBake(bool use)
	{
		if (!bakingCollider)
		{
			return;
		}

		colliderBake.Complete();
		if (!use)
		{
			DestroyGenerated(bakingCollider);
			bakingCollider = null;
			return;
		}

		var terrain = transform.Find("Terrain Mesh");
		if (terrain && terrain.TryGetComponent(out MeshCollider meshCollider))
		{
			meshCollider.sharedMesh = bakingCollider;
		}

		DestroyGenerated(cutCollider);
		cutCollider = bakingCollider;
		bakingCollider = null;
	}

	/// The same test as TerrainHoles.Hole.Contains, written out in floats: it runs for every one of the near mesh's
	/// three million triangles, where the vector maths took half a second. The triangle's centre needs no normalising,
	/// as the test is the same for any length of the direction
	private static int[] CutHoles(Vector3[] vertices, int[] triangles, TerrainHoles.Hole[] holes)
	{
		var kept = new int[triangles.Length];
		var count = 0;
		for (var t = 0; t < triangles.Length; t += 3)
		{
			int a = triangles[t], b = triangles[t + 1], c = triangles[t + 2];
			Vector3 va = vertices[a], vb = vertices[b], vc = vertices[c];
			float x = va.x + vb.x + vc.x, y = va.y + vb.y + vc.y, z = va.z + vb.z + vc.z;
			var inside = false;
			for (var h = 0; h < holes.Length && !inside; h++)
			{
				var hole = holes[h];
				var along = x * hole.centre.x + y * hole.centre.y + z * hole.centre.z;
				if (along <= 0) continue;
				var u = (x * hole.east.x + y * hole.east.y + z * hole.east.z) / along;
				var v = (x * hole.north.x + y * hole.north.y + z * hole.north.z) / along;
				inside = u >= hole.x.x && u <= hole.x.y && v >= hole.y.x && v <= hole.y.y;
			}

			if (inside) continue;
			kept[count++] = a;
			kept[count++] = b;
			kept[count++] = c;
		}

		System.Array.Resize(ref kept, count);
		return kept;
	}

	private void OnDestroy()
	{
		TerrainHoles.Changed -= OnHolesChanged;
		cutting = null;
		FinishColliderBake(false);
		DestroyGenerated(cutCollider);
		ReleaseAllBuffers();

		// Generated meshes and materials are marked DontSave, which also means Unity never frees them by itself: without
		// this every play session leaked the planets' meshes (hundreds of MB) until the editor ran out of memory
		if (lodMeshes != null)
		{
			foreach (var mesh in lodMeshes)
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

	private void LogTimer(System.Diagnostics.Stopwatch sw, string text)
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