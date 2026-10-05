using System;
using System.Collections.Generic;
using UnityEngine;

namespace GeometryNodes
{
	/// The domains an attribute can live on, as in Blender: mesh points, faces and face corners, curve splines
	/// (their points share the Point domain), and instances.
	public enum Domain { Point, Face, Corner, Curve, Instance }

	/// A geometry flowing along a link: any of a polygon mesh, a point cloud, poly curves and instances, plus box
	/// colliders for the game's physics. Each part is optional; Join merges them part by part.
	public sealed class Geometry
	{
		public MeshData Mesh;
		public PointCloud Points;
		public CurveData Curves;
		public InstanceData Instances;
		public readonly List<IColliderData> Colliders = new();
		/// Real lamps (the game allows no fake glows), carried like colliders and built as Light components
		public readonly List<PointLightData> Lights = new();
		/// While baking: the pieces a Live input moves (their mesh faces carry PieceAttribute), each with the
		/// transform that places it. Null in an ordinary evaluation.
		public Dictionary<int, Matrix4x4> Pieces;
		/// While baking: one piece arrived twice with different transforms (a Mirror of a moving part, say)
		public bool PieceConflict;
		public const string PieceAttribute = "_piece";
		/// Named points the game finds its parts by (a seat, a zone, the ladder's top): built as empty objects
		public readonly List<AnchorData> Anchors = new();
		/// Faces marked as their own named object (face attribute ObjectAttribute holds the key into this)
		public Dictionary<int, string> ObjectNames;
		/// The graph that made each named object (by its key), for finding it again from the scene (GraphSource)
		public Dictionary<int, GeometryGraph> ObjectSources;
		public const string ObjectAttribute = "_object";
		/// Levels of detail (the Level of Detail node): each face's level (0 near, 1 middle, 2 far) in LevelAttribute and
		/// the key of its distances in LevelSetAttribute (0: no levels); the distances by key here. Face attributes, so
		/// they survive Transform, Join, instancing and realising as colours do.
		public Dictionary<int, LodDistances> LodSets;
		public const string LevelAttribute = "_lod";
		public const string LevelSetAttribute = "_lodset";
		/// The node group that made each face (Majeric: "identify the mesh made by a particular compound node"): face
		/// attribute PartAttribute holds the key into this, the name the group's path ("Iris door/Iris blades": the
		/// innermost group's, under the groups round it). The output builds each part as its own child, to select,
		/// inspect and move as one.
		public Dictionary<int, string> PartNames;
		public const string PartAttribute = "part";

		/// Makes the mesh's faces that aren't in a named object yet into one, called name ("City/Core/Villa 12":
		/// slashes nest it in the built hierarchy), made by source. Named Object, For Each Region (each run) and
		/// Node Group (Own Object) use it, so what a graph builds can be found and traced in the scene.
		public void NameUnnamedFaces(string name, GeometryGraph source)
		{
			if (Mesh == null || Mesh.FaceCount == 0 || string.IsNullOrEmpty(name))
			{
				return;
			}

			int[] had = Mesh.FaceAttrs.Get(ObjectAttribute)?.Ints();
			int key = PieceTracking.StableId("object:" + name);
			int[] keys = new int[Mesh.FaceCount];
			bool any = false;
			for (int f = 0; f < keys.Length; f++)
			{
				int k = had != null && f < had.Length ? had[f] : 0;
				if (k == 0 || ObjectNames == null || !ObjectNames.ContainsKey(k))
				{
					k = key;
					any = true;
				}

				keys[f] = k;
			}

			if (!any)
			{
				return;
			}

			Mesh = Mesh.Clone();
			Mesh.FaceAttrs.Set(ObjectAttribute, keys);
			ObjectNames ??= new Dictionary<int, string>();
			ObjectNames[key] = name;
			if (source == null)
			{
				return;
			}

			ObjectSources ??= new Dictionary<int, GeometryGraph>();
			ObjectSources[key] = source;
		}

