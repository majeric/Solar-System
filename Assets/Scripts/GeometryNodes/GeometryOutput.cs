using System.Collections.Generic;
using UnityEngine;

namespace GeometryNodes
{
	/// A graph's geometry as Unity meshes in the project's code-built style: flat shaded (every face its own
	/// vertices), vertex-coloured from the "color" attribute, one Mesh per material index, plus instances for the
	/// renderer to place and box colliders. Build(parent) makes the GameObjects.
	/// Copies of one mesh drawn by GPU instancing: the mesh once, a transform per copy (in the renderer's space), the
	/// material slot, and the bounds of all of them (for culling the batch)
	[System.Serializable]
	public class InstancedBatch
	{
		public Mesh mesh;
		public int material;
		public List<Matrix4x4> matrices = new();
		public Bounds bounds;
		/// The placement these copies belong to ("Forest/Pine"), which its InstancedCopies holder finds them by
		public string placement;
		/// Levels of detail (the Level of Detail node): then mesh is the Near level's (null when Near has nothing in
		/// this material), middle and far the other levels', and each copy is drawn at the level for its distance
		public Mesh middle;
		public Mesh far;
		public LodDistances lod;

		public Mesh Level(int level) => level == 1 ? middle : level == 2 ? far : mesh;
	}

	public sealed class GeometryOutput
	{
		public struct MeshPart
		{
			public int Material;
			public Mesh Mesh;
			/// Its level of detail (0 near, 1 middle, 2 far) and the distances it switches at; Lod.Has is false for
			/// geometry without levels
			public int Level;
			public LodDistances Lod;
			/// The tile of a big mesh this part covers ("2, -1": TileSize squares in plan); null for a mesh kept whole
			public string Tile;
		}

		/// Names of the levels' objects under a LODGroup
		public static readonly string[] LevelNames = { "Near", "Middle", "Far" };

		/// The camera's vertical field of view LODGroups' screen heights are worked out for (Unity's default camera)
		public const float DefaultFieldOfView = 60;

		public struct Instance
		{
			public Matrix4x4 Transform;
			public Mesh Mesh;
			public GameObject Prefab;
			public int Material;
			/// Where the copy was placed and what it is ("Farmland/Barns/Barn"), the graph that makes it, and its
			/// number among that placement's copies (from 1; a copy of several materials has an entry per material)
			public string Placement;
			public GeometryGraph Source;
			public int Copy;
			/// A shape with levels of detail: Mesh is its Near level in this material (may be null), Middle and Far the
			/// others, Lod their distances
			public Mesh Middle;
			public Mesh Far;
			public LodDistances Lod;

			public bool HasMesh => Mesh != null || Middle != null || Far != null;

			/// Round every level of the copy, in the output's space
			public Bounds Bounds()
			{
				var any = false;
				var b = new Bounds(Transform.GetColumn(3), Vector3.zero);
				foreach (var m in new[] { Mesh, Middle, Far })
				{
					if (m == null)
					{
						continue;
					}

					var mb = TransformBounds(Transform, m.bounds);
					if (!any)
					{
						b = mb;
					}
					else
					{
						b.Encapsulate(mb);
					}

					any = true;
				}

				return b;
			}
		}

		public readonly List<MeshPart> Meshes = new();
		public readonly List<Instance> Instances = new();
		public readonly List<IColliderData> Colliders = new();
		public readonly List<PointLightData> Lights = new();
		/// Named points, built as empty objects
		public readonly List<AnchorData> Anchors = new();
		/// Meshes marked by Named Object: each built as its own object with that name
		public readonly List<(string Name, List<MeshPart> Meshes, GeometryGraph Source)> Objects = new();
		/// The faces each node group made (Geometry.PartNames), outside named objects: each built as its own holder
		/// named by the group's path ("Iris door/Iris blades"), a child per material in it, so a part can be selected and
		/// moved as one. Faces no group made stay in Meshes.
		public readonly List<(string Name, List<MeshPart> Meshes)> Parts = new();
		public readonly List<Vector3> Points = new();
		public readonly List<Vector3[]> Curves = new();
		public readonly List<string> Errors = new();
		/// How many copies each placement has (by Instance.Placement)
		public readonly Dictionary<string, int> PlacementCopies = new();

		/// A placement with this many copies or fewer is built as objects ("Barn 1", "Barn 2"), findable and
		/// selectable; more stay GPU-instanced under one holder ("Pine (1,240 copies)") when the renderer instances
		public int ObjectCopies = DefaultObjectCopies;

		public const int DefaultObjectCopies = 64;

		/// Big meshes (a landscape's places, a kilometre across) are cut into tiles this size (metres, in plan, in the
		/// output's space) so each can be culled, shadowed and given levels apart (Majeric, 2026-10-01: one mesh per
		/// material for a whole landscape can't be). Only a mesh wider than SplitBeyond tiles is cut, so buildings,
		/// ships and props stay whole. GPU-instanced batches of a placement that wide are cut the same way, so each
		/// tile's copies are culled by their own bounds. 0: never cut.
		public float TileSize = DefaultTileSize;

		public const float DefaultTileSize = 125;
		public const float SplitBeyond = 1.5f;
		public double Milliseconds;
		public int Vertices;
		public int Triangles;

		/// middleLevel false: the middle level's faces make no mesh, for the game's tiles, which never draw that level
		/// (LayoutTiles); the levels' distances stay as the graph gave them
		public static GeometryOutput From(GraphResult result, bool realiseInstances = true, float tileSize = DefaultTileSize, bool middleLevel = true)
		{
			skipMiddle = !middleLevel;
			try
			{
				return Make(result, realiseInstances, tileSize);
			}
			finally
			{
				skipMiddle = false;
			}
		}

		/// Whether the output being made leaves the middle level out (From's middleLevel)
		[System.ThreadStatic] private static bool skipMiddle;

