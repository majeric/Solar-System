using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using FairWeather;
using GeometryNodes;
using HumbleAbode;
using UnityEngine;

namespace World
{
	/// How a countryside piece is drawn: how near its full mesh is used, and how far anything of it is drawn
	public enum CountrysideTier
	{
		/// Trees: full meshes near, a cone or blob far
		Tree,
		/// Shrubs and rocks: near only, a short way
		Shrub,
		/// Crop rows, terraces, ponds: the field's pattern, a box far
		Field,
		/// Walls, hedges, banks, gates
		Boundary,
		/// Farm buildings and industry: seen from far off
		Building,
		/// Crop plants and tufts along the rows, round the camera only
		Detail,
	}

	/// One drawable piece of the countryside: a kit piece's variant (a baked prototype, or a graph evaluated once), or
	/// a code-built one (a crop ridge, a pond, a bank). Its instances' matrices carry it from its own space into the
	/// planet's frame; Unit pieces stand 1 m high and are scaled to the height asked for.
	public sealed class CountrysidePiece
	{
		public struct Part
		{
			public Mesh Mesh;
			public int Submesh;
			public Material Material;
			public int Triangles;
		}

		public string Key;
		public int Id;
		public CountrysideTier Tier;
		public KitItem Kit;
		public Part[] Near = Array.Empty<Part>();
		public Part[] Far = Array.Empty<Part>();
		public bool Unit;
		/// A prototype's own height, its model matrix (the instance's scale is the height asked for over this)
		public float ProtoHeight = 1;
		public Matrix4x4 Model = Matrix4x4.identity;
		public volatile bool Pending;
		public string Error;
		public bool Conifer;

		public int NearTriangles
		{
			get
			{
				int n = 0;
				foreach (Part p in Near)
				{
					n += p.Triangles;
				}

				return n;
			}
		}

		/// The scale an instance asked to stand height high takes
		public float ScaleFor(float height) => Unit ? height : Kit != null && Kit.Source == KitSource.Prototype ? height / ProtoHeight : 1;
	}

	/// Resolves the kit's pieces into drawable pieces: prototypes at once (Fair Weather's library, with the wild's
	/// colours), graphs on workers a few at a time, code-built pieces from MeshBuf. Graph pieces that are plants are
	/// normalised to 1 m high when made, so a placer never needs to wait for a mesh to know its scale. Every piece gets
	/// a cheap far stand-in made from its bounds and colours.
	public sealed class CountrysideLibrary
	{
		/// Set by the editor: makes a graph by kit name where the kit has only builder code (the boundary graphs)
		public static Func<string, GeometryGraph> EditorGraphs;

		private const int Concurrent = 3;
		private static readonly int OcclusionId = Shader.PropertyToID("_Occlusion");
		private static readonly int ColorId = Shader.PropertyToID("_Color");
		private static readonly int UseVertexColourId = Shader.PropertyToID("_UseVertexColour");
		private static readonly int DappleOnId = Shader.PropertyToID("_DappleOn");
		private static readonly int GlossinessId = Shader.PropertyToID("_Glossiness");

		public readonly List<CountrysidePiece> Pieces = new();
		private readonly Dictionary<string, CountrysidePiece> _byKey = new();
		private readonly InstancePrototypes _prototypes;
		private readonly Material _plain, _leaf;
		private readonly Dictionary<(Material, string), Material> _protoMaterials = new();
		private readonly List<UnityEngine.Object> _owned = new();
		private readonly Queue<(CountrysidePiece piece, Dictionary<string, object> parameters)> _waiting = new();
		private readonly List<Made> _running = new();

		public int GraphsDone { get; private set; }
		public int GraphsFailed { get; private set; }
		public int GraphsWaiting => _waiting.Count + _running.Count;

		private sealed class Made
		{
			public CountrysidePiece Piece;
			public volatile bool Done;
			public List<MeshArrays> Near, Far;
			public Bounds Bounds;
			public Color Leaf, Mean;
		}

