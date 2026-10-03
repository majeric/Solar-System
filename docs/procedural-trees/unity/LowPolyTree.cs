using System;
using System.Collections.Generic;
using UnityEngine;

namespace Tutorial.Trees
{
	/// One piece of a tree's skeleton: a straight stick from Start to End, thick at the start and thinner at the
	/// end. A tree is a list of these. Level 0 is the trunk, 1 the branches off it, and so on; the last level's
	/// sticks are the twigs, and the canopy blobs hang on their ends.
	public struct Bone
	{
		public Vector3 Start, End;
		public float RadiusStart, RadiusEnd;
		public int Level;
		public int Parent;
		public bool Tip;

		public Vector3 Direction => (End - Start).normalized;
		public float Length => (End - Start).magnitude;
	}

	/// The numbers that describe a species. A cut-down Weber and Penn (1995): each level of branching has its
	/// own length ratio, count, angles and bend, and the tree is the same recursion applied level after level.
	[Serializable]
	public class TreeSettings
	{
		public int seed = 1;
		[Tooltip("Levels of branching: 1 is a bare trunk, 3 is trunk, branches, twigs")]
		[Range(1, 4)] public int levels = 3;
		[Tooltip("The trunk's length (m)")]
		public float length = 7;
		[Tooltip("Each level's length as a share of its parent's")]
		public float[] lengthRatio = { 1, 0.55f, 0.5f, 0.45f };
		[Tooltip("How many children each stick of a level grows")]
		public int[] branches = { 1, 6, 4, 3 };
		[Tooltip("Angle a child leaves its parent at (degrees), and how much that varies")]
		public float[] downAngle = { 0, 55, 45, 40 };
		public float downAngleVariation = 12;
		[Tooltip("Turn between one child and the next round the parent (degrees). 137.5 is the golden angle")]
		public float rotate = 137.5f;
		[Tooltip("How much a stick bends over its length (degrees)")]
		public float[] curve = { 8, 25, 35, 40 };
		[Tooltip("Straight pieces per stick; more is smoother and dearer")]
		public int segments = 4;
		[Tooltip("The share of the trunk left bare below the first branch")]
		[Range(0, 0.9f)] public float baseSize = 0.35f;
		[Tooltip("The trunk's radius as a share of its length")]
		public float radiusRatio = 0.035f;
		[Tooltip("Da Vinci: a child's radius is the parent's times (child length / parent length) to this power. 1 keeps the pipe area, higher thins the twigs")]
		public float ratioPower = 1.2f;
		[Tooltip("Growth pulled up (light) or down (weight): a direction and a strength per segment")]
		public Vector3 tropism = new(0, 0.15f, 0);
		[Tooltip("Faces round each stick. 5 reads as round in flat shading; 3 is fine for twigs")]
		[Range(3, 8)] public int sides = 5;
		[Tooltip("A canopy blob on each twig's end, this big (m) and this uneven")]
		public float canopyRadius = 1.1f;
		public float canopyVariation = 0.35f;
		[Tooltip("0: each blob face lit on its own (faceted). 1: normals point away from the crown's centre, so the whole crown shades as one soft ball")]
		[Range(0, 1)] public float canopySoftness = 0.6f;
		public Color wood = new(0.36f, 0.25f, 0.17f);
		public Color leaves = new(0.32f, 0.55f, 0.22f);

		/// The same species one level of detail coarser: no twigs, one bigger blob on each branch's end, a segment
		/// fewer per stick. About a quarter of the triangles, the same silhouette and colour, and past 150 m nobody
		/// can tell. Because the skeleton and the mesh are separate, a level of detail is just other numbers.
		public TreeSettings Coarser()
		{
			var c = (TreeSettings)MemberwiseClone();
			c.levels = Mathf.Max(1, levels - 1);
			c.segments = Mathf.Max(2, segments - 1);
			c.canopyRadius = canopyRadius * 1.9f;
			c.canopyVariation = canopyVariation * 0.5f;
			return c;
		}
	}