		private static GeometryOutput Make(GraphResult result, bool realiseInstances, float tileSize)
		{
			var o = new GeometryOutput { Milliseconds = result.Milliseconds, TileSize = tileSize };
			foreach (var e in result.Errors)
			{
				o.Errors.Add(e.ToString());
			}

			result.Geometry.CollectLights(o.Lights, Matrix4x4.identity);
			var g =realiseInstances ? RealizeInstancesNode.Realize(result.Geometry, 0) : result.Geometry;
			if (g.Mesh != null && g.Mesh.FaceCount > 0)
			{
				void Count(List<MeshPart> parts)
				{
					foreach (var part in parts)
					{
						// The full-detail size: a far level doesn't add to it
						if (part.Level != 0)
						{
							continue;
						}

						o.Vertices += part.Mesh.vertexCount;
						o.Triangles += part.Mesh.triangles.Length / 3;
					}
				}

				var keys = g.Mesh.FaceAttrs.Get(Geometry.ObjectAttribute)?.Ints();
				if (keys == null || g.ObjectNames == null)
				{
					o.AddLoose(g.Mesh, null, g, tileSize);
					Count(o.Meshes);
					foreach (var part in o.Parts)
					{
						Count(part.Meshes);
					}
				}
				else
				{
					// Named objects' faces come out as their own objects; the rest as usual
					var rest = new bool[keys.Length];
					for (var f = 0; f < keys.Length; f++)
					{
						rest[f] = keys[f] == 0 || !g.ObjectNames.ContainsKey(keys[f]);
					}

					if (System.Array.IndexOf(rest, true) >= 0)
					{
						o.AddLoose(g.Mesh, rest, g, tileSize);
					}

					Count(o.Meshes);
					foreach (var part in o.Parts)
					{
						Count(part.Meshes);
					}

					foreach (var kv in g.ObjectNames)
					{
						var mine = new bool[keys.Length];
						for (var f = 0; f < keys.Length; f++)
						{
							mine[f] = keys[f] == kv.Key;
						}

						if (System.Array.IndexOf(mine, true) < 0)
						{
							continue;
						}

						var parts = ToTiledMeshes(g.Mesh.KeepFaces(mine), g.LodSets, tileSize);
						GeometryGraph source = null;
						g.ObjectSources?.TryGetValue(kv.Key, out source);
						o.Objects.Add((kv.Value, parts, source));
						Count(parts);
					}
				}
			}

			o.Anchors.AddRange(g.Anchors);

			var meshCache = new Dictionary<InstanceRef, (Geometry Realised, List<MeshPart> Parts, List<(LodDistances Lod, int Material, Mesh[] Meshes)> Levelled, InstanceData Nested)>();
			// Copies inside copies keep their own placement (a farm placed three times: its barns are "Barn" copies, not
			// realised into each farm), placed by the outer transform times their own
			void Emit(InstanceData instances, Matrix4x4 outer, int depth)
			{
				for (var i = 0; i < instances.Count; i++)
				{
					var r = instances.Refs[instances.RefIndex[i]];
					var m = outer * instances.Transforms[i];
					if (r.Prefab == null && r.Mesh == null && r.Geometry == null)
					{
						continue;
					}

					// Copies are counted by placement: copies of one shape placed by one node in one place
					var placement = !string.IsNullOrEmpty(r.Name) ? r.Name : r.Prefab != null ? r.Prefab.name : r.Mesh != null && !string.IsNullOrEmpty(r.Mesh.name) ? r.Mesh.name : "Copy";
					o.PlacementCopies.TryGetValue(placement, out var copy);
					o.PlacementCopies[placement] = ++copy;
					var made = new Instance { Transform = m, Placement = placement, Source = r.Source, Copy = copy };
					if (r.Prefab != null)
					{
						made.Prefab = r.Prefab;
						o.Instances.Add(made);
					}
					else if (r.Mesh != null)
					{
						made.Mesh = r.Mesh;
						o.Instances.Add(made);
					}
					else
					{
						// Realised once per shape, however many copies
						if (!meshCache.TryGetValue(r, out var shape))
						{
							var realised = RealizeInstancesNode.Realize(WithoutNested(r.Geometry, out var nested, depth), 1);
							var parts = ToLevelMeshes(realised.Mesh, realised.LodSets);
							meshCache[r] = shape = (realised, parts, ByMaterial(parts), nested);
						}

						foreach (var p in shape.Parts)
						{
							if (p.Lod.Has)
							{
								continue;
							}

							made.Mesh = p.Mesh;
							made.Material = p.Material;
							o.Instances.Add(made);
						}

						// A shape with levels: an entry per material holding every level's mesh in it
						foreach (var (lod, material, meshes) in shape.Levelled)
						{
							var levelled = made;
							levelled.Mesh = meshes[0];
							levelled.Middle = meshes[1];
							levelled.Far = meshes[2];
							levelled.Material = material;
							levelled.Lod = lod;
							o.Instances.Add(levelled);
						}

						foreach (var collider in shape.Realised.Colliders)
						{
							o.Colliders.Add(collider.Transformed(m));
						}

						if (shape.Nested != null)
						{
							Emit(shape.Nested, m, depth + 1);
						}
					}
				}
			}

			if (g.Instances != null)
			{
				Emit(g.Instances, Matrix4x4.identity, 0);
			}

			o.Colliders.AddRange(g.Colliders);
			if (g.Points != null)
			{
				o.Points.AddRange(g.Points.Positions);
			}

			if (g.Curves != null)
			{
				for (var s = 0; s < g.Curves.SplineCount; s++)
				{
					var n = g.Curves.SplineSize[s] + (g.Curves.Cyclic[s] ? 1 : 0);
					var pts = new Vector3[n];
					for (var i = 0; i < n; i++)
					{
						pts[i] = g.Curves.Point(s, i % g.Curves.SplineSize[s]);
					}

					o.Curves.Add(pts);
				}
			}

			return o;
		}