		/// This geometry with the faces no node group has claimed yet marked as made by part path (a Node Group's own
		/// path); faces a group inside it claimed keep that group's longer path. A new geometry (this one may be shared:
		/// a group can hand back what it was given), or this when no face needs marking.
		public Geometry WithPart(string path)
		{
			if (Mesh == null || Mesh.FaceCount == 0 || string.IsNullOrEmpty(path))
			{
				return this;
			}

			int[] had = Mesh.FaceAttrs.Get(PartAttribute)?.Ints();
			int key = PieceTracking.StableId("part:" + path);
			int[] keys = new int[Mesh.FaceCount];
			bool any = false;
			for (int f = 0; f < keys.Length; f++)
			{
				int k = had != null && f < had.Length ? had[f] : 0;
				if (k == 0 || PartNames == null || !PartNames.ContainsKey(k))
				{
					k = key;
					any = true;
				}

				keys[f] = k;
			}

			if (!any)
			{
				return this;
			}

			Geometry g = new Geometry
			{
				Mesh = Mesh.Clone(), Points = Points, Curves = Curves, Instances = Instances, Pieces = Pieces, PieceConflict = PieceConflict,
				ObjectNames = ObjectNames, ObjectSources = ObjectSources, LodSets = LodSets,
				PartNames = PartNames != null ? new Dictionary<int, string>(PartNames) : new Dictionary<int, string>(),
			};
			g.Colliders.AddRange(Colliders);
			g.Lights.AddRange(Lights);
			g.Anchors.AddRange(Anchors);
			g.Mesh.FaceAttrs.Set(PartAttribute, keys);
			g.PartNames[key] = path;
			return g;
		}

		public static Geometry Empty => new();
		public bool HasPieces => Pieces != null && Pieces.Count > 0;

		public bool IsEmpty => (Mesh == null || Mesh.PointCount == 0) && (Points == null || Points.Count == 0)
			&& (Curves == null || Curves.PointCount == 0) && (Instances == null || Instances.Count == 0) && Colliders.Count == 0
			&& Lights.Count == 0;

		public MeshData MeshOrNew() => Mesh ??= new MeshData();
		public PointCloud PointsOrNew() => Points ??= new PointCloud();
		public CurveData CurvesOrNew() => Curves ??= new CurveData();
		public InstanceData InstancesOrNew() => Instances ??= new InstanceData();

		public Geometry Clone()
		{
			Geometry g = new Geometry
			{
				Mesh = Mesh?.Clone(), Points = Points?.Clone(), Curves = Curves?.Clone(), Instances = Instances?.Clone(),
			};
			g.Colliders.AddRange(Colliders);
			g.Lights.AddRange(Lights);
			if (Pieces != null)
			{
				g.Pieces = new Dictionary<int, Matrix4x4>(Pieces);
			}

			g.Anchors.AddRange(Anchors);
			if (ObjectNames != null)
			{
				g.ObjectNames = new Dictionary<int, string>(ObjectNames);
			}

			if (ObjectSources != null)
			{
				g.ObjectSources = new Dictionary<int, GeometryGraph>(ObjectSources);
			}

			if (LodSets != null)
			{
				g.LodSets = new Dictionary<int, LodDistances>(LodSets);
			}

			if (PartNames != null)
			{
				g.PartNames = new Dictionary<int, string>(PartNames);
			}

			g.PieceConflict = PieceConflict;
			return g;
		}

		public static Geometry Join(IEnumerable<Geometry> parts)
		{
			Geometry g = new Geometry();
			// Meshes and point clouds are joined in one pass at the end (one by one, the attributes were re-copied
			// for every part)
			List<MeshData> meshes = new List<MeshData>();
			List<PointCloud> clouds = new List<PointCloud>();
			foreach (Geometry p in parts)
			{
				if (p == null)
				{
					continue;
				}

				if (p.Mesh != null && p.Mesh.PointCount > 0)
				{
					meshes.Add(p.Mesh);
				}

				if (p.Points != null && p.Points.Count > 0)
				{
					clouds.Add(p.Points);
				}

				if (p.Curves != null && p.Curves.PointCount > 0)
				{
					g.CurvesOrNew().Append(p.Curves);
				}

				if (p.Instances != null && p.Instances.Count > 0)
				{
					g.InstancesOrNew().Append(p.Instances);
				}

				g.Colliders.AddRange(p.Colliders);
				g.Lights.AddRange(p.Lights);
				g.PieceConflict |= p.PieceConflict;
				g.Anchors.AddRange(p.Anchors);
				if (p.ObjectNames != null)
				{
					g.ObjectNames ??= new Dictionary<int, string>();
					foreach (KeyValuePair<int, string> kv in p.ObjectNames)
					{
						g.ObjectNames[kv.Key] = kv.Value;
					}
				}

				if (p.ObjectSources != null)
				{
					g.ObjectSources ??= new Dictionary<int, GeometryGraph>();
					foreach (KeyValuePair<int, GeometryGraph> kv in p.ObjectSources)
					{
						g.ObjectSources[kv.Key] = kv.Value;
					}
				}

				if (p.LodSets != null)
				{
					g.LodSets ??= new Dictionary<int, LodDistances>();
					foreach (KeyValuePair<int, LodDistances> kv in p.LodSets)
					{
						g.LodSets[kv.Key] = kv.Value;
					}
				}

				if (p.PartNames != null)
				{
					g.PartNames ??= new Dictionary<int, string>();
					foreach (KeyValuePair<int, string> kv in p.PartNames)
					{
						g.PartNames[kv.Key] = kv.Value;
					}
				}

				if (p.Pieces == null)
				{
					continue;
				}

				g.Pieces ??= new Dictionary<int, Matrix4x4>();
				foreach (KeyValuePair<int, Matrix4x4> kv in p.Pieces)
				{
					if (g.Pieces.TryGetValue(kv.Key, out Matrix4x4 had) && had != kv.Value)
					{
						g.PieceConflict = true;
					}

					g.Pieces[kv.Key] = kv.Value;
				}
			}

			if (meshes.Count > 0)
			{
				g.Mesh = MeshData.Concat(meshes);
			}

			if (clouds.Count > 0)
			{
				g.Points = PointCloud.Concat(clouds);
			}

			return g;
		}