	/// Grows a skeleton from TreeSettings. Nothing here is a mesh: it is only positions and radii, which makes it
	/// cheap to run thousands of times and easy to test.
	public static class TreeSkeleton
	{
		public static List<Bone> Grow(TreeSettings s)
		{
			var bones = new List<Bone>();
			var rng = new System.Random(s.seed);
			GrowStick(bones, s, rng, 0, -1, Vector3.zero, Vector3.up, s.length, s.length * s.radiusRatio, s.length);
			return bones;
		}

		/// One stick of one level, as a run of straight segments, with its children hung along it. The recursion is
		/// the whole algorithm: a branch is a smaller trunk with a different set of numbers.
		private static void GrowStick(List<Bone> bones, TreeSettings s, System.Random rng, int level, int parent,
			Vector3 start, Vector3 direction, float length, float radius, float parentLength)
		{
			var lastLevel = level == s.levels - 1;
			var segmentLength = length / s.segments;
			var bendPerSegment = Get(s.curve, level) / s.segments;
			var radiusEnd = lastLevel ? radius * 0.2f : radius * 0.6f;
			var childCount = lastLevel ? 0 : Get(s.branches, level + 1);
			var childRatio = Get(s.lengthRatio, level + 1);
			var childRadius = radius * Mathf.Pow(childRatio, s.ratioPower);
			var bare = level == 0 ? s.baseSize : 0.1f;
			var rotation = (float)rng.NextDouble() * 360;

			// Any direction at right angles to the stick, for bending round and for hanging children
			var side = Vector3.Cross(direction, Mathf.Abs(direction.y) < 0.9f ? Vector3.up : Vector3.right).normalized;

			for (var k = 0; k < s.segments; k++)
			{
				// Bend: a little each segment, round a random sideways axis, then a pull along the tropism
				var bendAxis = Quaternion.AngleAxis((float)rng.NextDouble() * 360, direction) * side;
				direction = Quaternion.AngleAxis(bendPerSegment, bendAxis) * direction;
				direction = (direction + s.tropism).normalized;

				var end = start + direction * segmentLength;
				var t0 = (float)k / s.segments;
				var t1 = (float)(k + 1) / s.segments;
				bones.Add(new Bone
				{
					Start = start, End = end,
					RadiusStart = Mathf.Lerp(radius, radiusEnd, t0),
					RadiusEnd = Mathf.Lerp(radius, radiusEnd, t1),
					Level = level, Parent = parent, Tip = lastLevel && k == s.segments - 1,
				});
				var index = bones.Count - 1;

				// Children: the stick's share of them, spread along this segment above the bare part
				for (var c = 0; c < childCount; c++)
				{
					var along = bare + (1 - bare) * (c + 0.5f) / childCount;
					if (along < t0 || along >= t1) continue;
					var at = Vector3.Lerp(start, end, Mathf.InverseLerp(t0, t1, along));
					rotation += s.rotate;
					var down = Get(s.downAngle, level + 1) + ((float)rng.NextDouble() - 0.5f) * 2 * s.downAngleVariation;
					var around = Quaternion.AngleAxis(rotation, direction) * side;
					var childDirection = Quaternion.AngleAxis(down, Vector3.Cross(direction, around)) * direction;
					// Children near the tip are shorter, so the level's silhouette tapers
					var childLength = length * childRatio * Mathf.Lerp(1, 0.5f, Mathf.InverseLerp(bare, 1, along));
					GrowStick(bones, s, rng, level + 1, index, at, childDirection, childLength, childRadius, length);
				}

				start = end;
				parent = index;
			}
		}

		private static float Get(float[] values, int level) => values[Mathf.Min(level, values.Length - 1)];
		private static int Get(int[] values, int level) => values[Mathf.Min(level, values.Length - 1)];
	}