		/// The mesh's faces outside named objects (keep; null: all of them) into Meshes, those a node group made into
		/// Parts, a part each in the order they first appear
		private void AddLoose(MeshData m, bool[] keep, Geometry g, float tileSize)
		{
			var tags = m.FaceAttrs.Get(Geometry.PartAttribute)?.Ints();
			if (tags == null || g.PartNames == null || g.PartNames.Count == 0)
			{
				Meshes.AddRange(ToTiledMeshes(keep != null ? m.KeepFaces(keep) : m, g.LodSets, tileSize));
				return;
			}

			var loose = new bool[m.FaceCount];
			var masks = new Dictionary<int, bool[]>();
			var order = new List<int>();
			for (var f = 0; f < m.FaceCount; f++)
			{
				if (keep != null && !keep[f])
				{
					continue;
				}

				var k = f < tags.Length ? tags[f] : 0;
				if (k == 0 || !g.PartNames.ContainsKey(k))
				{
					loose[f] = true;
					continue;
				}

				if (!masks.TryGetValue(k, out var mask))
				{
					masks[k] = mask = new bool[m.FaceCount];
					order.Add(k);
				}

				mask[f] = true;
			}

			if (System.Array.IndexOf(loose, true) >= 0)
			{
				Meshes.AddRange(ToTiledMeshes(m.KeepFaces(loose), g.LodSets, tileSize));
			}

			foreach (var k in order)
			{
				Parts.Add((g.PartNames[k], ToTiledMeshes(m.KeepFaces(masks[k]), g.LodSets, tileSize)));
			}
		}

		/// The deepest copies inside copies kept as copies; deeper ones are realised into their shape
		public const int MaxNesting = 8;

		/// A shape (an instance's geometry) without the copies it holds that stay copies, which come out in nested. Copies
		/// that an instance colour would paint (Realize paints a colourless shape with its copy's colour; copies don't
		/// carry colours) are left in the shape to be realised, as are all of them past MaxNesting.
		public static Geometry WithoutNested(Geometry shape, out InstanceData nested, int depth = 0)
		{
			nested = null;
			var data = shape.Instances;
			if (data == null || data.Count == 0 || depth >= MaxNesting)
			{
				return shape;
			}

			var colours = data.Attrs.Get("color") != null;
			var keep = new List<int>();
			var realise = new List<int>();
			for (var i = 0; i < data.Count; i++)
			{
				var r = data.Refs[data.RefIndex[i]];
				var painted = colours && r.Prefab == null && (r.Mesh != null || r.Geometry?.Mesh == null
					|| !r.Geometry.Mesh.FaceAttrs.Has("color") && !r.Geometry.Mesh.PointAttrs.Has("color") && !r.Geometry.Mesh.CornerAttrs.Has("color"));
				(painted ? realise : keep).Add(i);
			}

			if (keep.Count == 0)
			{
				return shape;
			}

			InstanceData Subset(List<int> indices)
			{
				var d = new InstanceData();
				foreach (var i in indices)
				{
					d.Add(d.AddRef(data.Refs[data.RefIndex[i]]), data.Transforms[i]);
				}

				d.Attrs.CopyFrom(data.Attrs, indices);
				return d;
			}

			nested = Subset(keep);
			var own = new Geometry
			{
				Mesh = shape.Mesh, Points = shape.Points, Curves = shape.Curves, Instances = realise.Count > 0 ? Subset(realise) : null,
				ObjectNames = shape.ObjectNames, ObjectSources = shape.ObjectSources, LodSets = shape.LodSets, PartNames = shape.PartNames,
			};
			own.Colliders.AddRange(shape.Colliders);
			own.Lights.AddRange(shape.Lights);
			own.Anchors.AddRange(shape.Anchors);
			return own;
		}

		/// The mesh instances grouped by mesh and material slot, one batch each, for GPU instancing (prefab instances
		/// aren't in them: they stay objects)
		public List<InstancedBatch> InstancedBatches()
		{
			var batches = new Dictionary<(string, Mesh, Mesh, Mesh, int), InstancedBatch>();
			var order = new List<InstancedBatch>();
			var boxes = new Dictionary<InstancedBatch, List<Bounds>>();
			foreach (var inst in Instances)
			{
				if (!inst.HasMesh || AsObjects(inst))
				{
					continue;
				}

				var key = (inst.Placement, inst.Mesh, inst.Middle, inst.Far, inst.Material);
				if (!batches.TryGetValue(key, out var batch))
				{
					batches[key] = batch = new InstancedBatch { mesh = inst.Mesh, middle = inst.Middle, far = inst.Far, lod = inst.Lod, material = inst.Material, placement = inst.Placement };
					order.Add(batch);
				}

				var b = inst.Bounds();
				if (batch.matrices.Count == 0)
				{
					batch.bounds = b;
				}
				else
				{
					batch.bounds.Encapsulate(b);
				}

				batch.matrices.Add(inst.Transform);
				if (!boxes.TryGetValue(batch, out var list))
				{
					boxes[batch] = list = new List<Bounds>();
				}

				list.Add(b);
			}

			if (TileSize <= 0)
			{
				return order;
			}

			// A placement spread wider than the tiles: a batch per tile, each culled by its own bounds
			var split = new List<InstancedBatch>(order.Count);
			foreach (var batch in order)
			{
				if (!Wide(batch.bounds, TileSize))
				{
					split.Add(batch);
					continue;
				}

				var tiles = new SortedDictionary<(int, int), InstancedBatch>();
				var list = boxes[batch];
				for (var i = 0; i < batch.matrices.Count; i++)
				{
					var m = batch.matrices[i];
					var key = TileOf(m.GetColumn(3), TileSize);
					if (!tiles.TryGetValue(key, out var tile))
					{
						tiles[key] = tile = new InstancedBatch { mesh = batch.mesh, middle = batch.middle, far = batch.far, lod = batch.lod, material = batch.material, placement = batch.placement, bounds = list[i] };
					}

					tile.bounds.Encapsulate(list[i]);
					tile.matrices.Add(m);
				}

				split.AddRange(tiles.Values);
			}

			return split;
		}

		/// Whether a box is wider in plan than SplitBeyond tiles
		public static bool Wide(Bounds b, float tileSize) => tileSize > 0 && Mathf.Max(b.size.x, b.size.z) > tileSize * SplitBeyond;

		/// The tile a point stands in (x and z, in tiles from the output's origin)
		public static (int X, int Z) TileOf(Vector3 p, float tileSize) => (Mathf.FloorToInt(p.x / tileSize), Mathf.FloorToInt(p.z / tileSize));