		public void Transform(Matrix4x4 m)
		{
			Mesh?.Transform(m);
			Points?.Transform(m);
			Curves?.Transform(m);
			Instances?.Transform(m);
			for (int i = 0; i < Colliders.Count; i++)
			{
				Colliders[i] = Colliders[i].Transformed(m);
			}

			for (int i = 0; i < Lights.Count; i++)
			{
				Lights[i] = Lights[i].Transformed(m);
			}

			for (int i = 0; i < Anchors.Count; i++)
			{
				Anchors[i] = Anchors[i].Transformed(m);
			}

			if (Pieces == null)
			{
				return;
			}

			foreach (int id in new List<int>(Pieces.Keys))
			{
				Pieces[id] = m * Pieces[id];
			}
		}

		/// Every light in the geometry, its own and those its instances carry (placed by each instance's transform),
		/// in the space of m. Realising can lose instanced lights, so outputs gather them from the unrealised geometry.
		public void CollectLights(List<PointLightData> into, Matrix4x4 m, int depth = 0)
		{
			foreach (PointLightData l in Lights)
			{
				into.Add(l.Transformed(m));
			}

			if (Instances == null || depth > 8)
			{
				return;
			}

			for (int i = 0; i < Instances.Count; i++)
			{
				InstanceRef r = Instances.Refs[Instances.RefIndex[i]];
				r.Geometry?.CollectLights(into, m * Instances.Transforms[i], depth + 1);
			}
		}

		public List<PointLightData> AllLights()
		{
			List<PointLightData> list = new List<PointLightData>();
			CollectLights(list, Matrix4x4.identity);
			return list;
		}

		/// The number of elements in a domain (0 when the part is missing)
		public int Count(Domain domain)
		{
			switch (domain)
			{
				case Domain.Point: return Mesh?.PointCount ?? Points?.Count ?? Curves?.PointCount ?? 0;
				case Domain.Face: return Mesh?.FaceCount ?? 0;
				case Domain.Corner: return Mesh?.CornerCount ?? 0;
				case Domain.Curve: return Curves?.SplineCount ?? 0;
				case Domain.Instance: return Instances?.Count ?? 0;
			}

			return 0;
		}

		/// The attributes of a domain, on whichever part owns it (the mesh's points before a point cloud's)
		public AttributeSet Attributes(Domain domain)
		{
			switch (domain)
			{
				case Domain.Point:
					if (Mesh != null && Mesh.PointCount > 0)
					{
						return Mesh.PointAttrs;
					}

					if (Points != null && Points.Count > 0)
					{
						return Points.Attrs;
					}

					if (Curves != null && Curves.PointCount > 0)
					{
						return Curves.PointAttrs;
					}

					return Mesh?.PointAttrs ?? Points?.Attrs ?? Curves?.PointAttrs;
				case Domain.Face: return Mesh?.FaceAttrs;
				case Domain.Corner: return Mesh?.CornerAttrs;
				case Domain.Curve: return Curves?.SplineAttrs;
				case Domain.Instance: return Instances?.Attrs;
			}

			return null;
		}

