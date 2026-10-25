using System.Collections.Generic;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Rendering;

/// A big body's near mesh drawn in tiles. As one renderer, Humble Abode's 2.9 million triangles were drawn whole in
/// every pass (the depth, all four shadow cascades, both halves of the camera split), even with nearly all of it
/// behind the horizon or outside the view. Cut into tiles, each with its own bounds, the frustum and the shadow
/// cascades cull it piece by piece; tiles below the horizon are switched off for each camera, and tiles far from it
/// draw the coarse mesh's (LOD1) triangles instead. Every tile keeps casting: in the built-in pipeline a renderer
/// that casts no shadow is left out of the camera's depth texture too, and the ocean and atmosphere, which read it,
/// then drew over the land. Every tile hangs a skirt under its edges so
/// a fine tile beside a coarse one shows no crack. Holes (TerrainHoles) are cut from the tiles they reach.
/// The near mesh itself stays as the data every builder reads; only the drawing changes.
public sealed class PlanetRenderTiles
{
	/// Switch for comparing (false draws the whole near mesh as before)
	public static bool Enabled = true;

	/// Tiles across each face of the cube the directions are sorted by: 6 gives 216 tiles of about 1.6 km on Humble
	/// Abode, small enough that a shadow cascade takes one to four of them
	public const int Grid = 6;

	/// A near mesh over this many triangles is drawn in tiles
	public const int TiledAbove = 300000;

	/// Tiles nearer the camera than this (m, to their bounds) draw the fine triangles: far enough that the coarse
	/// ones only ever stand in near the horizon seen from a few km up
	public static float FineDistance = 8000;

	/// Extra angle (radians, about 900 m round Humble Abode) a tile may lie past the horizon and still be drawn, so
	/// none is ever dropped that should show
	private const float HorizonMargin = 0.15f;

	/// How far the skirts hang below the tiles' edges (m): more than the fine and coarse ground ever differ
	private const float SkirtMetres = 40;

	/// The vertex layout the generator gives its meshes (position, normal, tangent, uv0, all floats, interleaved)
	private struct Vertex
	{
		public Vector3 position;
		public Vector3 normal;
		public Vector4 tangent;
		public Vector4 uv;
	}

	/// One of the source meshes (fine or coarse), with its arrays read once
	private sealed class Level
	{
		public Mesh source;
		public Vector3[] vertices;
		public int[] triangles;
		public int[] localMap;
		public VertexAttributeDescriptor[] layout;
	}

	/// A tile's triangles from one level: their numbers in the level's list, the edges that get skirts (the tile's
	/// own triangle index times 3 plus the edge), its drawn mesh and the holes cut from it
	private sealed class Part
	{
		public Level level;
		public int[] triangles;
		public int[] skirts;
		public Mesh mesh;
		public bool[] keep;
		public TerrainHoles.Hole[] cuts;
		public readonly List<TerrainHoles.Hole> applied = new(), pending = new();
	}

	private sealed class Tile
	{
		public string name;
		public MeshFilter filter;
		public MeshRenderer renderer;
		public Vector3 centre;
		public float reach;
		public Part fine, coarse;
		public bool showingFine = true;
	}

	private readonly Transform _body;
	private readonly GameObject _group;
	private readonly Tile[] _tiles;
	private readonly float _minHeight, _maxHeight;
	private readonly List<Part> _recut = new();
	private bool _shown;

	/// Tiles for a body whose near mesh is big enough to need them, or null (small bodies, or meshes laid out
	/// otherwise, keep their one renderer)
	public static PlanetRenderTiles Create(Transform body, int layer, Mesh near, Mesh coarse, Material material, Vector2 heightMinMax, float scale,
		Vector3[] nearVertices, int[] nearTriangles)
	{
		if (!near || !coarse || near.GetIndexCount(0) / 3 <= TiledAbove || !Interleaved(near) || !Interleaved(coarse))
		{
			return null;
		}

		return new PlanetRenderTiles(body, layer, near, coarse, material, heightMinMax, scale, nearVertices, nearTriangles);
	}