		public CountrysideLibrary(InstancePrototypes prototypes)
		{
			_prototypes = prototypes;
			Shader shader = Shader.Find("FairWeather/Instanced");
			_plain = new Material(shader) { name = "Countryside (vertex colour)", enableInstancing = true };
			_plain.SetFloat(UseVertexColourId, 1);
			_plain.SetFloat(OcclusionId, 0);
			_plain.SetFloat(GlossinessId, 0.1f);
			_leaf = new Material(_plain) { name = "Countryside (leaves)", enableInstancing = true };
			// The dapple's noise from a leaf material of the library, so plants share the wild's look
			if (prototypes)
			{
				foreach (InstancePrototypes.Prototype p in prototypes.prototypes)
				{
					foreach (InstancePrototypes.Part part in p.near)
					{
						if (part.material && part.material.HasProperty(DappleOnId) && part.material.GetFloat(DappleOnId) > 0.5f)
						{
							_leaf.CopyPropertiesFromMaterial(part.material);
							break;
						}
					}

					if (_leaf.GetFloat(DappleOnId) > 0.5f)
					{
						break;
					}
				}
			}

			_leaf.SetFloat(DappleOnId, 1);
			_leaf.SetFloat(UseVertexColourId, 1);
			_leaf.SetFloat(OcclusionId, 0);
			_leaf.SetColor(ColorId, Color.white);
			_owned.Add(_plain);
			_owned.Add(_leaf);
		}

		public CountrysidePiece Find(string key) => _byKey.TryGetValue(key, out CountrysidePiece p) ? p : null;

		/// A kit piece's variant, made (or started) the first time it's asked for; null if the kit has no such piece
		public CountrysidePiece Kit(string name, int variant, CountrysideTier tier, Dictionary<string, object> parameters = null)
		{
			KitItem kit = KitCatalogue.Find(name);
			if (kit == null)
			{
				return null;
			}

			int variants = Variants(kit);
			variant = ((variant % variants) + variants) % variants;
			string key = $"{name}#{variant}";
			if (_byKey.TryGetValue(key, out CountrysidePiece piece))
			{
				return piece;
			}

			piece = Add(key, tier);
			piece.Kit = kit;
			piece.Conifer = IsConifer(name);
			if (kit.Source == KitSource.Prototype || ProtoFor(kit) != null)
			{
				string proto = ProtoFor(kit) ?? Expand(kit.Path)[variant];
				int index = _prototypes ? _prototypes.IndexOf(proto) : -1;
				if (index < 0)
				{
					piece.Error = "no prototype " + proto;
					return piece;
				}

				InstancePrototypes.Prototype source = _prototypes.prototypes[index];
				if (ProtoFor(kit) != null)
				{
					// A shrub graph baked as a prototype: the prototype's variant
					string baked = proto.Substring(0, proto.Length - 1) + (variant + 1);
					int bakedIndex = _prototypes.IndexOf(baked);
					if (bakedIndex >= 0)
					{
						source = _prototypes.prototypes[bakedIndex];
					}
				}

				string family = WildPalette.Family(source.name);
				piece.Near = ProtoParts(source.near, family);
				piece.Far = ProtoParts(source.far, family);
				piece.ProtoHeight = Mathf.Max(0.01f, source.height);
				piece.Model = source.model;
				return piece;
			}

			if (kit.Source != KitSource.GraphAsset && kit.Source != KitSource.GraphBuilder)
			{
				piece.Error = "code-built piece: no graph";
				return piece;
			}

			piece.Unit = tier is CountrysideTier.Tree or CountrysideTier.Shrub or CountrysideTier.Detail;
			Dictionary<string, object> values = Parameters(kit, variant);
			if (parameters != null)
			{
				foreach (KeyValuePair<string, object> p in parameters)
				{
					values[p.Key] = p.Value;
				}
			}

			piece.Pending = true;
			_waiting.Enqueue((piece, values));
			return piece;
		}