		/// Every point position of a domain: points as they are, faces by centroid, corners by their vertex, splines
		/// by their mean, instances by their translation
		public Vector3[] Positions(Domain domain)
		{
			switch (domain)
			{
				case Domain.Point:
					if (Mesh != null && Mesh.PointCount > 0)
					{
						return Mesh.Positions.ToArray();
					}

					if (Points != null && Points.Count > 0)
					{
						return Points.Positions.ToArray();
					}

					if (Curves != null && Curves.PointCount > 0)
					{
						return Curves.Positions.ToArray();
					}

					return Array.Empty<Vector3>();
				case Domain.Face:
				{
					if (Mesh == null)
					{
						return Array.Empty<Vector3>();
					}

					Vector3[] r = new Vector3[Mesh.FaceCount];
					for (int f = 0; f < r.Length; f++)
					{
						r[f] = Mesh.FaceCentre(f);
					}

					return r;
				}
				case Domain.Corner:
				{
					if (Mesh == null)
					{
						return Array.Empty<Vector3>();
					}

					Vector3[] r = new Vector3[Mesh.CornerCount];
					for (int c = 0; c < r.Length; c++)
					{
						r[c] = Mesh.Positions[Mesh.Corners[c]];
					}

					return r;
				}
				case Domain.Curve:
				{
					if (Curves == null)
					{
						return Array.Empty<Vector3>();
					}

					Vector3[] r = new Vector3[Curves.SplineCount];
					for (int s = 0; s < r.Length; s++)
					{
						Vector3 sum = Vector3.zero;
						int n = Curves.SplineSize[s];
						for (int i = 0; i < n; i++)
						{
							sum += Curves.Positions[Curves.SplineStart[s] + i];
						}

						r[s] = n > 0 ? sum / n : Vector3.zero;
					}

					return r;
				}
				case Domain.Instance:
				{
					if (Instances == null)
					{
						return Array.Empty<Vector3>();
					}

					Vector3[] r = new Vector3[Instances.Count];
					for (int i = 0; i < r.Length; i++)
					{
						r[i] = Instances.Transforms[i].GetColumn(3);
					}

					return r;
				}
			}

			return Array.Empty<Vector3>();
		}

		public Bounds Bounds()
		{
			bool any = false;
			Bounds b = new Bounds();
			void Add(Vector3 p)
			{
				if (!any) { b = new Bounds(p, Vector3.zero); any = true; }
				else
				{
					b.Encapsulate(p);
				}
			}

			if (Mesh != null)
			{
				foreach (Vector3 p in Mesh.Positions)
				{
					Add(p);
				}
			}

			if (Points != null)
			{
				foreach (Vector3 p in Points.Positions)
				{
					Add(p);
				}
			}

			if (Curves != null)
			{
				foreach (Vector3 p in Curves.Positions)
				{
					Add(p);
				}
			}

			if (Instances != null)
			{
				for (int i = 0; i < Instances.Count; i++)
				{
					Bounds rb = Instances.Refs[Instances.RefIndex[i]].Bounds();
					Matrix4x4 m = Instances.Transforms[i];
					for (int c = 0; c < 8; c++)
					{
						Vector3 corner = new Vector3((c & 1) == 0 ? rb.min.x : rb.max.x, (c & 2) == 0 ? rb.min.y : rb.max.y, (c & 4) == 0 ? rb.min.z : rb.max.z);
						Add(m.MultiplyPoint3x4(corner));
					}
				}
			}

			return b;
		}
	}

	/// How far from the camera (metres) a Level of Detail node's levels take over: Middle from middle, Far from far,
	/// nothing from cull; 0 means never (a level the node wasn't given has 0). World metres, not scaled with the shape:
	/// a tree scaled to 20 m switches at the same distances as one of 8 m.
	[Serializable]
	public struct LodDistances : IEquatable<LodDistances>
	{
		public float middle;
		public float far;
		public float cull;

		public LodDistances(float middle, float far, float cull)
		{
			this.middle = middle;
			this.far = far;
			this.cull = cull;
		}

		/// Whether there are levels at all (or a cull distance)
		public bool Has => middle > 0 || far > 0 || cull > 0;

		/// The level drawn at a distance: 0 near, 1 middle, 2 far, -1 culled
		public int LevelAt(float distance)
		{
			if (cull > 0 && distance >= cull)
			{
				return -1;
			}

			if (far > 0 && distance >= far)
			{
				return 2;
			}

			if (middle > 0 && distance >= middle)
			{
				return 1;
			}

			return 0;
		}

		/// Where a level starts (0 for Near; 0 too for a level there isn't)
		public float Start(int level) => level == 1 ? middle : level == 2 ? far : 0;

		/// The key Level of Detail nodes file these distances under: the same distances, the same key
		public int Key => PieceTracking.StableId(FormattableString.Invariant($"lod:{middle:R}:{far:R}:{cull:R}"));

		public bool Equals(LodDistances o) => middle == o.middle && far == o.far && cull == o.cull;
		public override bool Equals(object obj) => obj is LodDistances o && Equals(o);
		public override int GetHashCode() => Key;
		public override string ToString() => FormattableString.Invariant($"middle {middle} m, far {far} m, cull {cull} m");
	}

	/// A named point and its orientation, carried with the geometry like a collider
	public readonly struct AnchorData
	{
		public readonly string Name;
		public readonly Matrix4x4 Matrix;
		/// While baking: the moving piece it rides on (0 for the frozen part)
		public readonly int Piece;

		public AnchorData(string name, Matrix4x4 matrix, int piece = 0)
		{
			Name = name;
			Matrix = matrix;
			Piece = piece;
		}

		public AnchorData Transformed(Matrix4x4 m) => new(Name, m * Matrix, Piece);
		public AnchorData OnPiece(int piece) => new(Name, Matrix, piece);
	}