		/// Like ToLevelMeshes, but a mesh wider than SplitBeyond tiles is cut into tiles first (each face goes to the
		/// tile its centre is in), the parts marked with their tile, in order of tile (x, then z)
		public static List<MeshPart> ToTiledMeshes(MeshData m, Dictionary<int, LodDistances> sets, float tileSize = DefaultTileSize)
		{
			if (m == null || m.FaceCount == 0 || tileSize <= 0)
			{
				return ToLevelMeshes(m, sets);
			}

			var min = new Vector2(float.MaxValue, float.MaxValue);
			var max = new Vector2(float.MinValue, float.MinValue);
			foreach (var p in m.Positions)
			{
				min = Vector2.Min(min, new Vector2(p.x, p.z));
				max = Vector2.Max(max, new Vector2(p.x, p.z));
			}

			if (Mathf.Max(max.x - min.x, max.y - min.y) <= tileSize * SplitBeyond)
			{
				return ToLevelMeshes(m, sets);
			}

			var tiles = new SortedDictionary<(int X, int Z), bool[]>();
			for (var f = 0; f < m.FaceCount; f++)
			{
				var key = TileOf(m.FaceCentre(f), tileSize);
				if (!tiles.TryGetValue(key, out var mask))
				{
					tiles[key] = mask = new bool[m.FaceCount];
				}

				mask[f] = true;
			}

			var parts = new List<MeshPart>();
			foreach (var kv in tiles)
			{
				var tile = System.FormattableString.Invariant($"{kv.Key.X}, {kv.Key.Z}");
				foreach (var part in ToLevelMeshes(m.KeepFaces(kv.Value), sets))
				{
					var p = part;
					p.Tile = tile;
					p.Mesh.name += " tile " + tile;
					parts.Add(p);
				}
			}

			return parts;
		}

		/// Whether a copy is built as an object even when the renderer GPU-instances: a prefab, or one of few copies
		public bool AsObjects(Instance inst) => inst.Prefab != null || inst.Placement == null
			|| (PlacementCopies.TryGetValue(inst.Placement, out var n) ? n : 0) <= ObjectCopies;

		/// Bounds moved by a transform: the box round the moved box
		public static Bounds TransformBounds(Matrix4x4 m, Bounds b)
		{
			var centre = m.MultiplyPoint3x4(b.center);
			var e = b.extents;
			var x = m.MultiplyVector(new Vector3(e.x, 0, 0));
			var y = m.MultiplyVector(new Vector3(0, e.y, 0));
			var z = m.MultiplyVector(new Vector3(0, 0, e.z));
			var size = new Vector3(Mathf.Abs(x.x) + Mathf.Abs(y.x) + Mathf.Abs(z.x), Mathf.Abs(x.y) + Mathf.Abs(y.y) + Mathf.Abs(z.y), Mathf.Abs(x.z) + Mathf.Abs(y.z) + Mathf.Abs(z.z));
			return new Bounds(centre, size * 2);
		}

		/// Like ToMeshes, but faces with levels of detail (Level of Detail node) come out as their own parts, one per
		/// level and material, marked with the level and its distances. Faces whose distances went missing (a node
		/// that dropped Geometry.LodSets) keep only their Near level, plainly, rather than drawing every level at once.
		public static List<MeshPart> ToLevelMeshes(MeshData m, Dictionary<int, LodDistances> sets)
		{
			var keys = m?.FaceAttrs.Get(Geometry.LevelSetAttribute)?.Ints();
			if (keys == null)
			{
				return ToMeshes(m);
			}

			var levels = m.FaceAttrs.Get(Geometry.LevelAttribute)?.Ints();
			var groups = new Dictionary<(int Key, int Level), bool[]>();
			var order = new List<(int Key, int Level)>();
			for (var f = 0; f < keys.Length; f++)
			{
				var key = keys[f];
				var level = levels != null ? levels[f] : 0;
				if (key != 0 && (sets == null || !sets.ContainsKey(key)))
				{
					if (level != 0)
					{
						continue;
					}

					key = 0;
				}

				if (key == 0)
				{
					level = 0;
				}

				if (skipMiddle && level == 1)
				{
					continue;
				}

				if (!groups.TryGetValue((key, level), out var mask))
				{
					groups[(key, level)] = mask = new bool[keys.Length];
					order.Add((key, level));
				}

				mask[f] = true;
			}

			var parts = new List<MeshPart>();
			foreach (var (key, level) in order)
			{
				foreach (var part in ToMeshes(m.KeepFaces(groups[(key, level)])))
				{
					var p = part;
					if (key != 0)
					{
						p.Level = Mathf.Clamp(level, 0, 2);
						p.Lod = sets[key];
						p.Mesh.name += " " + LevelNames[p.Level];
					}

					parts.Add(p);
				}
			}

			return parts;
		}

		/// The parts with levels gathered by distances and material: each level's mesh (null where a level has none)
		private static List<(LodDistances Lod, int Material, Mesh[] Meshes)> ByMaterial(List<MeshPart> parts)
		{
			var list = new List<(LodDistances Lod, int Material, Mesh[] Meshes)>();
			foreach (var p in parts)
			{
				if (!p.Lod.Has)
				{
					continue;
				}

				var at = list.FindIndex(e => e.Lod.Equals(p.Lod) && e.Material == p.Material);
				if (at < 0)
				{
					list.Add((p.Lod, p.Material, new Mesh[3]));
					at = list.Count - 1;
				}

				list[at].Meshes[p.Level] = p.Mesh;
			}

			return list;
		}