	private PlanetRenderTiles(Transform body, int layer, Mesh near, Mesh coarse, Material material, Vector2 heightMinMax, float scale,
		Vector3[] nearVertices, int[] nearTriangles)
	{
		_body = body;
		_minHeight = heightMinMax.x;
		_maxHeight = Mathf.Max(heightMinMax.y, heightMinMax.x + 1e-6f);
		float drop = SkirtMetres / Mathf.Max(scale, 1);

		_group = new GameObject("Terrain Tiles") { layer = layer };
		_group.transform.SetParent(body, false);
		_group.SetActive(false);

		int count = 6 * Grid * Grid;
		_tiles = new Tile[count];
		for (int k = 0; k < count; k++)
		{
			_tiles[k] = new Tile { name = "Terrain Tile " + (k + 1) };
		}

		// (the near mesh's arrays are the generator's, shared: read only)
		Level fine = ReadLevel(near, nearVertices, nearTriangles), rough = ReadLevel(coarse, coarse.vertices, coarse.triangles);
		Split(fine, false);
		Split(rough, true);

		using (Mesh.MeshDataArray fineData = Mesh.AcquireReadOnlyMeshData(near))
		using (Mesh.MeshDataArray roughData = Mesh.AcquireReadOnlyMeshData(coarse))
		{
			NativeArray<Vertex> fineVertices = fineData[0].GetVertexData<Vertex>();
			NativeArray<Vertex> roughVertices = roughData[0].GetVertexData<Vertex>();
			foreach (Tile tile in _tiles)
			{
				tile.fine.mesh = BuildMesh(tile.fine, fineVertices, drop, tile.name);
				tile.coarse.mesh = BuildMesh(tile.coarse, roughVertices, drop, tile.name + " (coarse)");
				GameObject tileObject = new GameObject(tile.name) { layer = layer };
				tileObject.transform.SetParent(_group.transform, false);
				tile.filter = tileObject.AddComponent<MeshFilter>();
				tile.filter.sharedMesh = tile.fine.mesh;
				tile.renderer = tileObject.AddComponent<MeshRenderer>();
				tile.renderer.sharedMaterial = material;
				tile.renderer.shadowCastingMode = ShadowCastingMode.On;
			}
		}

		_skirtDrop = drop;
		Camera.onPreCull += OnPreCull;
	}

	private readonly float _skirtDrop;

	/// Whether the tiles draw (the body's near level, tiles enabled) or the generator's one renderer does
	public void Show(bool show)
	{
		if (_group && _shown != show)
		{
			_shown = show;
			_group.SetActive(show);
		}
	}

	/// How many triangles the tiles draw for the last camera that looked (fine and coarse), for measuring
	public int DrawnTriangles { get; private set; }

	/// For each camera before it culls: tiles under its horizon off (shadows included), the rest fine or coarse by
	/// distance. Both halves of the camera split stand in the same place, so they agree
	private void OnPreCull(Camera cam)
	{
		if (!_shown || !cam || !_body)
		{
			return;
		}

		Vector3 camPosition = cam.transform.position;
		Vector3 local = _body.InverseTransformPoint(camPosition);
		float d = local.magnitude;
		Vector3 up = d > 0 ? local / d : Vector3.up;
		// The furthest a tile can be round the planet and still show: the camera's horizon over the lowest ground, plus
		// the angle from which the highest ground still pokes over it
		float horizon = d <= _minHeight ? Mathf.PI : Mathf.Acos(_minHeight / d) + Mathf.Acos(Mathf.Min(1, _minHeight / _maxHeight)) + HorizonMargin;
		float fineSq = FineDistance * FineDistance;
		float leaveSq = fineSq * 1.21f;
		int drawn = 0;
		foreach (Tile tile in _tiles)
		{
			float apart = Mathf.Acos(Mathf.Clamp(Vector3.Dot(up, tile.centre), -1, 1));
			bool visible = apart - tile.reach <= horizon;
			if (tile.renderer.forceRenderingOff == visible)
			{
				tile.renderer.forceRenderingOff = !visible;
			}
			if (!visible)
			{
				continue;
			}

			float distanceSq = tile.renderer.bounds.SqrDistance(camPosition);
			bool fine = distanceSq < (tile.showingFine ? leaveSq : fineSq);
			if (fine != tile.showingFine)
			{
				tile.showingFine = fine;
				tile.filter.sharedMesh = fine ? tile.fine.mesh : tile.coarse.mesh;
			}
			drawn += (fine ? tile.fine.triangles.Length : tile.coarse.triangles.Length);
		}

		DrawnTriangles = drawn;
	}

	// ---- holes

	/// Which tiles' parts the holes now reach differently from the last cut (main thread, before RunCut)
	public void PrepareCut(TerrainHoles.Hole[] holes)
	{
		_recut.Clear();
		foreach (Tile tile in _tiles)
		{
			Prepare(tile, tile.fine, holes);
			Prepare(tile, tile.coarse, holes);
		}
	}

