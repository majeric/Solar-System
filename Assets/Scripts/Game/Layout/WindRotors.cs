using System.Collections.Generic;
using GeometryNodes;
using UnityEngine;
using UnityEngine.Rendering;

namespace Layout
{
	/// The wind turbines' rotors, turning (Majeric, 2026-12-01: "the windmills should turn"). A turbine's model is one
	/// mesh, from its graph or its bake; here its blades are taken out of it as a mesh of their own about the hub, so the
	/// tower stands still and the rotor is one more thing placed, whose turn is set each frame: a tile of its own kind near
	/// (as a solar flower's head is, SolarFlowers), an object of its own far off (CitySkyline). The blades are found by
	/// shape, not by name, so the graph's model and a baked one are split alike: the shells longer than BladeLeast that are
	/// not the tower. A model with no such shell is left whole and stands still, as before.
	/// The angle is a function of the turbine's place in the plan and the game's clock alone (Angle), so the near rotor and
	/// its far stand-in are at the same turn when one takes over from the other
	public class WindRotors
	{
		/// A shell this long is a blade (m, in the model's own size), unless it stands on the model's axis from the ground
		private const float BladeLeast = 10;

		/// The country's turbine turns at this rate (degrees a second: 10 turns a minute); a smaller one faster, by its
		/// size, as its blades' tips go about as fast, up to Fastest
		private const float Rate = 60, Fastest = 300;

		private class Rotor
		{
			public int cell;
			public LayoutTiles.Placed placed;
			public Vector3 hub;
			public Quaternion rest;
			public float scale, phase, rate;
		}

		private sealed class Halves
		{
			public Mesh still, rotor;
			public Vector3 hub;
		}

		private static readonly Dictionary<Mesh, Halves> Split = new Dictionary<Mesh, Halves>();

		private readonly List<Rotor> rotors = new List<Rotor>();
		private readonly Dictionary<string, (int kit, Vector3 hub)> kinds = new Dictionary<string, (int kit, Vector3 hub)>();

		/// Whether a feature is a wind turbine: the energy gardens', the meadows' and the yards', or a settlement's hero
		public static bool Is(CellFeature feature) =>
			feature.kind == CellFeatureKind.WindTurbine || feature.kind == CellFeatureKind.Hero && (HeroForm)feature.species == HeroForm.WindTurbine;

		/// Where a turbine's rotor starts in its turn (degrees), by its place in its cell's plan
		public static float Phase(CellFeature feature) => Mathf.Repeat(feature.at.x * 0.137f + feature.at.y * 0.291f, 1) * 360;

		/// How fast a turbine of a size turns (degrees a second)
		public static float RateOf(float scale) => Mathf.Min(Rate / Mathf.Max(scale > 0 ? scale : 1, 0.01f), Fastest);

		/// A rotor's turn now (degrees), by the game's clock: it stops with the game
		public static float Angle(float phase, float rate) => Mathf.Repeat(phase + rate * Time.time, 360);

		/// A turbine's model taken apart, in place: its meshes left without their blades, and the blades returned as a model
		/// about the hub, with where the hub is in the turbine's own space. Null where it has no blades to take
		public static GeometryOutput Take(GeometryOutput output, out Vector3 hub)
		{
			hub = Vector3.zero;
			if (output == null)
			{
				return null;
			}
			GeometryOutput rotor = new GeometryOutput();
			bool found = false;
			found |= Take(output.Meshes, rotor.Meshes, ref hub);
			foreach ((string _, List<GeometryOutput.MeshPart> meshes) in output.Parts)
			{
				found |= Take(meshes, rotor.Meshes, ref hub);
			}
			foreach ((string _, List<GeometryOutput.MeshPart> meshes, GeometryGraph _) in output.Objects)
			{
				found |= Take(meshes, rotor.Meshes, ref hub);
			}
			return found ? rotor : null;
		}

		/// (the hub is the nearest level's: the first part split)
		private static bool Take(List<GeometryOutput.MeshPart> parts, List<GeometryOutput.MeshPart> rotor, ref Vector3 hub)
		{
			bool found = false;
			for (int p = 0; p < parts.Count; p++)
			{
				GeometryOutput.MeshPart part = parts[p];
				if (!Take(part.Mesh, out Mesh still, out Mesh blades, out Vector3 at))
				{
					continue;
				}
				if (!found && rotor.Count == 0)
				{
					hub = at;
				}
				found = true;
				GeometryOutput.MeshPart turning = part;
				// (every level's blades about the one hub, whatever its own came to)
				turning.Mesh = at == hub ? blades : Moved(blades, at - hub);
				rotor.Add(turning);
				part.Mesh = still;
				parts[p] = part;
			}
			return found;
		}