		/// One mesh per material index: flat shaded, except faces marked by Set Shade Smooth
		public static List<MeshPart> ToMeshes(MeshData m)
		{
			var parts = new List<MeshPart>();
			if (m == null || m.FaceCount == 0)
			{
				return parts;
			}

			var smoothNormals = SmoothNormals(m);
			var materials = m.FaceAttrs.Get("material")?.Ints();
			var faceColour = m.FaceAttrs.Get("color")?.Colors();
			var cornerColour = m.CornerAttrs.Get("color")?.Colors();
			var pointColour = m.PointAttrs.Get("color")?.Colors();
			var cornerUv = m.CornerAttrs.Get("uv")?.Vectors();
			var pointUv = m.PointAttrs.Get("uv")?.Vectors();
			var extraUv = ExtraUvs(m);
			var byMaterial = new Dictionary<int, List<int>>();
			for (var f = 0; f < m.FaceCount; f++)
			{
				var mat = materials != null ? materials[f] : 0;
				if (!byMaterial.TryGetValue(mat, out var list))
				{
					byMaterial[mat] = list = new List<int>();
				}

				list.Add(f);
			}

			var keys = new List<int>(byMaterial.Keys);
			keys.Sort();
			foreach (var mat in keys)
			{
				var faces = byMaterial[mat];
				// (the lists kept by the thread and used again, MeshLists: the mesh takes its own copy of each)
				MeshLists lists = meshLists ??= new MeshLists();
				List<Vector3> verts = lists.verts;
				verts.Clear();
				List<Vector3> normals = lists.normals;
				normals.Clear();
				List<Color> colours = lists.colours;
				colours.Clear();
				List<Vector2> uvs = lists.uvs;
				uvs.Clear();
				List<Vector4>[] extra = lists.extra;
				for (var k = 1; k <= ExtraUvChannels; k++)
				{
					extra[k] = extraUv[k] != null ? lists.extraKept[k] : null;
					extra[k]?.Clear();
				}

				List<int> tris = lists.tris;
				tris.Clear();
				foreach (var f in faces)
				{
					var n = m.FaceSize[f];
					if (n < 3)
					{
						continue;
					}

					var normal = m.FaceNormal(f);
					var start = verts.Count;
					for (var i = 0; i < n; i++)
					{
						var c = m.FaceStart[f] + i;
						var p = m.Corners[c];
						verts.Add(m.Positions[p]);
						normals.Add(smoothNormals != null && smoothNormals[c] != Vector3.zero ? smoothNormals[c] : normal);
						colours.Add(cornerColour != null ? cornerColour[c] : faceColour != null ? faceColour[f] : pointColour != null ? pointColour[p] : Color.white);
						var uv = cornerUv != null ? cornerUv[c] : pointUv != null ? pointUv[p] : Vector3.zero;
						uvs.Add(new Vector2(uv.x, uv.y));
						for (var k = 1; k <= ExtraUvChannels; k++)
						{
							if (extra[k] != null)
							{
								extra[k].Add(extraUv[k](c, f, p));
							}
						}
					}

					for (var i = 1; i + 1 < n; i++)
					{
						tris.Add(start);
						tris.Add(start + i);
						tris.Add(start + i + 1);
					}
				}

				var mesh = new Mesh { name = "Geometry Nodes " + mat };
				if (verts.Count > 65000)
				{
					mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
				}

				mesh.SetVertices(verts);
				mesh.SetNormals(normals);
				mesh.SetColors(colours);
				mesh.SetUVs(0, uvs);
				for (var k = 1; k <= ExtraUvChannels; k++)
				{
					if (extra[k] != null)
					{
						mesh.SetUVs(k, extra[k]);
					}
				}

				mesh.SetTriangles(tris, 0);
				mesh.RecalculateBounds();
				parts.Add(new MeshPart { Material = mat, Mesh = mesh });
			}

			return parts;
		}

		/// The lists ToMeshes gathers a mesh's vertices in, one set a thread, used for every material of every result
		/// (docs/gc-recycling-study.md, option D: five and more lists grown by doubling for each was 40 KB a frame while the
		/// world is built). Nothing keeps them past the mesh being filled
		private sealed class MeshLists
		{
			public readonly List<Vector3> verts = new List<Vector3>();
			public readonly List<Vector3> normals = new List<Vector3>();
			public readonly List<Color> colours = new List<Color>();
			public readonly List<Vector2> uvs = new List<Vector2>();
			public readonly List<int> tris = new List<int>();

			/// The extra channels' lists as kept, and as this material uses them (null where the mesh has no such attribute)
			public readonly List<Vector4>[] extraKept = { null, new List<Vector4>(), new List<Vector4>(), new List<Vector4>() };
			public readonly List<Vector4>[] extra = new List<Vector4>[ExtraUvChannels + 1];
		}

		[System.ThreadStatic] private static MeshLists meshLists;

		/// Attributes named "uv1" to "uv3" go to the mesh's UV channels 1 to 3 (shaders' TEXCOORD1-3), for materials that
		/// read graph data (Blender's Attribute node): a float as (x, 0, 0, 0), a vector as (x, y, z, 0), a colour as
		/// (r, g, b, a). A corner attribute wins over a face one, a face one over a point one, as for "color".
		public const int ExtraUvChannels = 3;

		/// Per extra UV channel (index 1-3), a reader by (corner, face, point), or null when the mesh has no such attribute
		private static System.Func<int, int, int, Vector4>[] ExtraUvs(MeshData m)
		{
			var readers = new System.Func<int, int, int, Vector4>[ExtraUvChannels + 1];
			for (var k = 1; k <= ExtraUvChannels; k++)
			{
				var name = "uv" + k;
				var corner = Values(m.CornerAttrs.Get(name));
				var face = Values(m.FaceAttrs.Get(name));
				var point = Values(m.PointAttrs.Get(name));
				if (corner != null)
				{
					readers[k] = (c, _, _) => corner[c];
				}
				else if (face != null)
				{
					readers[k] = (_, f, _) => face[f];
				}
				else if (point != null)
				{
					readers[k] = (_, _, p) => point[p];
				}
			}

			return readers;
		}

		private static Vector4[] Values(Attribute a)
		{
			if (a == null)
			{
				return null;
			}

			switch (a.Kind)
			{
				case ValueKind.Vector:
					return System.Array.ConvertAll(a.Vectors(), v => new Vector4(v.x, v.y, v.z, 0));
				case ValueKind.Color:
					return System.Array.ConvertAll(a.Colors(), c => new Vector4(c.r, c.g, c.b, c.a));
				default:
					return System.Array.ConvertAll(a.Floats(), x => new Vector4(x, 0, 0, 0));
			}
		}