	private void Prepare(Tile tile, Part part, TerrainHoles.Hole[] holes)
	{
		part.pending.Clear();
		foreach (TerrainHoles.Hole hole in holes)
		{
			if (Touches(tile.centre, tile.reach, hole))
			{
				part.pending.Add(hole);
			}
		}
		if (SameHoles(part.pending, part.applied))
		{
			return;
		}

		part.cuts = part.pending.ToArray();
		part.keep ??= new bool[part.triangles.Length];
		_recut.Add(part);
	}

	/// The cut itself, safe on a worker thread: which triangles each part keeps
	public void RunCut()
	{
		foreach (Part part in _recut)
		{
			Vector3[] vertices = part.level.vertices;
			int[] triangles = part.level.triangles;
			for (int i = 0; i < part.triangles.Length; i++)
			{
				int t = part.triangles[i] * 3;
				Vector3 a = vertices[triangles[t]], b = vertices[triangles[t + 1]], c = vertices[triangles[t + 2]];
				part.keep[i] = !InHole(a.x + b.x + c.x, a.y + b.y + c.y, a.z + b.z + c.z, part.cuts);
			}
		}
	}

	/// Rebuild the cut parts' meshes (main thread, after RunCut)
	public void FinishCut()
	{
		if (_recut.Count == 0)
		{
			return;
		}

		Mesh near = null, coarse = null;
		foreach (Tile tile in _tiles)
		{
			near = tile.fine.level.source;
			coarse = tile.coarse.level.source;
			break;
		}
		if (!near || !coarse)
		{
			_recut.Clear();
			return;
		}

		using (Mesh.MeshDataArray fineData = Mesh.AcquireReadOnlyMeshData(near))
		using (Mesh.MeshDataArray roughData = Mesh.AcquireReadOnlyMeshData(coarse))
		{
			NativeArray<Vertex> fineVertices = fineData[0].GetVertexData<Vertex>();
			NativeArray<Vertex> roughVertices = roughData[0].GetVertexData<Vertex>();
			foreach (Tile tile in _tiles)
			{
				foreach (Part part in new[] { tile.fine, tile.coarse })
				{
					if (!_recut.Contains(part))
					{
						continue;
					}
					Mesh old = part.mesh;
					bool any = part.cuts.Length > 0;
					part.mesh = BuildMesh(part, part.level.source == near ? fineVertices : roughVertices, _skirtDrop, old.name, any ? part.keep : null);
					if (tile.filter.sharedMesh == old)
					{
						tile.filter.sharedMesh = part.mesh;
					}
					Object.Destroy(old);
					part.applied.Clear();
					part.applied.AddRange(part.pending);
				}
			}
		}

		_recut.Clear();
	}

	public void Dispose()
	{
		Camera.onPreCull -= OnPreCull;
		foreach (Tile tile in _tiles)
		{
			DestroyObject(tile.fine?.mesh);
			DestroyObject(tile.coarse?.mesh);
		}
		DestroyObject(_group);
	}

	// ---- building

	private static Level ReadLevel(Mesh mesh, Vector3[] vertices, int[] triangles)
	{
		Level level = new Level { source = mesh, vertices = vertices, triangles = triangles, layout = mesh.GetVertexAttributes() };
		level.localMap = new int[level.vertices.Length];
		System.Array.Fill(level.localMap, -1);
		return level;
	}