		private static Mesh Moved(Mesh mesh, Vector3 by)
		{
			Mesh moved = Object.Instantiate(mesh);
			moved.name = mesh.name;
			Vector3[] vertices = moved.vertices;
			for (int v = 0; v < vertices.Length; v++)
			{
				vertices[v] += by;
			}
			moved.vertices = vertices;
			moved.RecalculateBounds();
			return moved;
		}

		/// A turbine's mesh as two: what stands still, and its blades about the hub (their own space: the hub at nought, the
		/// rotor's axis z). Each keeps the whole's submeshes, so the same materials draw them. Made once for a mesh. False
		/// where the mesh can't be read or has no blades
		public static bool Take(Mesh whole, out Mesh still, out Mesh rotor, out Vector3 hub)
		{
			still = rotor = null;
			hub = Vector3.zero;
			if (!whole || !whole.isReadable || whole.vertexCount == 0)
			{
				return false;
			}
			if (!Split.TryGetValue(whole, out Halves halves))
			{
				Split[whole] = halves = Halve(whole);
			}
			if (halves == null)
			{
				return false;
			}
			still = halves.still;
			rotor = halves.rotor;
			hub = halves.hub;
			return true;
		}

		private static Halves Halve(Mesh whole)
		{
			Vector3[] vertices = whole.vertices;
			int count = vertices.Length;

			// Shells: vertices at one place are one (the models are flat shaded, a face its own vertices), and a triangle
			// joins its three
			int[] shell = new int[count];
			Dictionary<Vector3Int, int> places = new Dictionary<Vector3Int, int>();
			for (int v = 0; v < count; v++)
			{
				Vector3Int place = new Vector3Int(Mathf.RoundToInt(vertices[v].x * 1000), Mathf.RoundToInt(vertices[v].y * 1000), Mathf.RoundToInt(vertices[v].z * 1000));
				if (places.TryGetValue(place, out int first))
				{
					shell[v] = first;
				}
				else
				{
					places[place] = v;
					shell[v] = v;
				}
			}
			int[][] triangles = new int[whole.subMeshCount][];
			for (int s = 0; s < triangles.Length; s++)
			{
				triangles[s] = whole.GetTriangles(s);
				for (int t = 0; t < triangles[s].Length; t += 3)
				{
					Join(shell, triangles[s][t], triangles[s][t + 1]);
					Join(shell, triangles[s][t], triangles[s][t + 2]);
				}
			}

			Dictionary<int, Bounds> bounds = new Dictionary<int, Bounds>();
			Dictionary<int, (Vector3 sum, int count)> middles = new Dictionary<int, (Vector3, int)>();
			for (int v = 0; v < count; v++)
			{
				int root = Root(shell, v);
				if (bounds.TryGetValue(root, out Bounds box))
				{
					box.Encapsulate(vertices[v]);
					bounds[root] = box;
					middles[root] = (middles[root].sum + vertices[v], middles[root].count + 1);
				}
				else
				{
					bounds[root] = new Bounds(vertices[v], Vector3.zero);
					middles[root] = (vertices[v], 1);
				}
			}

			// A blade: a long shell that is not the tower (which stands on the model's axis, from the ground up)
			HashSet<int> blades = new HashSet<int>();
			Vector3 hub = Vector3.zero;
			foreach (KeyValuePair<int, Bounds> pair in bounds)
			{
				Vector3 size = pair.Value.size, middle = middles[pair.Key].sum / middles[pair.Key].count;
				bool tower = Mathf.Abs(middle.x) < 0.5f && Mathf.Abs(middle.z) < 0.5f && pair.Value.min.y < 2;
				if (Mathf.Max(size.x, size.y, size.z) >= BladeLeast && !tower)
				{
					blades.Add(pair.Key);
					hub += middle;
				}
			}
			if (blades.Count == 0)
			{
				return null;
			}
			// (blades set evenly round the hub: the middle of their middles is on its axis)
			hub /= blades.Count;

			bool[] turns = new bool[count];
			for (int v = 0; v < count; v++)
			{
				turns[v] = blades.Contains(Root(shell, v));
			}
			return new Halves
			{
				hub = hub,
				still = Part(whole, vertices, triangles, turns, false, Vector3.zero, whole.name),
				rotor = Part(whole, vertices, triangles, turns, true, hub, whole.name + " Rotor"),
			};
		}

		private static int Root(int[] shell, int v)
		{
			while (shell[v] != v)
			{
				shell[v] = shell[shell[v]];
				v = shell[v];
			}
			return v;
		}

		private static void Join(int[] shell, int a, int b)
		{
			int ra = Root(shell, a), rb = Root(shell, b);
			if (ra != rb)
			{
				shell[rb] = ra;
			}
		}

