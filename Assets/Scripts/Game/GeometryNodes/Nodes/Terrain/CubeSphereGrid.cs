using UnityEngine;

namespace Heliopause.GeometryNodes
{
	/// A grid of cells over a sphere: a cube's six faces, each Resolution by Resolution, blown out onto the sphere with
	/// the equal-angle mapping (a cell's side is the same angle along each face's middle lines, so cells are within about
	/// a third of each other in size, not the plain cube's factor of five). Cells are numbered face by face, row by row:
	/// (face * Resolution + j) * Resolution + i. For maps baked over a whole planet (the wild's trees on Humble Abode).
	public static class CubeSphereGrid
	{
		public const int FaceCount = 6;

		/// Each face's outward middle and the directions its i and j run along
		private static readonly (Vector3 normal, Vector3 u, Vector3 v)[] Faces =
		{
			(Vector3.right, Vector3.back, Vector3.up),
			(Vector3.left, Vector3.forward, Vector3.up),
			(Vector3.up, Vector3.right, Vector3.back),
			(Vector3.down, Vector3.right, Vector3.forward),
			(Vector3.forward, Vector3.right, Vector3.up),
			(Vector3.back, Vector3.left, Vector3.up),
		};

		/// The cells a face needs across for cells of about cellSize metres on a sphere of radius
		public static int ResolutionFor(float radius, float cellSize) => Mathf.CeilToInt(radius * Mathf.PI / 2 / Mathf.Max(0.01f, cellSize));

		/// The unit direction through a point of a face, s and t from -1 to 1 across it
		public static Vector3 Direction(int face, float s, float t)
		{
			(Vector3 normal, Vector3 u, Vector3 v) = Faces[face];
			return (normal + u * Mathf.Tan(s * Mathf.PI / 4) + v * Mathf.Tan(t * Mathf.PI / 4)).normalized;
		}

		/// The unit direction through a cell's middle
		public static Vector3 CellDirection(int face, int i, int j, int resolution) =>
			Direction(face, (i + 0.5f) / resolution * 2 - 1, (j + 0.5f) / resolution * 2 - 1);

		/// The face a direction (need not be normalised) passes through, and where on it (s and t from -1 to 1)
		public static int Locate(Vector3 direction, out float s, out float t)
		{
			Vector3 a = new Vector3(Mathf.Abs(direction.x), Mathf.Abs(direction.y), Mathf.Abs(direction.z));
			int face = a.x >= a.y && a.x >= a.z ? (direction.x >= 0 ? 0 : 1) : a.y >= a.z ? (direction.y >= 0 ? 2 : 3) : direction.z >= 0 ? 4 : 5;
			(Vector3 normal, Vector3 u, Vector3 v) = Faces[face];
			float across = Vector3.Dot(direction, normal);
			s = Mathf.Atan(Vector3.Dot(direction, u) / across) / (Mathf.PI / 4);
			t = Mathf.Atan(Vector3.Dot(direction, v) / across) / (Mathf.PI / 4);
			return face;
		}

		/// The cell a direction falls in (its number, as the grid counts them)
		public static int Cell(Vector3 direction, int resolution, out int face, out int i, out int j)
		{
			face = Locate(direction, out float s, out float t);
			i = Mathf.Clamp(Mathf.FloorToInt((s + 1) / 2 * resolution), 0, resolution - 1);
			j = Mathf.Clamp(Mathf.FloorToInt((t + 1) / 2 * resolution), 0, resolution - 1);
			return (face * resolution + j) * resolution + i;
		}
	}
}