		/// A code-built piece (made at once from its mesh)
		public CountrysidePiece Code(string name, CountrysideTier tier, Func<MeshBuf> build, bool leaves = false)
		{
			if (_byKey.TryGetValue(name, out CountrysidePiece piece))
			{
				return piece;
			}

			piece = Add(name, tier);
			MeshBuf buf = build();
			Mesh mesh = buf.ToMesh(name);
			_owned.Add(mesh);
			piece.Near = new[] { new CountrysidePiece.Part { Mesh = mesh, Material = leaves ? _leaf : _plain, Triangles = buf.TriangleCount } };
			piece.Far = piece.Near;
			return piece;
		}

		private CountrysidePiece Add(string key, CountrysideTier tier)
		{
			CountrysidePiece piece = new CountrysidePiece { Key = key, Tier = tier, Id = Pieces.Count };
			Pieces.Add(piece);
			_byKey[key] = piece;
			return piece;
		}

		/// How many variants a kit piece is drawn in: a prototype's listed models (three at most), two seeds of a plant
		/// graph, one of anything else
		public static int Variants(KitItem kit)
		{
			if (kit.Source == KitSource.Prototype)
			{
				return Mathf.Min(3, Expand(kit.Path).Count);
			}

			return kit.Category is KitCategory.Tree or KitCategory.Shrub or KitCategory.Crop or KitCategory.GroundCover ? 2 : 1;
		}

		/// "WildTree_Maple_{1,2}", "CommonTree_{1..5}@Blossom", "Rock_{1..7}, Rock_Moss_{1..7}" as names
		public static List<string> Expand(string pattern)
		{
			List<string> parts = new List<string>();
			int depth = 0, start = 0;
			for (int i = 0; i <= pattern.Length; i++)
			{
				if (i == pattern.Length || (pattern[i] == ',' && depth == 0))
				{
					parts.Add(pattern.Substring(start, i - start).Trim());
					start = i + 1;
				}
				else if (pattern[i] == '{')
				{
					depth++;
				}
				else if (pattern[i] == '}')
				{
					depth--;
				}
			}

			List<string> names = new List<string>();
			foreach (string part in parts)
			{
				int open = part.IndexOf('{'), close = part.IndexOf('}');
				if (open < 0 || close < open)
				{
					if (part.Length > 0)
					{
						names.Add(part);
					}

					continue;
				}

				string head = part.Substring(0, open), tail = part.Substring(close + 1), body = part.Substring(open + 1, close - open - 1);
				if (body.Contains(".."))
				{
					string[] ends = body.Split(new[] { ".." }, StringSplitOptions.None);
					for (int k = int.Parse(ends[0]); k <= int.Parse(ends[1]); k++)
					{
						names.Add(head + k + tail);
					}
				}
				else
				{
					foreach (string v in body.Split(','))
					{
						names.Add(head + v.Trim() + tail);
					}
				}
			}

			return names;
		}

		/// A shrub graph that was baked to the wild's prototypes (Bushes/Hazel.asset is WildBush_Hazel_1 and _2)
		private string ProtoFor(KitItem kit)
		{
			if (kit.Source != KitSource.GraphAsset || !kit.Path.Contains("/Bushes/") || !_prototypes)
			{
				return null;
			}

			string name = "WildBush_" + kit.Name.Replace(" ", "") + "_1";
			return _prototypes.IndexOf(name) >= 0 ? name : null;
		}

		private static bool IsConifer(string name) =>
			name.Contains("Pine") || name.Contains("Spruce") || name.Contains("Larch") || name.Contains("Cypress") || name.Contains("Krummholz") ||
			name.Contains("Conifer");