	/// Turns a skeleton into one flat-shaded, vertex-coloured mesh: a tapered tube per bone and a blob per twig.
	/// Every face has its own vertices, so the normals are hard and the polygons read as polygons: that is the
	/// low-poly look, and it costs nothing extra on the GPU.
	public static class TreeMesh
	{
		private static readonly List<Vector3> Vertices = new();
		private static readonly List<Vector3> Normals = new();
		private static readonly List<Color> Colours = new();
		private static readonly List<Vector2> Uvs = new();
		private static readonly List<int> Triangles = new();

		// For the wind shader: uv.x is 1 on leaves and 0 on wood, uv.y is height up the tree (0 root, 1 top)
		private static float _leaf, _height;

		public static Mesh Build(List<Bone> bones, TreeSettings s)
		{
			Vertices.Clear();
			Normals.Clear();
			Colours.Clear();
			Uvs.Clear();
			Triangles.Clear();
			var rng = new System.Random(s.seed * 7919 + 1);
			_height = 0.01f;
			foreach (var bone in bones) _height = Mathf.Max(_height, bone.End.y + (bone.Tip ? s.canopyRadius : 0));
			_leaf = 0;

			foreach (var bone in bones)
			{
				// Twigs are drawn with three sides: nobody can tell at that size
				Tube(bone, bone.Level >= 2 ? Math.Min(3, s.sides) : s.sides, s.wood);
			}

			// The crown's centre, for the soft normals: the average of the twig tips
			var crown = Vector3.zero;
			var tips = 0;
			foreach (var bone in bones)
			{
				if (!bone.Tip) continue;
				crown += bone.End;
				tips++;
			}

			if (tips > 0) crown /= tips;
			_leaf = 1;
			foreach (var bone in bones)
			{
				if (!bone.Tip) continue;
				var radius = s.canopyRadius * (1 + ((float)rng.NextDouble() - 0.5f) * 2 * s.canopyVariation);
				Blob(bone.End, radius, crown, s.canopySoftness, s.leaves, rng);
			}

			var mesh = new Mesh { name = "Low-poly tree" };
			mesh.indexFormat = Vertices.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
			mesh.SetVertices(Vertices);
			mesh.SetNormals(Normals);
			mesh.SetColors(Colours);
			mesh.SetUVs(0, Uvs);
			mesh.SetTriangles(Triangles, 0);
			mesh.RecalculateBounds();
			return mesh;
		}

