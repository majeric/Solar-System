using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// The navigation hologram's lines, built into one mesh: each polyline is a strip of two vertices per point, both at
/// the point, with the line's direction in the normal and the side (-1 or +1) and half width in the UVs. The shader
/// (NavHologram.shader) pushes the two apart across the line, square to the camera, so the lines keep their width
/// from any angle as the hologram turns, without rebuilding the mesh.
public class NavHologramLines
{
	public readonly Mesh Mesh;
	private readonly List<Vector3> _positions = new();
	private readonly List<Vector3> _directions = new();
	private readonly List<Vector4> _uvs = new();
	private readonly List<Color> _colours = new();
	private readonly List<int> _indices = new();

	public NavHologramLines(string name)
	{
		Mesh = new Mesh { name = name, indexFormat = IndexFormat.UInt32 };
		Mesh.MarkDynamic();
	}

	public int VertexCount => _positions.Count;

	public void Clear()
	{
		_positions.Clear();
		_directions.Clear();
		_uvs.Clear();
		_colours.Clear();
		_indices.Clear();
	}

	/// A line through the points, broken wherever a point is NaN (off the display). Each point takes its own colour
	/// if colours are given, else the one colour
	public void Polyline(List<Vector3> points, List<Color> colours, Color colour, float halfWidth)
	{
		var start = 0;
		for (var i = 0; i <= points.Count; i++)
		{
			if (i < points.Count && !float.IsNaN(points[i].x))
			{
				continue;
			}
			if (i - start >= 2)
			{
				Run(points, colours, colour, halfWidth, start, i);
			}
			start = i + 1;
		}
	}

	/// A closed circle in a plane through the centre, spanned by u and v (unit vectors)
	public void Circle(Vector3 centre, float radius, Vector3 u, Vector3 v, Color colour, float halfWidth, int segments = 96)
	{
		var first = _positions.Count;
		for (var i = 0; i <= segments; i++)
		{
			var a = i * Mathf.PI * 2 / segments;
			var direction = -Mathf.Sin(a) * u + Mathf.Cos(a) * v;
			AddPair(centre + radius * (Mathf.Cos(a) * u + Mathf.Sin(a) * v), direction, colour, halfWidth);
			if (i > 0)
			{
				AddQuad(first + (i - 1) * 2);
			}
		}
	}

	/// A straight line from a to b
	public void Segment(Vector3 a, Vector3 b, Color colour, float halfWidth)
	{
		var direction = b - a;
		if (direction.sqrMagnitude < 1e-14f)
		{
			return;
		}
		var first = _positions.Count;
		AddPair(a, direction, colour, halfWidth);
		AddPair(b, direction, colour, halfWidth);
		AddQuad(first);
	}

	public void Apply(Bounds bounds)
	{
		Mesh.Clear();
		Mesh.SetVertices(_positions);
		Mesh.SetNormals(_directions);
		Mesh.SetUVs(0, _uvs);
		Mesh.SetColors(_colours);
		Mesh.SetIndices(_indices, MeshTopology.Triangles, 0, false);
		// The shader moves the vertices: bounds round the whole display, so the mesh isn't culled
		Mesh.bounds = bounds;
	}

	private void Run(List<Vector3> points, List<Color> colours, Color colour, float halfWidth, int start, int end)
	{
		var first = _positions.Count;
		for (var i = start; i < end; i++)
		{
			// Along the line at each point: from the point before to the point after, so neighbouring segments share
			// their joints' vertices (no gaps or doubled overlaps at the bends)
			var direction = points[Mathf.Min(i + 1, end - 1)] - points[Mathf.Max(i - 1, start)];
			AddPair(points[i], direction, colours != null ? colours[i] : colour, halfWidth);
			if (i > start)
			{
				AddQuad(first + (i - start - 1) * 2);
			}
		}
	}

	private void AddPair(Vector3 at, Vector3 direction, Color colour, float halfWidth)
	{
		if (direction.sqrMagnitude < 1e-14f)
		{
			direction = Vector3.right;
		}
		direction.Normalize();
		for (var side = -1; side <= 1; side += 2)
		{
			_positions.Add(at);
			_directions.Add(direction);
			_uvs.Add(new Vector4(side, halfWidth, 0, 1));
			_colours.Add(colour);
		}
	}

	/// Two triangles between the pair at first and the next pair
	private void AddQuad(int first)
	{
		_indices.Add(first);
		_indices.Add(first + 2);
		_indices.Add(first + 1);
		_indices.Add(first + 1);
		_indices.Add(first + 2);
		_indices.Add(first + 3);
	}
}