	/// A point light for GeometryOutput to build as a real Light: where it is, its colour, range and intensity
	public readonly struct PointLightData
	{
		public readonly Vector3 Position;
		public readonly Color Color;
		public readonly float Range;
		public readonly float Intensity;
		public readonly bool Shadows;

		/// What made it, readable: the groups it was made in and the light node's label ("City/Core/Lamp"), so the
		/// built lights can be named and grouped by place (Majeric: never "Light 9")
		public readonly string Group;

		public PointLightData(Vector3 position, Color color, float range, float intensity, bool shadows, string group = null)
		{
			Position = position;
			Color = color;
			Range = range;
			Intensity = intensity;
			Shadows = shadows;
			Group = group;
		}

		/// Moved by m; the range grows with m's mean scale so a scaled-up lamp still lights its surroundings
		public PointLightData Transformed(Matrix4x4 m)
		{
			float scale = Mathf.Pow(Mathf.Abs(m.determinant), 1f / 3f);
			return new PointLightData(m.MultiplyPoint3x4(Position), Color, Range * scale, Intensity, Shadows, Group);
		}
	}

	/// A polygon mesh: points, and faces as runs of corners into the point list. Faces can be any polygon (fans are
	/// made on output), which keeps extrude, inset and subdivide simple.
	public sealed class MeshData
	{
		public readonly List<Vector3> Positions = new();
		public readonly List<int> Corners = new();
		public readonly List<int> FaceStart = new();
		public readonly List<int> FaceSize = new();
		public readonly AttributeSet PointAttrs = new();
		public readonly AttributeSet FaceAttrs = new();
		public readonly AttributeSet CornerAttrs = new();

		public int PointCount => Positions.Count;
		public int FaceCount => FaceStart.Count;
		public int CornerCount => Corners.Count;

		public int AddPoint(Vector3 p)
		{
			Positions.Add(p);
			PointAttrs.Grow(1);
			return Positions.Count - 1;
		}

		public int AddFace(params int[] corners) => AddFace((IList<int>)corners);

		public int AddFace(IList<int> corners)
		{
			FaceStart.Add(Corners.Count);
			FaceSize.Add(corners.Count);
			for (int i = 0; i < corners.Count; i++)
			{
				Corners.Add(corners[i]);
			}

			FaceAttrs.Grow(1);
			CornerAttrs.Grow(corners.Count);
			return FaceStart.Count - 1;
		}

		public int Corner(int face, int i) => Corners[FaceStart[face] + i];

		public Vector3 FaceCentre(int f)
		{
			Vector3 sum = Vector3.zero;
			int n = FaceSize[f];
			for (int i = 0; i < n; i++)
			{
				sum += Positions[Corners[FaceStart[f] + i]];
			}

			return n > 0 ? sum / n : Vector3.zero;
		}

		/// Newell's method, so bent polygons still get a sensible normal
		public Vector3 FaceNormal(int f)
		{
			int n = FaceSize[f];
			int s = FaceStart[f];
			Vector3 normal = Vector3.zero;
			for (int i = 0; i < n; i++)
			{
				Vector3 a = Positions[Corners[s + i]];
				Vector3 b = Positions[Corners[s + (i + 1) % n]];
				normal.x += (a.y - b.y) * (a.z + b.z);
				normal.y += (a.z - b.z) * (a.x + b.x);
				normal.z += (a.x - b.x) * (a.y + b.y);
			}

			return normal.sqrMagnitude > 1e-20f ? normal.normalized : Vector3.up;
		}

		public float FaceArea(int f)
		{
			int n = FaceSize[f];
			int s = FaceStart[f];
			Vector3 sum = Vector3.zero;
			for (int i = 0; i < n; i++)
			{
				sum += Vector3.Cross(Positions[Corners[s + i]], Positions[Corners[s + (i + 1) % n]]);
			}

			return sum.magnitude * 0.5f;
		}

		/// Smooth normals at points, the area-weighted mean of the faces round them
		public Vector3[] PointNormals()
		{
			Vector3[] normals = new Vector3[PointCount];
			for (int f = 0; f < FaceCount; f++)
			{
				Vector3 n = FaceNormal(f) * FaceArea(f);
				for (int i = 0; i < FaceSize[f]; i++)
				{
					normals[Corners[FaceStart[f] + i]] += n;
				}
			}

			for (int i = 0; i < normals.Length; i++)
			{
				normals[i] = normals[i].sqrMagnitude > 1e-20f ? normals[i].normalized : Vector3.up;
			}

			return normals;
		}