		/// Per corner of each smooth face (Set Shade Smooth), the area-weighted average normal of the smooth faces
		/// sharing its point that meet it at less than its angle; zero elsewhere. Null when nothing is smooth.
		public static Vector3[] SmoothNormals(MeshData m)
		{
			var smooth = m.FaceAttrs.Get(SetShadeSmoothNode.Smooth)?.Bools();
			if (smooth == null || System.Array.IndexOf(smooth, true) < 0)
			{
				return null;
			}

			var angles = m.FaceAttrs.Get(SetShadeSmoothNode.AngleAttribute)?.Floats();
			var faceNormal = new Vector3[m.FaceCount];
			var weighted = new Vector3[m.FaceCount];
			var byPoint = new List<int>[m.PointCount];
			for (var f = 0; f < m.FaceCount; f++)
			{
				if (!smooth[f])
				{
					continue;
				}

				faceNormal[f] = m.FaceNormal(f);
				weighted[f] = faceNormal[f] * m.FaceArea(f);
				for (var i = 0; i < m.FaceSize[f]; i++)
				{
					var p = m.Corners[m.FaceStart[f] + i];
					(byPoint[p] ??= new List<int>()).Add(f);
				}
			}

			var result = new Vector3[m.CornerCount];
			for (var f = 0; f < m.FaceCount; f++)
			{
				if (!smooth[f])
				{
					continue;
				}

				var cos = Mathf.Cos((angles != null ? angles[f] : 60) * Mathf.Deg2Rad);
				for (var i = 0; i < m.FaceSize[f]; i++)
				{
					var c = m.FaceStart[f] + i;
					var sum = Vector3.zero;
					foreach (var g in byPoint[m.Corners[c]])
					{
						if (Vector3.Dot(faceNormal[f], faceNormal[g]) >= cos)
						{
							sum += weighted[g];
						}
					}

					result[c] = sum.sqrMagnitude > 1e-20f ? sum.normalized : faceNormal[f];
				}
			}

			return result;
		}

		/// Makes the GameObjects under parent: a child per mesh part, a holder per node group's part (Parts), an object per placed copy (named by placement,
		/// nested by place: BuildCopies), box colliders on the parent, a child with a point Light per light. Materials
		/// are picked by index (the last one repeats; null falls back to a plain vertex-colour material).
		/// instanceObjects false leaves the copies of placements with more than ObjectCopies out (they're drawn by GPU
		/// instancing: InstancedBatches), with a holder each standing for them (InstancedCopies)
		/// A mesh collider on each named object it builds (buildings, landmarks, a place's surfaces, copies built as
		/// objects), so a generated scene can be walked: the graph's own colliders are boxes, and few graphs make them
		public bool ObjectColliders;

		public List<GameObject> Build(Transform parent, IList<Material> materials, bool colliders = true, int layer = -1, bool instanceObjects = true)
		{
			var made = new List<GameObject>();
			Material Pick(int index)
			{
				if (materials == null || materials.Count == 0)
				{
					return DefaultMaterial;
				}

				var m = materials[Mathf.Clamp(index, 0, materials.Count - 1)];
				return m != null ? m : DefaultMaterial;
			}

			GameObject Child(string name, Transform under = null)
			{
				var go = new GameObject(name);
				go.transform.SetParent(under != null ? under : parent, false);
				if (layer >= 0)
				{
					go.layer = layer;
				}

				if (under == null || under == parent)
				{
					made.Add(go);
				}

				return go;
			}

			// Named for what they are (Majeric: never "Mesh 0"): a mesh by its material, a copy by its mesh, a light by
			// what made it, grouped under the places that made it
			string Surfaces(int index)
			{
				var m = Pick(index);
				return m == DefaultMaterial || m.name == DefaultMaterial.name ? "Plain surfaces" : m.name;
			}

			// Loose meshes under a holder: a child per material (and tile), not static, so a part can be moved as one
			void Loose(List<MeshPart> parts, Transform under)
			{
				var levelled = new List<MeshPart>();
				foreach (var part in parts)
				{
					if (part.Lod.Has)
					{
						levelled.Add(part);
						continue;
					}

					var go = Child(Surfaces(part.Material) + TileName(part.Tile), under);
					go.AddComponent<MeshFilter>().sharedMesh = part.Mesh;
					go.AddComponent<MeshRenderer>().sharedMaterial = Pick(part.Material);
				}

				// Loose geometry with levels (a realised forest of trees with levels): one LODGroup per set of distances (and tile)
				foreach (var (tile, mine) in ByTile(levelled))
				{
					foreach (var set in ByLod(mine))
				{
					BuildLevels(Child("Levels of detail" + TileName(tile), under), set, Pick, Surfaces, false);
				}
				}
			}

			Loose(Meshes, null);

			// Places: nested holders by the slashes in names ("City/Core/Villa 12"), shared by objects, parts, copies and lights
			var places = new Dictionary<string, Transform>();
			Transform PlaceOf(string path)
			{
				if (string.IsNullOrEmpty(path))
				{
					return parent;
				}

				if (places.TryGetValue(path, out var t))
				{
					return t;
				}

				var slash = path.LastIndexOf('/');
				var above = slash < 0 ? parent : PlaceOf(path.Substring(0, slash));
				var holder = new GameObject(slash < 0 ? path : path.Substring(slash + 1));
				holder.transform.SetParent(above, false);
				if (layer >= 0)
				{
					holder.layer = layer;
				}

				if (above == parent)
				{
					made.Add(holder);
				}

				return places[path] = holder.transform;
			}

			// Each node group's faces in a holder named by its path: "Iris door" > "Iris blades" > "Plain surfaces"
			foreach (var (name, parts) in Parts)
			{
				Loose(parts, PlaceOf(name));
			}

			BuildCopies(PlaceOf, Pick, Surfaces, layer, instanceObjects, made);

			foreach (var (name, parts, source) in Objects)
			{
				var holder = PlaceOf(name).gameObject;
				if (source != null)
				{
					holder.AddComponent<GraphSource>().Set(source, name);
				}

				// A big object (a place's surfaces) is cut into tiles: a child each, "Surfaces (tile 2, 3)"
				foreach (var (tile, mine) in ByTile(parts))
				{
					var at = holder;
					if (tile != null)
					{
						at = new GameObject(holder.name + TileName(tile));
						at.transform.SetParent(holder.transform, false);
						at.layer = holder.layer;
#if UNITY_EDITOR
						at.isStatic = true;
#endif
					}

					var plain = mine.FindAll(p => !p.Lod.Has);
					foreach (var set in ByLod(mine))
					{
						BuildLevels(at, set, Pick, Surfaces, ObjectColliders);
					}

					foreach (var part in plain)
					{
						// One object with one material is the object itself; more get a child each
						var go = plain.Count == 1 && at.GetComponent<MeshFilter>() == null ? at : new GameObject(Surfaces(part.Material));
						if (go != at)
						{
							go.transform.SetParent(at.transform, false);
							go.layer = at.layer;
						}

						go.AddComponent<MeshFilter>().sharedMesh = part.Mesh;
						go.AddComponent<MeshRenderer>().sharedMaterial = Pick(part.Material);
						if (ObjectColliders)
						{
							go.AddComponent<MeshCollider>().sharedMesh = part.Mesh;
						}
#if UNITY_EDITOR
						// Static: Unity merges their draws but still skips each one out of view
						go.isStatic = true;
#endif
					}
				}
			}

			foreach (var anchor in Anchors)
			{
				var go = Child(anchor.Name);
				go.transform.localPosition = anchor.Matrix.GetColumn(3);
				go.transform.localRotation = anchor.Matrix.rotation;
				go.transform.localScale = anchor.Matrix.lossyScale;
			}

			if (colliders)
			{
				foreach (var collider in Colliders)
				{
					var go = Child("Collider");
					collider.Build(go);
				}
			}

			// Lights in the places that made them, under a "Lights" holder there, numbered within their own kind
			var counts = new Dictionary<string, int>();
			for (var i = 0; i < Lights.Count; i++)
			{
				var l = Lights[i];
				var path = string.IsNullOrEmpty(l.Group) ? "Light" : l.Group;
				var slash = path.LastIndexOf('/');
				var leaf = slash < 0 ? path : path.Substring(slash + 1);
				var under = PlaceOf(slash < 0 ? "Lights" : path.Substring(0, slash) + "/Lights");
				counts.TryGetValue(path, out var n);
				counts[path] = ++n;
				var go = new GameObject($"{leaf} {n}");
				go.transform.SetParent(under, false);
				if (layer >= 0)
				{
					go.layer = layer;
				}

				go.transform.localPosition = l.Position;
				var light = go.AddComponent<Light>();
				light.type = LightType.Point;
				light.color = l.Color;
				light.range = l.Range;
				light.intensity = l.Intensity;
				light.shadows = l.Shadows ? LightShadows.Soft : LightShadows.None;
			}

			return made;
		}

