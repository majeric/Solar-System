using System.Collections.Generic;
using UnityEngine;

namespace FairWeather
{
	/// Fair Weather's ground, built when the scene loads from the generator's grids (height and colour, a few MB)
	/// rather than stored as meshes (hundreds of MB). One object per ring chunk, each with four levels of detail and a
	/// collider. The generator calls Rebuild for just the chunks it changed.
	[ExecuteAlways]
	public class FairWeatherTerrain : MonoBehaviour
	{
		/// The chart this builds in: Fair Weather's ring (see GroundSpace). Set it before the object is
		/// enabled to build into another ground.
		public GroundSpace Space { get; set; } = GroundSpace.Ring;

		private static readonly int FlatHighAId = Shader.PropertyToID("_FlatHighA");
		private static readonly int FlatHighBId = Shader.PropertyToID("_FlatHighB");
		private static readonly int FlatLowAId = Shader.PropertyToID("_FlatLowA");
		private static readonly int FlatLowBId = Shader.PropertyToID("_FlatLowB");
		private static readonly int ShoreHighId = Shader.PropertyToID("_ShoreHigh");
		private static readonly int ShoreLowId = Shader.PropertyToID("_ShoreLow");
		private static readonly int SteepHighId = Shader.PropertyToID("_SteepHigh");
		private static readonly int SteepLowId = Shader.PropertyToID("_SteepLow");

		/// The body whose layout's edits this ground takes
		private const string RingBody = "Fair Weather";

		public TextAsset heightGrid;
		public TextAsset colourGrid;
		[Tooltip("What the painted ground is, for the shader: path weight, crop weight, crop index")]
		public TextAsset groundGrid;
		public Material material;
		[Tooltip("The planet whose terrain colours Fair Weather shares (Humble Abode's): one visual language")]
		public EarthShading palette;
		[Tooltip("Grid step per level of detail, in grid cells (a cell is about 2 m)")]
		public int[] lodStrides = { 1, 2, 4, 8 };
		[Tooltip("Screen height below which each level of detail hands over to the next")]
		public float[] lodHeights = { 0.5f, 0.2f, 0.07f, 0f };
		[Tooltip("Which level of detail the collider uses")]
		public int colliderLod = 1;
		[Tooltip("Depth of the skirts along each chunk's ends, hiding cracks between different levels of detail")]
		public float skirtDepth = 3;

		private RingGrid _height, _colour, _ground;
		private GameObject[] _chunks;
		private readonly List<Mesh> _meshes = new();
		private Material _material;

		/// The material with the shared palette applied (a copy, so the asset isn't changed)
		private Material Material
		{
			get
			{
				if (_material || !material)
				{
					return _material ? _material : material;
				}
				_material = new Material(material) { name = material.name + " (palette)", hideFlags = HideFlags.DontSave };
				if (palette)
				{
					EarthShading.EarthColours c = palette.customizedCols;
					_material.SetColor(ShoreLowId, c.shoreColLow);
					_material.SetColor(ShoreHighId, c.shoreColHigh);
					_material.SetColor(FlatLowAId, c.flatColLowA);
					_material.SetColor(FlatHighAId, c.flatColHighA);
					_material.SetColor(FlatLowBId, c.flatColLowB);
					_material.SetColor(FlatHighBId, c.flatColHighB);
					_material.SetColor(SteepLowId, c.steepLow);
					_material.SetColor(SteepHighId, c.steepHigh);
				}

				return _material;
			}
		}

		private void OnEnable()
		{
			Load();
			for (int c = 0; c < Space.Chunks; c++)
			{
				Build(c);
			}
		}

		private void OnDisable()
		{
			for (int c = 0; c < Space.Chunks; c++)
			{
				if (_chunks[c])
				{
					DestroyImmediate(_chunks[c]);
				}
				_chunks[c] = null;
			}

			// Generated meshes aren't saved with anything, so they must be freed by hand
			foreach (Mesh mesh in _meshes)
			{
				if (mesh)
				{
					DestroyImmediate(mesh);
				}
			}

			_meshes.Clear();
			if (_material)
			{
				DestroyImmediate(_material);
			}
			_material = null;
		}

		private void Load()
		{
			_chunks ??= new GameObject[Space.Chunks];
			_height = heightGrid ? RingGrid.Load(Space, heightGrid.bytes) : null;
			if (_height != null && Space is RingStrip ring)
			{
				Layout.StripHost.EditGround(_height, ring, RingBody);
			}
			_colour = colourGrid ? RingGrid.Load(Space, colourGrid.bytes) : null;
			_ground = groundGrid ? RingGrid.Load(Space, groundGrid.bytes) : null;
		}