		/// The vertices of a mesh that turn, or those that don't, as a mesh with the whole's submeshes and what its
		/// vertices carry, about a point
		private static Mesh Part(Mesh whole, Vector3[] vertices, int[][] triangles, bool[] turns, bool turning, Vector3 about, string name)
		{
			int[] to = new int[vertices.Length];
			List<int> from = new List<int>();
			for (int v = 0; v < vertices.Length; v++)
			{
				to[v] = -1;
				if (turns[v] == turning)
				{
					to[v] = from.Count;
					from.Add(v);
				}
			}
			Mesh part = new Mesh { name = name, hideFlags = HideFlags.DontSave, indexFormat = from.Count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
			Vector3[] kept = new Vector3[from.Count];
			for (int i = 0; i < kept.Length; i++)
			{
				kept[i] = vertices[from[i]] - about;
			}
			part.vertices = kept;
			if (whole.HasVertexAttribute(VertexAttribute.Normal))
			{
				part.normals = Kept(whole.normals, from);
			}
			if (whole.HasVertexAttribute(VertexAttribute.Tangent))
			{
				part.tangents = Kept(whole.tangents, from);
			}
			if (whole.HasVertexAttribute(VertexAttribute.Color))
			{
				part.colors32 = Kept(whole.colors32, from);
			}
			List<Vector4> uvs = new List<Vector4>();
			for (int channel = 0; channel < 4; channel++)
			{
				if (whole.HasVertexAttribute(VertexAttribute.TexCoord0 + channel))
				{
					whole.GetUVs(channel, uvs);
					part.SetUVs(channel, Kept(uvs.ToArray(), from));
				}
			}
			part.subMeshCount = triangles.Length;
			for (int s = 0; s < triangles.Length; s++)
			{
				List<int> own = new List<int>();
				for (int t = 0; t < triangles[s].Length; t += 3)
				{
					if (turns[triangles[s][t]] == turning)
					{
						own.Add(to[triangles[s][t]]);
						own.Add(to[triangles[s][t + 1]]);
						own.Add(to[triangles[s][t + 2]]);
					}
				}
				part.SetTriangles(own, s, false);
			}
			part.RecalculateBounds();
			return part;
		}

		private static T[] Kept<T>(T[] all, List<int> from)
		{
			T[] kept = new T[from.Count];
			for (int i = 0; i < kept.Length; i++)
			{
				kept[i] = all[from[i]];
			}
			return kept;
		}

		/// A turbine's kind told of its rotor's: the tiles' kind the blades are, and the hub in the turbine's own space
		public void Know(string key, int kit, Vector3 hub)
		{
			kinds[key] = (kit, hub);
		}

		/// The rotor's kind for a turbine's, where it has one
		public bool Knows(string key, out int kit) => (kit = kinds.TryGetValue(key, out (int kit, Vector3 hub) kind) ? kind.kit : -1) >= 0;

		/// Where a turbine's rotor starts: a turbine standing at a place, turned and of a size, in the tiles' space
		public Matrix4x4 Start(string key, CellFeature feature, Vector3 at, Quaternion turned, float scale)
		{
			Vector3 hub = kinds[key].hub;
			return Matrix4x4.TRS(at + turned * (hub * scale), turned * Quaternion.AngleAxis(Angle(Phase(feature), RateOf(feature.scale)), Vector3.forward), Vector3.one * scale);
		}

		/// Takes on a rotor already placed (by Start), to turn from now on
		public void Add(int cell, LayoutTiles.Placed placed, string key, CellFeature feature, Vector3 at, Quaternion turned, float scale)
		{
			if (placed == null)
			{
				return;
			}
			rotors.Add(new Rotor
			{
				cell = cell, placed = placed, hub = at + turned * (kinds[key].hub * scale), rest = turned, scale = scale,
				phase = Phase(feature), rate = RateOf(feature.scale),
			});
		}

		public void Remove(int cell)
		{
			rotors.RemoveAll(rotor => rotor.cell == cell);
		}

		public void Clear()
		{
			rotors.Clear();
			kinds.Clear();
		}

		/// Sets every rotor's turn for this frame
		public void Turn()
		{
			for (int r = rotors.Count - 1; r >= 0; r--)
			{
				Rotor rotor = rotors[r];
				// (its tile taken away by itself, with its entry of the cell: LayoutTiles.Remove)
				if (rotor.placed.group == null)
				{
					rotors.RemoveAt(r);
					continue;
				}
				rotor.placed.local =Matrix4x4.TRS(rotor.hub, rotor.rest * Quaternion.AngleAxis(Angle(rotor.phase, rotor.rate), Vector3.forward), Vector3.one * rotor.scale);
			}
		}
	}
}