		public void Transform(Matrix4x4 m)
		{
			for (int i = 0; i < Positions.Count; i++)
			{
				Positions[i] = m.MultiplyPoint3x4(Positions[i]);
			}

			// A mirroring transform turns the faces inside out
			if (m.determinant < 0)
			{
				FlipAll();
			}
		}

		public void FlipAll()
		{
			for (int f = 0; f < FaceCount; f++)
			{
				Flip(f);
			}
		}

		public void Flip(int f)
		{
			int s = FaceStart[f];
			int n = FaceSize[f];
			for (int i = 1; i < (n + 1) / 2; i++)
			{
				(Corners[s + i], Corners[s + n - i]) = (Corners[s + n - i], Corners[s + i]);
			}
		}

		public void Append(MeshData other)
		{
			int pointOffset = PointCount;
			int cornerOffset = CornerCount;
			Positions.AddRange(other.Positions);
			for (int i = 0; i < other.Corners.Count; i++)
			{
				Corners.Add(other.Corners[i] + pointOffset);
			}

			for (int f = 0; f < other.FaceCount; f++)
			{
				FaceStart.Add(other.FaceStart[f] + cornerOffset);
				FaceSize.Add(other.FaceSize[f]);
			}

			PointAttrs.Append(other.PointAttrs, other.PointCount);
			FaceAttrs.Append(other.FaceAttrs, other.FaceCount);
			CornerAttrs.Append(other.CornerAttrs, other.CornerCount);
		}

		public MeshData Clone()
		{
			MeshData m = new MeshData();
			m.Append(this);
			return m;
		}

		/// Many meshes one after another, in one pass: the same result as appending them in turn to an empty mesh
		public static MeshData Concat(IList<MeshData> parts)
		{
			MeshData m = new MeshData();
			int points = 0, corners = 0, faces = 0;
			foreach (MeshData p in parts)
			{
				points += p.PointCount;
				corners += p.CornerCount;
				faces += p.FaceCount;
			}

			m.Positions.Capacity = points;
			m.Corners.Capacity = corners;
			m.FaceStart.Capacity = faces;
			m.FaceSize.Capacity = faces;
			List<(AttributeSet, int)> pointSets = new List<(AttributeSet, int)>(parts.Count);
			List<(AttributeSet, int)> faceSets = new List<(AttributeSet, int)>(parts.Count);
			List<(AttributeSet, int)> cornerSets = new List<(AttributeSet, int)>(parts.Count);
			foreach (MeshData p in parts)
			{
				int pointOffset = m.PointCount;
				int cornerOffset = m.CornerCount;
				m.Positions.AddRange(p.Positions);
				for (int i = 0; i < p.Corners.Count; i++)
				{
					m.Corners.Add(p.Corners[i] + pointOffset);
				}

				for (int f = 0; f < p.FaceCount; f++)
				{
					m.FaceStart.Add(p.FaceStart[f] + cornerOffset);
					m.FaceSize.Add(p.FaceSize[f]);
				}

				pointSets.Add((p.PointAttrs, p.PointCount));
				faceSets.Add((p.FaceAttrs, p.FaceCount));
				cornerSets.Add((p.CornerAttrs, p.CornerCount));
			}

			m.PointAttrs.Concat(pointSets);
			m.FaceAttrs.Concat(faceSets);
			m.CornerAttrs.Concat(cornerSets);
			JoinColours(m, parts);
			return m;
		}

		/// Parts coloured on different domains (one by faces, another by points) would join with the missing ones filled
		/// white, and a face's white wins over its points' colours: the points-coloured part came out white. Then every
		/// part's colour is taken to its corners instead (corner, else face, else point, else white), which keeps each
		/// exactly and wins over the rest.
		private static void JoinColours(MeshData m, IList<MeshData> parts)
		{
			int Domains(MeshData p) => (p.CornerAttrs.Has("color") ? 1 : 0) | (p.FaceAttrs.Has("color") ? 2 : 0) | (p.PointAttrs.Has("color") ? 4 : 0);
			int seen = -1;
			bool mixed = false;
			foreach (MeshData p in parts)
			{
				int d = Domains(p);
				if (d == 0)
				{
					continue;
				}

				if (seen >= 0 && d != seen)
				{
					mixed = true;
				}

				seen = d;
			}

			if (!mixed)
			{
				return;
			}

			Color[] colours = new Color[m.CornerCount];
			int at = 0;
			foreach (MeshData p in parts)
			{
				Color[] corner = p.CornerAttrs.Get("color")?.Colors();
				Color[] face = p.FaceAttrs.Get("color")?.Colors();
				Color[] point = p.PointAttrs.Get("color")?.Colors();
				for (int f = 0; f < p.FaceCount; f++)
				{
					for (int i = 0; i < p.FaceSize[f]; i++)
				{
					int c = p.FaceStart[f] + i;
					colours[at + c] = corner != null ? corner[c] : face != null ? face[f] : point != null ? point[p.Corners[c]] : Color.white;
				}
				}

				at += p.CornerCount;
			}

			m.CornerAttrs.Set("color", colours);
			m.FaceAttrs.Remove("color");
			m.PointAttrs.Remove("color");
		}