		/// Reload the grids and rebuild some chunks (null: all)
		public void Rebuild(IEnumerable<int> chunks = null)
		{
			Load();
			if (chunks == null)
			{
				OnDisable();
				for (int c = 0; c < Space.Chunks; c++)
				{
					Build(c);
				}
				return;
			}

			foreach (int c in chunks)
			{
				if (_chunks[c])
				{
					foreach (MeshFilter filter in _chunks[c].GetComponentsInChildren<MeshFilter>())
					{
						_meshes.Remove(filter.sharedMesh);
						DestroyImmediate(filter.sharedMesh);
					}

					DestroyImmediate(_chunks[c]);
				}

				Build(c);
			}
		}

		/// Loads the grids if this hasn't been enabled yet: a neighbour reading the ground may wake first
		public void EnsureGrids()
		{
			if (_height == null || _colour == null)
			{
				Load();
			}
		}

		/// Height of the ground at a ring-space point (the generator's grid)
		public float Height(float s, float a) => _height?.Sample(s, a) ?? 0;

		/// The ground's colour at a ring-space point, from the nearest grid vertex (packed colours don't interpolate)
		public Color32 Colour(float s, float a)
		{
			if (_colour == null)
			{
				return new Color32(200, 200, 200, 0);
			}
			s = Space.Wrap(s);
			int chunk = Space.ChunkOf(s);
			int i = Mathf.Clamp(Mathf.RoundToInt((s - Space.ChunkStart(chunk)) / _colour.CellAlong), 0, RingGrid.CellsAlong);
			int j = Mathf.Clamp(Mathf.RoundToInt((a + Space.HalfWidth) / _colour.CellAcross), 0, RingGrid.CellsAcross);
			return RingGrid.UnpackColour(_colour.Get(chunk, i, j));
		}

		/// The terrain's material, with the shared palette (for things laid on the ground in its language)
		public Material GroundMaterial => Material;

		/// Screen height below which the full-detail levels hand over (for things that must sit on the finer ground)
		public float DetailHeight => lodHeights.Length > 1 ? lodHeights[1] : 0.2f;

		/// Shows or hides one ring chunk, its drawing and its collider together: the dual contouring world's ground stands
		/// in its place where that covers it whole (DualContour.DualContourWorld)
		public void Show(int chunk, bool shown)
		{
			if (_chunks != null && chunk >= 0 && chunk < _chunks.Length && _chunks[chunk])
			{
				_chunks[chunk].SetActive(shown);
			}
		}

		private void Build(int chunk)
		{
			if (_height == null || _colour == null)
			{
				return;
			}

			GameObject chunkObject = new GameObject($"Terrain_{chunk:00}") { hideFlags = HideFlags.DontSave | HideFlags.NotEditable, layer = gameObject.layer };
			chunkObject.transform.SetParent(transform, false);
			LOD[] lods = new LOD[lodStrides.Length];
			for (int lod = 0; lod < lodStrides.Length; lod++)
			{
				Mesh mesh = BuildMesh(chunk, lodStrides[lod], lod == colliderLod);
				GameObject lodObject = new GameObject($"LOD{lod}") { hideFlags = HideFlags.DontSave | HideFlags.NotEditable, layer = gameObject.layer };
				lodObject.transform.SetParent(chunkObject.transform, false);
				lodObject.AddComponent<MeshFilter>().sharedMesh = mesh;
				MeshRenderer meshRenderer = lodObject.AddComponent<MeshRenderer>();
				meshRenderer.sharedMaterial = Material;
				meshRenderer.shadowCastingMode = lod <= 1 ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
				lods[lod] = new LOD(lodHeights[Mathf.Min(lod, lodHeights.Length - 1)], new Renderer[] { meshRenderer });
				if (lod == colliderLod)
				{
					chunkObject.AddComponent<MeshCollider>().sharedMesh = mesh;
				}
			}

			LODGroup group = chunkObject.AddComponent<LODGroup>();
			group.SetLODs(lods);
			group.RecalculateBounds();
			_chunks[chunk] = chunkObject;
		}

		/// The ground's normal from the height grid itself (not per mesh), so neighbouring chunks shade seamlessly
		public Vector3 Normal(float s, float a)
		{
			const float d = 1.5f;
			Vector3 along = Space.ToLocal(s + d, a, _height.Sample(s + d, a)) - Space.ToLocal(s - d, a, _height.Sample(s - d, a));
			Vector3 across = Space.ToLocal(s, a + d, _height.Sample(s, a + d)) - Space.ToLocal(s, a - d, _height.Sample(s, a - d));
			Vector3 n = Vector3.Cross(along, across).normalized;
			return Vector3.Dot(n, Space.Up(s)) < 0 ? -n : n;
		}