		/// The copies: few of a placement (or all, without GPU instancing) as objects named by placement and number
		/// ("Farmland/Barns/Barn 1"), each with its GraphSource; many as one holder ("Pine (1,240 copies)") that knows
		/// its batches (InstancedCopies), the renderer drawing them
		private void BuildCopies(System.Func<string, Transform> placeOf, System.Func<int, Material> pick, System.Func<int, string> surfaces, int layer,
			bool instanceObjects, List<GameObject> made)
		{
			var partsOf = new Dictionary<(string, int), int>();
			foreach (var inst in Instances)
			{
				partsOf.TryGetValue((inst.Placement, inst.Copy), out var n);
				partsOf[(inst.Placement, inst.Copy)] = n + 1;
			}

			var copies = new Dictionary<(string, int), GameObject>();
			var groups = new Dictionary<string, InstancedCopies>();
			var levelled = new Dictionary<GameObject, List<MeshPart>>();
			foreach (var inst in Instances)
			{
				var path = inst.Placement ?? "Copy";
				var slash = path.LastIndexOf('/');
				var above = slash < 0 ? "" : path.Substring(0, slash);
				var leaf = slash < 0 ? path : path.Substring(slash + 1);
				if (!instanceObjects && !AsObjects(inst))
				{
					// Drawn by GPU instancing: one holder per placement, its bounds round all its copies
					var bounds = inst.Bounds();
					if (groups.TryGetValue(path, out var group))
					{
						group.bounds.Encapsulate(bounds);
						continue;
					}

					var count = PlacementCopies[path];
					var holder = new GameObject($"{leaf} ({count.ToString("N0", System.Globalization.CultureInfo.InvariantCulture)} copies)");
					holder.transform.SetParent(placeOf(above), false);
					if (layer >= 0)
					{
						holder.layer = layer;
					}

					if (above.Length == 0)
					{
						made.Add(holder);
					}

					groups[path] = group = holder.AddComponent<InstancedCopies>();
					group.Set(inst.Source, path, count, bounds);
					continue;
				}

				if (!copies.TryGetValue((inst.Placement, inst.Copy), out var go))
				{
					var under = placeOf(above);
					if (inst.Prefab != null)
					{
						go = Object.Instantiate(inst.Prefab, under, false);
						go.name = $"{leaf} {inst.Copy}";
					}
					else
					{
						go = new GameObject($"{leaf} {inst.Copy}");
						go.transform.SetParent(under, false);
					}

					if (layer >= 0)
					{
						go.layer = layer;
					}

					if (above.Length == 0)
					{
						made.Add(go);
					}

					GeometryGraphRenderer.Place(go.transform, inst.Transform);
					if (inst.Source != null)
					{
						go.AddComponent<GraphSource>().Set(inst.Source, $"{path} {inst.Copy}");
					}
#if UNITY_EDITOR
					// Static: Unity merges their draws but still skips each one out of view
					if (inst.Prefab == null)
					{
						go.isStatic = true;
					}
#endif
					copies[(inst.Placement, inst.Copy)] = go;
				}

				if (inst.Lod.Has)
				{
					// Levels are gathered per copy and given their LODGroup once the copy has them all
					if (!levelled.TryGetValue(go, out var mine))
					{
						levelled[go] = mine = new List<MeshPart>();
					}

					for (var level = 0; level < 3; level++)
					{
						var mesh = level == 0 ? inst.Mesh : level == 1 ? inst.Middle : inst.Far;
						if (mesh != null)
						{
							mine.Add(new MeshPart { Mesh = mesh, Material = inst.Material, Level = level, Lod = inst.Lod });
						}
					}

					continue;
				}

				if (inst.Mesh == null)
				{
					continue;
				}

				// One material: the copy is the mesh; more get a child each
				var target = go;
				if (partsOf[(inst.Placement, inst.Copy)] > 1)
				{
					target = new GameObject(surfaces(inst.Material));
					target.transform.SetParent(go.transform, false);
					target.layer = go.layer;
#if UNITY_EDITOR
					target.isStatic = true;
#endif
				}

				target.AddComponent<MeshFilter>().sharedMesh = inst.Mesh;
				if (ObjectColliders)
				{
					target.AddComponent<MeshCollider>().sharedMesh = inst.Mesh;
				}

				target.AddComponent<MeshRenderer>().sharedMaterial = pick(inst.Material);
			}

			foreach (var kv in levelled)
			{
				foreach (var set in ByLod(kv.Value))
			{
				BuildLevels(kv.Key, set, pick, surfaces, ObjectColliders);
			}
			}
		}