		/// The mesh with only the faces in keep (in order); points nobody uses any more are dropped
		public MeshData KeepFaces(bool[] keep)
		{
			MeshData m = new MeshData();
			int[] map = new int[PointCount];
			for (int i = 0; i < map.Length; i++)
			{
				map[i] = -1;
			}

			List<int> keptPoints = new List<int>();
			List<int> keptFaces = new List<int>();
			List<int> keptCorners = new List<int>();
			for (int f = 0; f < FaceCount; f++)
			{
				if (!keep[f])
				{
					continue;
				}

				keptFaces.Add(f);
				int[] corners = new int[FaceSize[f]];
				for (int i = 0; i < corners.Length; i++)
				{
					int p = Corners[FaceStart[f] + i];
					keptCorners.Add(FaceStart[f] + i);
					if (map[p] < 0)
					{
						map[p] = keptPoints.Count;
						keptPoints.Add(p);
					}

					corners[i] = map[p];
				}

				m.FaceStart.Add(m.Corners.Count);
				m.FaceSize.Add(corners.Length);
				m.Corners.AddRange(corners);
			}

			foreach (int p in keptPoints)
			{
				m.Positions.Add(Positions[p]);
			}

			m.PointAttrs.CopyFrom(PointAttrs, keptPoints);
			m.FaceAttrs.CopyFrom(FaceAttrs, keptFaces);
			m.CornerAttrs.CopyFrom(CornerAttrs, keptCorners);
			return m;
		}

		/// Edges as pairs (a &lt; b) with the faces on each side; used by region extrusion and merging
		public Dictionary<(int, int), List<int>> Edges()
		{
			Dictionary<(int, int), List<int>> edges = new Dictionary<(int, int), List<int>>();
			for (int f = 0; f < FaceCount; f++)
			{
				int n = FaceSize[f];
				for (int i = 0; i < n; i++)
				{
					int a = Corner(f, i);
					int b = Corner(f, (i + 1) % n);
					(int, int) key = a < b ? (a, b) : (b, a);
					if (!edges.TryGetValue(key, out List<int> list))
					{
						edges[key] = list = new List<int>();
					}

					list.Add(f);
				}
			}

			return edges;
		}
	}

	public sealed class PointCloud
	{
		public readonly List<Vector3> Positions = new();
		public readonly AttributeSet Attrs = new();
		public int Count => Positions.Count;

		public int Add(Vector3 p)
		{
			Positions.Add(p);
			Attrs.Grow(1);
			return Positions.Count - 1;
		}

		public void Transform(Matrix4x4 m)
		{
			for (int i = 0; i < Positions.Count; i++)
			{
				Positions[i] = m.MultiplyPoint3x4(Positions[i]);
			}
		}

		public void Append(PointCloud other)
		{
			Positions.AddRange(other.Positions);
			Attrs.Append(other.Attrs, other.Count);
		}

		public PointCloud Clone()
		{
			PointCloud p = new PointCloud();
			p.Append(this);
			return p;
		}

		/// Many clouds one after another, in one pass
		public static PointCloud Concat(IList<PointCloud> parts)
		{
			PointCloud c = new PointCloud();
			List<(AttributeSet, int)> sets = new List<(AttributeSet, int)>(parts.Count);
			foreach (PointCloud p in parts)
			{
				c.Positions.AddRange(p.Positions);
				sets.Add((p.Attrs, p.Count));
			}

			c.Attrs.Concat(sets);
			return c;
		}
	}

	/// Poly curves: splines as runs of points, each open or cyclic. Radius and tilt are ordinary point attributes.
	public sealed class CurveData
	{
		public readonly List<Vector3> Positions = new();
		public readonly List<int> SplineStart = new();
		public readonly List<int> SplineSize = new();
		public readonly List<bool> Cyclic = new();
		public readonly AttributeSet PointAttrs = new();
		public readonly AttributeSet SplineAttrs = new();

		public int PointCount => Positions.Count;
		public int SplineCount => SplineStart.Count;