	/// Sort a level's triangles into the tiles by their centres, mark the edges on the tiles' borders for skirts, and
	/// (from the fine level) give each tile its cone of directions
	private void Split(Level level, bool coarse)
	{
		Vector3[] vertices = level.vertices;
		int[] triangles = level.triangles;
		int count = _tiles.Length;
		int triangleCount = triangles.Length / 3;
		int[] sizes = new int[count];
		// The vertices used by more than one tile: the borders run along them (the level's map, all -1, lends its
		// room for each vertex's first tile, and is put back after)
		int[] firstTile = level.localMap;
		bool[] border = new bool[vertices.Length];
		for (int t = 0; t < triangleCount; t++)
		{
			int k = TileOfTriangle(vertices, triangles, t);
			sizes[k]++;
			for (int s = 0; s < 3; s++)
			{
				int v = triangles[t * 3 + s];
				if (firstTile[v] < 0)
				{
					firstTile[v] = k;
				}
				else if (firstTile[v] != k)
				{
					border[v] = true;
				}
			}
		}
		System.Array.Fill(firstTile, -1);

		Part[] parts = new Part[count];
		List<int>[] skirts = new List<int>[count];
		for (int k = 0; k < count; k++)
		{
			parts[k] = new Part { level = level, triangles = new int[sizes[k]] };
			skirts[k] = new List<int>();
			sizes[k] = 0;
		}
		for (int t = 0; t < triangleCount; t++)
		{
			int k = TileOfTriangle(vertices, triangles, t);
			int i = sizes[k]++;
			parts[k].triangles[i] = t;
			for (int s = 0; s < 3; s++)
			{
				// An edge with both ends on a border may be the tile's edge (inside a tile, a skirt under it is hidden)
				if (border[triangles[t * 3 + s]] && border[triangles[t * 3 + (s + 1) % 3]])
				{
					skirts[k].Add(i * 3 + s);
				}
			}
		}

		for (int k = 0; k < count; k++)
		{
			parts[k].skirts = skirts[k].ToArray();
			Tile tile = _tiles[k];
			if (coarse)
			{
				tile.coarse = parts[k];
				continue;
			}

			tile.fine = parts[k];
			Vector3 sum = Vector3.zero;
			foreach (int t in parts[k].triangles)
			{
				sum += vertices[triangles[t * 3]].normalized;
			}
			Vector3 centre = sum.sqrMagnitude > 0 ? sum.normalized : Vector3.up;
			float nearest = 1;
			foreach (int t in parts[k].triangles)
			{
				for (int s = 0; s < 3; s++)
				{
					nearest = Mathf.Min(nearest, Vector3.Dot(vertices[triangles[t * 3 + s]].normalized, centre));
				}
			}
			tile.centre = centre;
			// (a little wider than the fine triangles reach, for the coarse ones, which are bigger)
			tile.reach = Mathf.Acos(Mathf.Clamp(nearest, -1, 1)) * 1.1f;
		}
	}

	private static Vertex[] _vertexBuffer = new Vertex[1024];
	private static int[] _indexBuffer = new int[4096];
	private static readonly List<int> Used = new();

	/// A part's mesh: its kept triangles (all, if keep is null) renumbered, plus a skirt hanging under each border
	/// edge. Uploaded and let go of on the CPU side: nothing reads it back
	private static Mesh BuildMesh(Part part, NativeArray<Vertex> source, float drop, string meshName, bool[] keep = null)
	{
		Level level = part.level;
		int[] triangles = level.triangles;
		int[] map = level.localMap;
		Used.Clear();
		int indexCount = 0;
		int needed = part.triangles.Length * 3 + part.skirts.Length * 6;
		if (_indexBuffer.Length < needed)
		{
			_indexBuffer = new int[needed];
		}

		for (int i = 0; i < part.triangles.Length; i++)
		{
			if (keep != null && !keep[i])
			{
				continue;
			}
			int t = part.triangles[i] * 3;
			for (int s = 0; s < 3; s++)
			{
				_indexBuffer[indexCount++] = Local(triangles[t + s], map);
			}
		}

		int surfaceVertices = Used.Count;
		if (_vertexBuffer.Length < surfaceVertices + part.skirts.Length * 2)
		{
			_vertexBuffer = new Vertex[surfaceVertices + part.skirts.Length * 2];
		}
		int vertexCount = 0;
		foreach (int global in Used)
		{
			_vertexBuffer[vertexCount++] = source[global];
		}

		// Skirts: two vertices under the edge's ends, and two triangles facing out of the tile
		foreach (int skirt in part.skirts)
		{
			int i = skirt / 3, s = skirt % 3;
			if (keep != null && !keep[i])
			{
				continue;
			}
			int t = part.triangles[i] * 3;
			int a = map[triangles[t + s]], b = map[triangles[t + (s + 1) % 3]];
			int a2 = vertexCount, b2 = vertexCount + 1;
			_vertexBuffer[vertexCount] = Lowered(_vertexBuffer[a], drop);
			_vertexBuffer[vertexCount + 1] = Lowered(_vertexBuffer[b], drop);
			vertexCount += 2;
			_indexBuffer[indexCount++] = b;
			_indexBuffer[indexCount++] = a;
			_indexBuffer[indexCount++] = a2;
			_indexBuffer[indexCount++] = b;
			_indexBuffer[indexCount++] = a2;
			_indexBuffer[indexCount++] = b2;
		}

		foreach (int global in Used)
		{
			map[global] = -1;
		}

		Mesh mesh = new Mesh { name = meshName, hideFlags = HideFlags.DontSave };
		mesh.SetVertexBufferParams(vertexCount, level.layout);
		mesh.SetVertexBufferData(_vertexBuffer, 0, 0, vertexCount);
		IndexFormat format = vertexCount < 65535 ? IndexFormat.UInt16 : IndexFormat.UInt32;
		mesh.indexFormat = format;
		mesh.SetIndices(_indexBuffer, 0, indexCount, MeshTopology.Triangles, 0, false);
		// (set by hand: computed from a vertex buffer set this way they came out empty, and every tile was culled as a
		// point at the planet's centre)
		Vector3 min = vertexCount > 0 ? _vertexBuffer[0].position : Vector3.zero, max = min;
		for (int i = 1; i < vertexCount; i++)
		{
			min = Vector3.Min(min, _vertexBuffer[i].position);
			max = Vector3.Max(max, _vertexBuffer[i].position);
		}
		mesh.bounds = new Bounds((min + max) * 0.5f, max - min);
		mesh.UploadMeshData(true);
		return mesh;
	}

