using System.Collections.Generic;
using UnityEngine;

/// Holes in a planet's own terrain, where something finer takes over the ground (Humble Abode's pilot town, later its
/// corridors). Opt-in: a planet with no hole registered is never touched. The planet's generator leaves out the
/// triangles of its near mesh (LOD0) and its collider whose centres fall inside a hole; whoever registered the hole
/// fills it with its own ground, reaching past the hole's edge by at least one coarse triangle so no gap shows.
///
/// A hole is a rectangle on the sphere in gnomonic coordinates about a centre direction: a direction d is at
/// (x, y) = (d.east, d.north) / (d.centre), in the planet's own space, and inside when x and y are in their ranges
/// (unitless: metres over the planet's radius).
public static class TerrainHoles
{
	public class Hole
	{
		public Vector3 centre, east, north;
		public Vector2 x, y;   // min, max

		/// Optional: of the triangles whose centres fall in the rectangle, only those this accepts, given the centre as
		/// the cut has it (the sum of the triangle's three vertices in the generator's unit space, unnormalised); the
		/// rectangle then only bounds the hole. A world layout cell's hole (Layout.LayoutCellGround) is exactly the
		/// triangles whose centres lie in the cell. Called on worker threads
		public System.Func<Vector3, bool> Only;

		/// Cut from the colliders only: the drawing hides these triangles itself (the fine ground's cells, hidden on the
		/// GPU by PlanetRenderTiles.HideCells, so moving them re-meshes no terrain tile)
		public bool CollidersOnly;

		public bool Contains(Vector3 direction)
		{
			float c = Vector3.Dot(direction, centre);
			if (c <= 0)
			{
				return false;
			}
			float u = Vector3.Dot(direction, east) / c;
			float v = Vector3.Dot(direction, north) / c;
			return u >= x.x && u <= x.y && v >= y.x && v <= y.y && (Only == null || Only(direction));
		}
	}

	private static readonly Dictionary<CelestialBody, List<Hole>> Holes = new();

	/// Raised when a body's holes change, so its generator can cut them
	public static event System.Action<CelestialBody> Changed;

	public static IReadOnlyList<Hole> For(CelestialBody body) =>
		body && Holes.TryGetValue(body, out List<Hole> list) ? list : System.Array.Empty<Hole>();

	public static void Add(CelestialBody body, Hole hole)
	{
		if (!Holes.TryGetValue(body, out List<Hole> list))
		{
			Holes[body] = list = new List<Hole>();
		}
		list.Add(hole);
		Changed?.Invoke(body);
	}

	public static void Remove(CelestialBody body, Hole hole)
	{
		if (body && Holes.TryGetValue(body, out List<Hole> list) && list.Remove(hole))
		{
			Changed?.Invoke(body);
		}
	}

	/// Several holes at once (a settlement's patches), so the planet cuts its meshes once, not once per hole
	public static void AddRange(CelestialBody body, IEnumerable<Hole> holes)
	{
		if (!Holes.TryGetValue(body, out List<Hole> list))
		{
			Holes[body] = list = new List<Hole>();
		}
		int count = list.Count;
		list.AddRange(holes);
		if (list.Count != count)
		{
			Changed?.Invoke(body);
		}
	}

	public static void RemoveRange(CelestialBody body, IEnumerable<Hole> holes)
	{
		if (!body || !Holes.TryGetValue(body, out List<Hole> list))
		{
			return;
		}
		bool removed = false;
		foreach (Hole hole in holes)
		{
			removed |= list.Remove(hole);
		}
		if (removed)
		{
			Changed?.Invoke(body);
		}
	}

	/// Some holes in and others out as one change, so the body's ground is cut once (as two changes, the second came
	/// while the first was being cut and the whole cut was done again)
	public static void Replace(CelestialBody body, IEnumerable<Hole> add, IEnumerable<Hole> remove)
	{
		if (!body)
		{
			return;
		}
		if (!Holes.TryGetValue(body, out List<Hole> list))
		{
			Holes[body] = list = new List<Hole>();
		}
		bool changed = false;
		foreach (Hole hole in remove)
		{
			changed |= list.Remove(hole);
		}
		int count = list.Count;
		list.AddRange(add);
		if (changed || list.Count != count)
		{
			Changed?.Invoke(body);
		}
	}

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void Reset()
	{
		Holes.Clear();
		Changed = null;
	}
}