		/// What a kit graph is handed: a plot for the plot graphs, a straight run for the ones that follow a curve (along
		/// x, centred), the kit's size for those that take one, and a seed per variant
		private static Dictionary<string, object> Parameters(KitItem kit, int variant)
		{
			Dictionary<string, object> p = new Dictionary<string, object> { ["Seed"] = variant * 7 + 3 };
			string inputs = kit.Inputs;
			if (inputs.StartsWith("Region"))
			{
				p["Region"] = WorldGraphs.Plot(kit.Footprint.x, kit.Footprint.y);
			}

			if (inputs.StartsWith("Curve") || inputs.Contains(", Curve") || inputs.StartsWith("Curve,"))
			{
				float half = RunLength(kit) * 0.5f;
				CurveData curves = new CurveData();
				curves.AddSpline(new List<Vector3> { new Vector3(-half, 0, 0), new Vector3(half, 0, 0) }, false);
				p["Curve"] = new Geometry { Curves = curves };
			}

			if (inputs.Contains("Width, Depth") && kit.Category != KitCategory.Crop)
			{
				p["Width"] = kit.Footprint.x;
				p["Depth"] = kit.Footprint.y;
			}

			// The unit crop kits take their crop's colour
			switch (kit.Name)
			{
				case "Wheat":
					p["Colour"] = new Color(0.86f, 0.72f, 0.36f);
					break;
				case "Greens":
					p["Colour"] = new Color(0.32f, 0.56f, 0.22f);
					break;
				case "Lavender Rows":
					p["Colour"] = new Color(0.56f, 0.46f, 0.76f);
					break;
			}

			if (kit.Name == "Hedge Run")
			{
				p["Length"] = RunLength(kit);
			}

			return p;
		}

		/// How long one instance of a piece that runs along a line is (m)
		public static float RunLength(KitItem kit) => kit.Name switch
		{
			"Field Wall" => 6,
			"Hedge Run" => 6,
			"Hedgerow" => 12,
			"Vineyard Row" => 12,
			"Tea Row" => 8,
			_ => Mathf.Max(4, kit.Footprint.x),
		};

		private CountrysidePiece.Part[] ProtoParts(List<InstancePrototypes.Part> parts, string family)
		{
			List<CountrysidePiece.Part> list = new List<CountrysidePiece.Part>();
			foreach (InstancePrototypes.Part part in parts)
			{
				if (!part.mesh || !part.material)
				{
					continue;
				}

				if (!_protoMaterials.TryGetValue((part.material, family), out Material material))
				{
					material = new Material(part.material) { name = part.material.name + " (countryside)", enableInstancing = true };
					if (material.HasProperty(OcclusionId))
					{
						material.SetFloat(OcclusionId, 0);
					}

					bool vertexColoured = material.HasProperty(UseVertexColourId) && material.GetFloat(UseVertexColourId) > 0.5f;
					if (material.HasProperty(ColorId) && !vertexColoured)
					{
						material.SetColor(ColorId, WildPalette.Map(family, material.GetColor(ColorId)));
					}

					_protoMaterials[(part.material, family)] = material;
					_owned.Add(material);
				}

				int submesh = Mathf.Clamp(part.submesh, 0, part.mesh.subMeshCount - 1);
				list.Add(new CountrysidePiece.Part { Mesh = part.mesh, Submesh = submesh, Material = material, Triangles = (int)(part.mesh.GetIndexCount(submesh) / 3) });
			}

			return list.ToArray();
		}

		/// Starts waiting graphs and finishes made ones (main thread, every frame); a few at a time
		public void Pump()
		{
			for (int i = _running.Count - 1; i >= 0; i--)
			{
				Made made = _running[i];
				if (!made.Done)
				{
					continue;
				}

				_running.RemoveAt(i);
				Finish(made);
			}

			while (_running.Count < Concurrent && _waiting.Count > 0)
			{
				(CountrysidePiece piece, Dictionary<string, object> parameters) = _waiting.Dequeue();
				GeometryGraph graph = FindGraph(piece.Kit);
				if (!graph)
				{
					piece.Error = "no graph";
					piece.Pending = false;
					GraphsFailed++;
					continue;
				}

				Made made = new Made { Piece = piece };
				_running.Add(made);
				try
				{
					GraphJob.Start(graph, parameters, Matrix4x4.identity, null, true, job =>
					{
						GraphResult result = job.Result;
						if (result == null || !result.Ok)
						{
							piece.Error = job.Failure?.Message ?? (result == null ? "no result" : string.Join("; ", result.Errors));
							made.Done = true;
							return;
						}

						Task.Run(() =>
						{
							try
							{
								Split(made, result.Geometry);
							}
							catch (Exception e)
							{
								piece.Error = e.Message;
							}

							made.Done = true;
						});
					});
				}
				catch (Exception e)
				{
					piece.Error = e.Message;
					made.Done = true;
				}
			}
		}