		private Mesh BuildMesh(int chunk, int stride, bool forCollision)
		{
			int nAlong = RingGrid.CellsAlong / stride + 1;
			int nAcross = RingGrid.CellsAcross / stride + 1;
			bool skirts = skirtDepth > 0 && !forCollision;
			int count = nAlong * nAcross + (skirts ? 2 * nAcross : 0);
			Vector3[] vertices = new Vector3[count];
			Vector3[] normals = new Vector3[count];
			Color32[] colours = new Color32[count];
			Vector3[] ring = new Vector3[count];   // s, a, h: for the shader's natural colouring
			Vector3[] kind = new Vector3[count];   // path weight, crop weight, crop index
			for (int i = 0; i < nAlong; i++)
			{
				int gi = i * stride;
				float s = _height.S(chunk, gi);
				for (int j = 0; j < nAcross; j++)
				{
					int gj = j * stride;
					float a = _height.A(gj);
					vertices[i * nAcross + j] = Space.ToLocal(s, a, _height.Get(chunk, gi, gj));
					normals[i * nAcross + j] = Normal(s, a);
					colours[i * nAcross + j] = RingGrid.UnpackColour(_colour.Get(chunk, gi, gj));
					ring[i * nAcross + j] = new Vector3(s, a, _height.Get(chunk, gi, gj));
					if (_ground != null)
					{
						Color32 g = RingGrid.UnpackColour(_ground.Get(chunk, gi, gj));
						kind[i * nAcross + j] = new Vector3(g.r / 255f, g.g / 255f, g.b);
					}
				}
			}

			List<int> triangles = new List<int>((nAlong - 1) * (nAcross - 1) * 6 + (skirts ? 4 * 6 * nAcross : 0));
			// Faces towards the spin axis (Unity's faces are clockwise: axial then along winds towards the axis)
			for (int i = 0; i < nAlong - 1; i++)
			{
				for (int j = 0; j < nAcross - 1; j++)
				{
					int k00 = i * nAcross + j, k01 = k00 + 1, k10 = k00 + nAcross, k11 = k10 + 1;
					triangles.Add(k00); triangles.Add(k11); triangles.Add(k01);
					triangles.Add(k00); triangles.Add(k10); triangles.Add(k11);
				}
			}

			if (skirts)
			{
				int baseIndex = nAlong * nAcross;
				for (int e = 0; e < 2; e++)
				{
					int i = e == 0 ? 0 : nAlong - 1;
					Vector3 down = -Space.Up(_height.S(chunk, i * stride)) * skirtDepth;
					for (int j = 0; j < nAcross; j++)
					{
						vertices[baseIndex + e * nAcross + j] = vertices[i * nAcross + j] + down;
						normals[baseIndex + e * nAcross + j] = normals[i * nAcross + j];
						colours[baseIndex + e * nAcross + j] = colours[i * nAcross + j];
						ring[baseIndex + e * nAcross + j] = ring[i * nAcross + j];
						kind[baseIndex + e * nAcross + j] = kind[i * nAcross + j];
					}

					for (int j = 0; j < nAcross - 1; j++)
					{
						int top0 = i * nAcross + j, top1 = top0 + 1;
						int bot0 = baseIndex + e * nAcross + j, bot1 = bot0 + 1;
						// Both sides, so the skirt shows from either neighbour
						triangles.Add(top0); triangles.Add(top1); triangles.Add(bot1);
						triangles.Add(top0); triangles.Add(bot1); triangles.Add(bot0);
						triangles.Add(top1); triangles.Add(top0); triangles.Add(bot0);
						triangles.Add(top1); triangles.Add(bot0); triangles.Add(bot1);
					}
				}
			}

			Mesh mesh = new Mesh { name = $"Terrain_{chunk:00}_x{stride}", hideFlags = HideFlags.DontSave };
			mesh.indexFormat = count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
			mesh.vertices = vertices;
			mesh.colors32 = colours;
			mesh.normals = normals;
			mesh.SetUVs(0, ring);
			mesh.SetUVs(1, kind);
			mesh.SetTriangles(triangles, 0);
			mesh.RecalculateBounds();
			_meshes.Add(mesh);
			return mesh;
		}
	}
}