		/// A tapered tube round a bone: sides quads, each with its own four vertices and a flat normal
		private static void Tube(Bone bone, int sides, Color colour)
		{
			var axis = bone.Direction;
			var side = Vector3.Cross(axis, Mathf.Abs(axis.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
			var other = Vector3.Cross(axis, side);
			for (var k = 0; k < sides; k++)
			{
				var a0 = 2 * Mathf.PI * k / sides;
				var a1 = 2 * Mathf.PI * (k + 1) / sides;
				var d0 = side * Mathf.Cos(a0) + other * Mathf.Sin(a0);
				var d1 = side * Mathf.Cos(a1) + other * Mathf.Sin(a1);
				Quad(bone.Start + d0 * bone.RadiusStart, bone.Start + d1 * bone.RadiusStart,
					bone.End + d1 * bone.RadiusEnd, bone.End + d0 * bone.RadiusEnd, (d0 + d1).normalized, colour);
			}
		}

		// An icosahedron: 12 vertices, 20 faces, the roundest thing 20 triangles can make
		private static readonly Vector3[] Ico = MakeIcosahedron();
		private static readonly int[] IcoFaces =
		{
			0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8,
			3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1,
		};

		private static Vector3[] MakeIcosahedron()
		{
			var t = (1 + Mathf.Sqrt(5)) / 2;
			var v = new[]
			{
				new Vector3(-1, t, 0), new Vector3(1, t, 0), new Vector3(-1, -t, 0), new Vector3(1, -t, 0),
				new Vector3(0, -1, t), new Vector3(0, 1, t), new Vector3(0, -1, -t), new Vector3(0, 1, -t),
				new Vector3(t, 0, -1), new Vector3(t, 0, 1), new Vector3(-t, 0, -1), new Vector3(-t, 0, 1),
			};
			for (var k = 0; k < v.Length; k++) v[k] = v[k].normalized;
			return v;
		}

		/// A canopy blob: an icosahedron squashed and turned at random, its faces flat. softness blends each face's
		/// own normal towards the direction out from the crown's centre (the "pillow" normals foliage is usually
		/// given), so the crown lights as one rounded mass instead of a bag of separately lit facets.
		private static void Blob(Vector3 centre, float radius, Vector3 crown, float softness, Color colour, System.Random rng)
		{
			var turn = Quaternion.Euler((float)rng.NextDouble() * 360, (float)rng.NextDouble() * 360, (float)rng.NextDouble() * 360);
			var squash = new Vector3(1 + (float)rng.NextDouble() * 0.3f, 0.75f + (float)rng.NextDouble() * 0.3f, 1 + (float)rng.NextDouble() * 0.3f);
			var points = new Vector3[12];
			for (var k = 0; k < 12; k++) points[k] = centre + turn * Vector3.Scale(Ico[k], squash) * radius;
			for (var f = 0; f < IcoFaces.Length; f += 3)
			{
				var p0 = points[IcoFaces[f]];
				var p1 = points[IcoFaces[f + 1]];
				var p2 = points[IcoFaces[f + 2]];
				var faceNormal = Vector3.Cross(p1 - p0, p2 - p0).normalized;
				var outward = ((p0 + p1 + p2) / 3 - crown).normalized;
				var normal = Vector3.Slerp(faceNormal, outward, softness);
				// Faces turned down are in the crown's own shade: a touch darker, which is what sells the volume
				var shade = Color.Lerp(colour * 0.8f, colour, Mathf.InverseLerp(-1, 1, faceNormal.y));
				shade.a = 1;
				Triangle(p0, p1, p2, normal, shade);
			}
		}

		private static void Quad(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, Vector3 normal, Color colour)
		{
			Triangle(p0, p1, p2, normal, colour);
			Triangle(p0, p2, p3, normal, colour);
		}

		private static void Triangle(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 normal, Color colour)
		{
			if (Vector3.Dot(Vector3.Cross(p1 - p0, p2 - p0), normal) < 0) (p1, p2) = (p2, p1);
			var k = Vertices.Count;
			Vertices.Add(p0);
			Vertices.Add(p1);
			Vertices.Add(p2);
			for (var n = 0; n < 3; n++)
			{
				Normals.Add(normal);
				Colours.Add(colour);
				Uvs.Add(new Vector2(_leaf, Vertices[k + n].y / _height));
			}

			Triangles.Add(k);
			Triangles.Add(k + 1);
			Triangles.Add(k + 2);
		}
	}

	/// Put this on an empty GameObject with a MeshFilter and a MeshRenderer (a material that shows vertex colours),
	/// change the numbers, and press Rebuild
	[ExecuteAlways]
	public class LowPolyTree : MonoBehaviour
	{
		public TreeSettings settings = new();
		[Tooltip("Grow the skeleton by space colonisation (SpaceColonisation.cs) instead of by the numbers above")]
		public bool colonise;
		public ColonisationSettings colonisation = new();

		public int Triangles { get; private set; }

		private void OnEnable() => Rebuild();

		[ContextMenu("Rebuild")]
		public void Rebuild()
		{
			var bones = colonise ? SpaceColonisation.Grow(colonisation, settings.seed) : TreeSkeleton.Grow(settings);
			var mesh = TreeMesh.Build(bones, settings);
			Triangles = (int)(mesh.GetIndexCount(0) / 3);
			var filter = GetComponent<MeshFilter>();
			if (!filter) filter = gameObject.AddComponent<MeshFilter>();
			if (filter.sharedMesh && filter.sharedMesh.name == mesh.name) DestroyImmediate(filter.sharedMesh);
			filter.sharedMesh = mesh;
		}
	}
}