		private static GeometryGraph FindGraph(KitItem kit)
		{
			GeometryGraph graph = null;
#if UNITY_EDITOR
			if (kit.Source == KitSource.GraphAsset)
			{
				graph = UnityEditor.AssetDatabase.LoadAssetAtPath<GeometryGraph>(kit.Path);
			}
#endif
			if (!graph && EditorGraphs != null)
			{
				try
				{
					graph = EditorGraphs(kit.Name);
				}
				catch (Exception e)
				{
					Debug.LogWarning($"Countryside: making {kit.Name} failed: {e.Message}");
				}
			}

			return graph;
		}

		/// On a worker: the graph's mesh split by material, its far level where it has one, normalised to 1 m high for
		/// a unit piece, with its bounds and colours for the far stand-in
		private static void Split(Made made, Geometry geometry)
		{
			Geometry realised = RealizeInstancesNode.Realize(geometry, 0);
			List<MeshArrays> near = MeshArrays.Split(realised.Mesh, 0);
			List<MeshArrays> far = MeshArrays.Split(realised.Mesh, 1);
			Bounds bounds = new Bounds();
			bool first = true;
			Color leaf = Color.black, mean = Color.black;
			int leaves = 0, all = 0;
			foreach (MeshArrays a in near)
			{
				for (int k = 0; k < a.Vertices.Count; k++)
				{
					if (first)
					{
						bounds = new Bounds(a.Vertices[k], Vector3.zero);
						first = false;
					}
					else
					{
						bounds.Encapsulate(a.Vertices[k]);
					}

					mean += a.Colours[k];
					all++;
					if (a.Material == 1)
					{
						leaf += a.Colours[k];
						leaves++;
					}
				}
			}

			if (made.Piece.Unit && bounds.max.y > 0.01f)
			{
				float s = 1 / bounds.max.y;
				foreach (List<MeshArrays> set in new[] { near, far })
				{
					foreach (MeshArrays a in set)
					{
						for (int k = 0; k < a.Vertices.Count; k++)
						{
							a.Vertices[k] *= s;
						}
					}
				}

				bounds = new Bounds(bounds.center * s, bounds.size * s);
			}

			made.Near = near;
			made.Far = far.Count > 0 && far.Count != near.Count ? far : null;
			made.Bounds = bounds;
			made.Mean = all > 0 ? mean / all : Color.grey;
			made.Leaf = leaves > 0 ? leaf / leaves : made.Mean;
		}

		/// Main thread: the made arrays into meshes, and the far stand-in
		private void Finish(Made made)
		{
			CountrysidePiece piece = made.Piece;
			piece.Pending = false;
			if (made.Near == null || made.Near.Count == 0)
			{
				piece.Error ??= "empty mesh";
				GraphsFailed++;
				return;
			}

			piece.Near = Parts(made.Near, piece.Key);
			if (made.Far != null)
			{
				piece.Far = Parts(made.Far, piece.Key + " far");
			}
			else
			{
				MeshBuf far = new MeshBuf();
				Bounds b = made.Bounds;
				if (piece.Tier == CountrysideTier.Tree)
				{
					StandInTree(far, b, made.Leaf, piece.Conifer);
				}
				else
				{
					far.Box(b.center, Vector3.right, Vector3.up, Vector3.forward, b.extents, made.Mean);
				}

				Mesh mesh = far.ToMesh(piece.Key + " stand-in");
				_owned.Add(mesh);
				piece.Far = new[] { new CountrysidePiece.Part { Mesh = mesh, Material = piece.Tier == CountrysideTier.Tree ? _leaf : _plain, Triangles = far.TriangleCount } };
			}

			GraphsDone++;
		}