	private static int Local(int global, int[] map)
	{
		if (map[global] < 0)
		{
			map[global] = Used.Count;
			Used.Add(global);
		}

		return map[global];
	}

	private static Vertex Lowered(Vertex vertex, float drop)
	{
		float length = vertex.position.magnitude;
		if (length > 0)
		{
			vertex.position *= Mathf.Max(0, 1 - drop / length);
		}

		return vertex;
	}

	private static bool Interleaved(Mesh mesh)
	{
		if (mesh.vertexBufferCount != 1 || mesh.GetVertexBufferStride(0) != 56)
		{
			return false;
		}

		VertexAttributeDescriptor[] attributes = mesh.GetVertexAttributes();
		return attributes.Length == 4 &&
		       Is(attributes[0], VertexAttribute.Position, 3) && Is(attributes[1], VertexAttribute.Normal, 3) &&
		       Is(attributes[2], VertexAttribute.Tangent, 4) && Is(attributes[3], VertexAttribute.TexCoord0, 4);
	}

	private static bool Is(VertexAttributeDescriptor attribute, VertexAttribute kind, int dimension)
	{
		return attribute.attribute == kind && attribute.format == VertexAttributeFormat.Float32 && attribute.dimension == dimension && attribute.stream == 0;
	}

	private static int TileOfTriangle(Vector3[] vertices, int[] triangles, int t)
	{
		return CellOf(vertices[triangles[t * 3]] + vertices[triangles[t * 3 + 1]] + vertices[triangles[t * 3 + 2]]);
	}

	/// The tile a direction falls in: the cube face its largest axis points to, then a Grid by Grid cell on that face
	private static int CellOf(Vector3 direction)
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

		int i = Mathf.Clamp((int)((u + 1) * 0.5f * Grid), 0, Grid - 1);
		int j = Mathf.Clamp((int)((v + 1) * 0.5f * Grid), 0, Grid - 1);
		return (face * Grid + j) * Grid + i;
	}

	/// Whether a hole's cone of directions (its rectangle's furthest corner from its centre) meets a tile's
	private static bool Touches(Vector3 centre, float reach, TerrainHoles.Hole hole)
	{
		float x = Mathf.Max(Mathf.Abs(hole.x.x), Mathf.Abs(hole.x.y));
		float y = Mathf.Max(Mathf.Abs(hole.y.x), Mathf.Abs(hole.y.y));
		float holeReach = Mathf.Atan(Mathf.Sqrt(x * x + y * y));
		float apart = Mathf.Acos(Mathf.Clamp(Vector3.Dot(centre, hole.centre.normalized), -1, 1));
		return apart <= reach + holeReach + 0.01f;
	}

	/// TerrainHoles.Hole.Contains in floats, for a triangle's (unnormalised) centre, as the generator's cut has it
	private static bool InHole(float x, float y, float z, TerrainHoles.Hole[] holes)
	{
		foreach (TerrainHoles.Hole hole in holes)
		{
			float along = x * hole.centre.x + y * hole.centre.y + z * hole.centre.z;
			if (along <= 0)
			{
				continue;
			}
			float u = (x * hole.east.x + y * hole.east.y + z * hole.east.z) / along;
			float v = (x * hole.north.x + y * hole.north.y + z * hole.north.z) / along;
			if (u >= hole.x.x && u <= hole.x.y && v >= hole.y.x && v <= hole.y.y)
			{
				return true;
			}
		}

		return false;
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

	private static void DestroyObject(Object thing)
	{
		if (!thing)
		{
			return;
		}
		if (Application.isPlaying)
		{
			Object.Destroy(thing);
		}
		else
		{
			Object.DestroyImmediate(thing);
		}
	}
}