		public int AddSpline(IList<Vector3> points, bool cyclic)
		{
			SplineStart.Add(Positions.Count);
			SplineSize.Add(points.Count);
			Cyclic.Add(cyclic);
			Positions.AddRange(points);
			PointAttrs.Grow(points.Count);
			SplineAttrs.Grow(1);
			return SplineStart.Count - 1;
		}

		public Vector3 Point(int spline, int i) => Positions[SplineStart[spline] + i];

		public float Length(int spline)
		{
			int n = SplineSize[spline];
			float len = 0f;
			for (int i = 0; i + 1 < n; i++)
			{
				len += Vector3.Distance(Point(spline, i), Point(spline, i + 1));
			}

			if (Cyclic[spline] && n > 1)
			{
				len += Vector3.Distance(Point(spline, n - 1), Point(spline, 0));
			}

			return len;
		}

		public void Transform(Matrix4x4 m)
		{
			for (int i = 0; i < Positions.Count; i++)
			{
				Positions[i] = m.MultiplyPoint3x4(Positions[i]);
			}
		}

		public void Append(CurveData other)
		{
			int offset = Positions.Count;
			Positions.AddRange(other.Positions);
			for (int s = 0; s < other.SplineCount; s++)
			{
				SplineStart.Add(other.SplineStart[s] + offset);
				SplineSize.Add(other.SplineSize[s]);
				Cyclic.Add(other.Cyclic[s]);
			}

			PointAttrs.Append(other.PointAttrs, other.PointCount);
			SplineAttrs.Append(other.SplineAttrs, other.SplineCount);
		}

		public CurveData Clone()
		{
			CurveData c = new CurveData();
			c.Append(this);
			return c;
		}
	}

	/// What an instance points at: geometry made in the graph, a project mesh, or a prefab (left for the renderer
	/// to instantiate; it can't be realised into a mesh)
	public sealed class InstanceRef
	{
		public Geometry Geometry;
		public Mesh Mesh;
		public GameObject Prefab;

		/// Where the copies were placed and what they are, readably: the place of the node that placed them and the
		/// shape's name ("Farmland/Barns/Barn"), so built copies can be named and grouped by place (Majeric: "nice to
		/// know where an object came from"). Null for copies made without a name.
		public string Name;

		/// The graph that makes the shape (the Node Group's graph feeding Instance on Points, else the graph placing
		/// it), for opening it from the scene (GraphSource, InstancedCopies)
		public GeometryGraph Source;

		/// The same thing under another name and source (Pick Instance names what it picks where it places it)
		public InstanceRef Named(string name, GeometryGraph source) => new() { Geometry = Geometry, Mesh = Mesh, Prefab = Prefab, Name = name, Source = source };

		public Bounds Bounds()
		{
			if (Geometry != null)
			{
				return Geometry.Bounds();
			}

			if (Mesh != null)
			{
				return Mesh.bounds;
			}

			if (Prefab != null)
			{
				Renderer r = Prefab.GetComponentInChildren<Renderer>();
				if (r != null)
				{
					return r.localBounds;
				}
			}

			return new Bounds(Vector3.zero, Vector3.one);
		}

		public bool SameAs(InstanceRef o) => Geometry == o.Geometry && Mesh == o.Mesh && Prefab == o.Prefab && Name == o.Name && Source == o.Source;
	}

	public sealed class InstanceData
	{
		public readonly List<Matrix4x4> Transforms = new();
		public readonly List<int> RefIndex = new();
		public readonly List<InstanceRef> Refs = new();
		public readonly AttributeSet Attrs = new();
		public int Count => Transforms.Count;

		public int AddRef(InstanceRef r)
		{
			for (int i = 0; i < Refs.Count; i++)
			{
				if (Refs[i].SameAs(r))
				{
					return i;
				}
			}

			Refs.Add(r);
			return Refs.Count - 1;
		}

		public int Add(int refIndex, Matrix4x4 transform)
		{
			RefIndex.Add(refIndex);
			Transforms.Add(transform);
			Attrs.Grow(1);
			return Transforms.Count - 1;
		}

		public void Transform(Matrix4x4 m)
		{
			for (int i = 0; i < Transforms.Count; i++)
			{
				Transforms[i] = m * Transforms[i];
			}
		}

		public void Append(InstanceData other)
		{
			int[] map = new int[other.Refs.Count];
			for (int i = 0; i < map.Length; i++)
			{
				map[i] = AddRef(other.Refs[i]);
			}

			for (int i = 0; i < other.Count; i++)
			{
				RefIndex.Add(map[other.RefIndex[i]]);
				Transforms.Add(other.Transforms[i]);
			}

			Attrs.Append(other.Attrs, other.Count);
		}

		public InstanceData Clone()
		{
			InstanceData d = new InstanceData();
			d.Append(this);
			return d;
		}
	}
}