		private CountrysidePiece.Part[] Parts(List<MeshArrays> arrays, string name)
		{
			List<CountrysidePiece.Part> parts = new List<CountrysidePiece.Part>();
			int n = 0;
			foreach (MeshArrays a in arrays)
			{
				Mesh mesh = a.ToMesh($"{name} {++n}");
				_owned.Add(mesh);
				parts.Add(new CountrysidePiece.Part { Mesh = mesh, Material = a.Material == 1 ? _leaf : _plain, Triangles = a.Triangles.Count / 3 });
			}

			return parts.ToArray();
		}

		/// A far tree: a trunk and a cone (conifers) or a faceted blob, inside the tree's bounds
		public static void StandInTree(MeshBuf m, Bounds b, Color leaf, bool conifer)
		{
			Color bark = new Color(0.36f, 0.26f, 0.18f, 0);
			float h = b.max.y, r = Mathf.Max(b.extents.x, b.extents.z);
			Vector3 c = new Vector3(b.center.x, 0, b.center.z);
			m.Box(c + Vector3.up * h * 0.15f, Vector3.right, Vector3.up, Vector3.forward, new Vector3(r * 0.08f, h * 0.15f, r * 0.08f), bark);
			leaf.a = 1;
			const int Sides = 6;
			if (conifer)
			{
				Vector3 apex = c + Vector3.up * h;
				for (int k = 0; k < Sides; k++)
				{
					float a0 = k * Mathf.PI * 2 / Sides, a1 = (k + 1) * Mathf.PI * 2 / Sides;
					Vector3 p0 = c + new Vector3(Mathf.Cos(a0) * r, h * 0.18f, Mathf.Sin(a0) * r);
					Vector3 p1 = c + new Vector3(Mathf.Cos(a1) * r, h * 0.18f, Mathf.Sin(a1) * r);
					m.Tri(p0, apex, p1, leaf, (p0 + p1) * 0.5f - c);
				}

				return;
			}

			// A blob: two rings and two poles
			float mid = h * 0.62f, half = h * 0.36f;
			for (int k = 0; k < Sides; k++)
			{
				float a0 = k * Mathf.PI * 2 / Sides, a1 = (k + 1) * Mathf.PI * 2 / Sides;
				Vector3 lo0 = c + new Vector3(Mathf.Cos(a0) * r, mid - half * 0.4f, Mathf.Sin(a0) * r);
				Vector3 lo1 = c + new Vector3(Mathf.Cos(a1) * r, mid - half * 0.4f, Mathf.Sin(a1) * r);
				Vector3 hi0 = c + new Vector3(Mathf.Cos(a0) * r * 0.8f, mid + half * 0.5f, Mathf.Sin(a0) * r * 0.8f);
				Vector3 hi1 = c + new Vector3(Mathf.Cos(a1) * r * 0.8f, mid + half * 0.5f, Mathf.Sin(a1) * r * 0.8f);
				Vector3 top = c + Vector3.up * h, bottom = c + Vector3.up * (mid - half), axis = c + Vector3.up * mid;
				m.Tri(lo0, hi0, hi1, leaf, lo0 + hi1 - 2 * axis);
				m.Tri(lo0, hi1, lo1, leaf, lo0 + hi1 - 2 * axis);
				m.Tri(hi0, top, hi1, leaf, top - axis);
				m.Tri(lo1, bottom, lo0, leaf, bottom - axis);
			}
		}

		public void Dispose()
		{
			foreach (UnityEngine.Object o in _owned)
			{
				if (o)
				{
					UnityEngine.Object.Destroy(o);
				}
			}

			_owned.Clear();
		}
	}
}