		/// Parts gathered by tile, in the order they come (one group with a null tile for a mesh kept whole)
		private static List<(string Tile, List<MeshPart> Parts)> ByTile(List<MeshPart> parts)
		{
			var groups = new List<(string Tile, List<MeshPart> Parts)>();
			foreach (var p in parts)
			{
				var at = groups.FindIndex(g => g.Tile == p.Tile);
				if (at < 0)
				{
					groups.Add((p.Tile, new List<MeshPart>()));
					at = groups.Count - 1;
				}

				groups[at].Parts.Add(p);
			}

			return groups;
		}

		private static string TileName(string tile) => tile == null ? "" : $" (tile {tile})";

		/// Parts with levels, gathered by their distances (parts without levels left out)
		private static List<List<MeshPart>> ByLod(List<MeshPart> parts)
		{
			var sets = new List<List<MeshPart>>();
			foreach (var p in parts)
			{
				if (!p.Lod.Has)
				{
					continue;
				}

				var set = sets.Find(s => s[0].Lod.Equals(p.Lod));
				if (set == null)
				{
					sets.Add(set = new List<MeshPart>());
				}

				set.Add(p);
			}

			return sets;
		}

		/// Builds parts with levels under holder, a child per level (Near, Middle, Far; a child each per material when a
		/// level has several), and gives holder a LODGroup switching them at their distances. Only Near casts shadows
		/// or gets a collider. A holder that has a LODGroup already gets a "Levels of detail" child for this set.
		private static void BuildLevels(GameObject holder, List<MeshPart> parts, System.Func<int, Material> pick, System.Func<int, string> surfaces, bool meshColliders)
		{
			if (parts.Count == 0)
			{
				return;
			}

			if (holder.GetComponent<LODGroup>() != null)
			{
				var extra = new GameObject("Levels of detail");
				extra.transform.SetParent(holder.transform, false);
				extra.layer = holder.layer;
				holder = extra;
			}

			IList<Renderer>[] renderers = new IList<Renderer>[3];
			for (var level = 0; level < 3; level++)
			{
				var mine = parts.FindAll(p => p.Level == level);
				if (mine.Count == 0)
				{
					continue;
				}

				var levelGo = new GameObject(LevelNames[level]);
				levelGo.transform.SetParent(holder.transform, false);
				levelGo.layer = holder.layer;
				renderers[level] = new List<Renderer>();
				foreach (var part in mine)
				{
					var go = levelGo;
					if (mine.Count > 1)
					{
						go = new GameObject(surfaces(part.Material));
						go.transform.SetParent(levelGo.transform, false);
						go.layer = holder.layer;
					}

					go.AddComponent<MeshFilter>().sharedMesh = part.Mesh;
					var r = go.AddComponent<MeshRenderer>();
					r.sharedMaterial = pick(part.Material);
					if (level > 0)
					{
						r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
					}

					if (meshColliders && level == 0)
					{
						go.AddComponent<MeshCollider>().sharedMesh = part.Mesh;
					}
#if UNITY_EDITOR
					go.isStatic = true;
					levelGo.isStatic = true;
#endif
					renderers[level].Add(r);
				}
			}

			var group = holder.AddComponent<LODGroup>();
			SetLevels(group, renderers, parts[0].Lod);
		}

		/// Sets a LODGroup's levels from distances in metres: each level's screen height is the group's world size over
		/// the view's height at the distance the next level takes over (or the cull distance; 0 there: never culled)
		public static void SetLevels(LODGroup group, IList<Renderer>[] renderers, LodDistances lod, float fieldOfView = DefaultFieldOfView)
		{
			var present = new List<int>();
			for (var level = 0; level < 3; level++)
			{
				if (renderers[level] != null && renderers[level].Count > 0 && (level == 0 || lod.Start(level) > 0))
				{
					present.Add(level);
				}
			}

			if (present.Count == 0)
			{
				return;
			}

			// The size comes from the renderers, so they go in first with stand-in heights
			var lods = new LOD[present.Count];
			for (var i = 0; i < lods.Length; i++)
			{
				lods[i] = new LOD(0.9f - 0.1f * i, ToArray(renderers[present[i]]));
			}

			group.SetLODs(lods);
			group.RecalculateBounds();
			var s = group.transform.lossyScale;
			var size = group.size * Mathf.Max(Mathf.Abs(s.x), Mathf.Abs(s.y), Mathf.Abs(s.z));
			var previous = 1f;
			for (var i = 0; i < lods.Length; i++)
			{
				var next = i + 1 < present.Count ? lod.Start(present[i + 1]) : lod.cull;
				var h = next > 0 ? Mathf.Clamp(ScreenHeight(size, next, fieldOfView), 1e-5f, previous * 0.999f) : 0;
				lods[i].screenRelativeTransitionHeight = h;
				previous = h;
			}

			group.SetLODs(lods);
		}

		/// The share of the view's height a thing of worldSize fills at distance (Unity's LODGroup measure, before
		/// QualitySettings.lodBias)
		public static float ScreenHeight(float worldSize, float distance, float fieldOfView = DefaultFieldOfView) =>
			worldSize / (2 * distance * Mathf.Tan(fieldOfView * 0.5f * Mathf.Deg2Rad));

		private static Renderer[] ToArray(IList<Renderer> list)
		{
			var a = new Renderer[list.Count];
			list.CopyTo(a, 0);
			return a;
		}

		private static Material _default;

		/// A plain lit vertex-colour material for previews (the game's own structure shaders are set per renderer)
		public static Material DefaultMaterial
		{
			get
			{
				if (_default != null)
				{
					return _default;
				}

				var shader = Shader.Find("HumbleAbode/Structure") ?? Shader.Find("Universal Render Pipeline/Lit");
				_default = new Material(shader) { name = "Geometry Nodes Default", enableInstancing = true };
				return _default;
			}
		}
	}
}
