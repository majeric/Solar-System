using System.Collections.Generic;
using UnityEngine;
using GeometryNodes;

namespace Heliopause.GeometryNodes
{
	/// Sets loose pieces (garden props, posts, beds, walls, shrubs) on uneven ground one by one, as Foundation does for a
	/// building (to-do gn-foundations-grounded: "quite a bit of floating"). A piece is a run of mesh parts that touch
	/// (a barrel's hoops and staves, a bench's legs and seat). Each is moved up or down so its foot sits on the highest
	/// ground under it, then its foot's points are pulled down to the ground under each (less Sink), so on a slope a
	/// wall or a barrel reaches down on its low side instead of hanging over the ground. The ground is a mesh (Ground) or, with none, the scene's colliders along the
	/// graph's down, as Foundation reads it. Pieces with no ground under them stay where they are; box colliders and
	/// lamps over a piece move with it. Mode Reach Down never lifts: it only pulls feet down, for pieces fixed to a
	/// building (a pergola at its door, a sail tied to its wall) and for a whole building's leftovers (posts, steps,
	/// shrubs) after its Foundation; a piece standing on one point (a shrub's ball) is lowered whole instead of drawn
	/// into a spike, and a piece whose foot is more than Max Reach over the ground (a roof's planting, an overhang)
	/// is left where it is. Instances and points are set one by one by their origin (scattered shrubs in a bed).
	[GeoNode("Building/Settle on Ground")]
	public class SettleOnGroundNode : GeoNode
	{
		public override void Define()
		{
			Setting("Mode", "Settle", "Settle", "Reach Down");
			InGeometry();
			InGeometry("Ground");
			InFloat("Ray Height", 100);
			InInt("Layer Mask", -1);
			InFloat("Sink", 0.05f);
			InFloat("Max Reach", 2);
			OutGeometry();
		}

		public override void Run(NodeContext ctx)
		{
			var g = ctx.Geometry();
			var m = g.Mesh;
			var ground = ctx.GeometryRead("Ground");
			ProximityTree tree = null;
			if (ground.Mesh != null && ground.Mesh.FaceCount > 0)
			{
				var prims = new ProximityPrimitives();
				prims.AddFaces(ground.Mesh);
				tree = new ProximityTree(prims);
			}

			var toWorld = ctx.Evaluator?.LocalToWorld ?? Matrix4x4.identity;
			var toLocal = toWorld.inverse;
			var rayHeight = Mathf.Max(0.1f, ctx.Float("Ray Height"));
			var mask = ctx.Int("Layer Mask");
			var sink = ctx.Float("Sink");
			var reachOnly = ctx.Setting("Mode") == "Reach Down";
			var maxReach = ctx.Float("Max Reach");
			bool Height(Vector3 p, out float y) => FoundationNode.Ground(new Vector2(p.x, p.z), rayHeight, tree, toWorld, toLocal, mask, out y);

			// Instances and points one by one, by their origins
			float? Origin(Vector3 p)
			{
				if (!Height(p, out var y) || reachOnly && p.y - y > maxReach)
				{
					return null;
				}
				return reachOnly ? Mathf.Min(p.y, y - sink) : y - sink;
			}

			if (g.Instances != null)
			{
				for (var i = 0; i < g.Instances.Count; i++)
				{
					var t = g.Instances.Transforms[i];
					var p = (Vector3)t.GetColumn(3);
					if (Origin(p) is not { } y)
					{
						continue;
					}
					t.m13 = y;
					g.Instances.Transforms[i] = t;
				}
			}

			if (g.Points != null)
			{
				for (var i = 0; i < g.Points.Count; i++)
				{
					if (Origin(g.Points.Positions[i]) is { } y)
					{
						g.Points.Positions[i] = new Vector3(g.Points.Positions[i].x, y, g.Points.Positions[i].z);
					}
				}
			}

			if (m == null || m.FaceCount == 0)
			{
				ctx.Set("Geometry", g);
				return;
			}

			var pieces = Pieces(m);
			var heights = new Dictionary<Vector3Int, float>();
			var moves = new List<(Bounds plan, float shift)>();
			foreach (var points in pieces)
			{
				var bottom = float.MaxValue;
				var min = new Vector2(float.MaxValue, float.MaxValue);
				var max = new Vector2(float.MinValue, float.MinValue);
				foreach (var i in points)
				{
					var p = m.Positions[i];
					bottom = Mathf.Min(bottom, p.y);
					min = Vector2.Min(min, new Vector2(p.x, p.z));
					max = Vector2.Max(max, new Vector2(p.x, p.z));
				}

				// The highest and lowest ground under the piece: its plan's corners and middle, and every point of its foot
				var high = float.MinValue;
				var low = float.MaxValue;
				var feet = new List<(int point, float ground)>();
				var footSpots = new HashSet<Vector3Int>();
				foreach (var c in new[] { min, max, new Vector2(min.x, max.y), new Vector2(max.x, min.y), (min + max) / 2 })
				{
					if (!Height(new Vector3(c.x, 0, c.y), out var y))
					{
						continue;
					}
					high = Mathf.Max(high, y);
					low = Mathf.Min(low, y);
				}

				foreach (var i in points)
				{
					var p = m.Positions[i];
					if (p.y > bottom + 0.01f)
					{
						continue;
					}
					var key = Key(p);
					if (!heights.TryGetValue(key, out var y))
					{
						heights[key] = y = Height(p, out var h) ? h : float.NaN;
					}
					if (float.IsNaN(y))
					{
						continue;
					}
					high = Mathf.Max(high, y);
					low = Mathf.Min(low, y);
					feet.Add((i, y));
					footSpots.Add(key);
				}

				if (high == float.MinValue || reachOnly && bottom - low > maxReach)
				{
					continue;
				}
				var shift = reachOnly ? 0 : high - sink - bottom;
				// Standing on a point: lowered whole onto the lowest ground under it, never lifted
				if (reachOnly && footSpots.Count < 3)
				{
					shift = Mathf.Min(0, low - sink - bottom);
				}
				foreach (var i in points)
				{
					m.Positions[i] += Vector3.up * shift;
				}
				if (!reachOnly || footSpots.Count >= 3)
				{
					foreach (var (i, y) in feet)
					{
						var p = m.Positions[i];
						p.y = Mathf.Min(p.y, y - sink);
						m.Positions[i] = p;
					}
				}

				var centre = new Vector3((min.x + max.x) / 2, 0, (min.y + max.y) / 2);
				moves.Add((new Bounds(centre, new Vector3(max.x - min.x + 0.1f, 1e6f, max.y - min.y + 0.1f)), shift));
			}

			// Colliders and lamps whose middle stands over a piece go with it
			for (var c = 0; c < g.Colliders.Count; c++)
			{
				// Every collider kind keeps its placement in a Transform field (ColliderData<T>); a box its centre too
				if (g.Colliders[c].GetType().GetField("Transform")?.GetValue(g.Colliders[c]) is not Matrix4x4 placed)
				{
					continue;
				}
				var middle = g.Colliders[c] is BoxColliderData box ? box.Centre : Vector3.zero;
				var shift = ShiftAt(moves, placed.MultiplyPoint3x4(middle));
				if (shift != 0)
				{
					g.Colliders[c] = g.Colliders[c].Transformed(Matrix4x4.Translate(Vector3.up * shift));
				}
			}

			for (var l = 0; l < g.Lights.Count; l++)
			{
				var light = g.Lights[l];
				var shift = ShiftAt(moves, light.Position);
				if (shift != 0)
				{
					g.Lights[l] = light.Transformed(Matrix4x4.Translate(Vector3.up * shift));
				}
			}

			ctx.Set("Geometry", g);
		}

		private static float ShiftAt(List<(Bounds plan, float shift)> moves, Vector3 p)
		{
			foreach (var (plan, shift) in moves)
			{
				if (plan.Contains(new Vector3(p.x, 0, p.z)))
				{
					return shift;
				}
			}
			return 0;
		}

		private static Vector3Int Key(Vector3 p) => new(Mathf.RoundToInt(p.x * 1000), Mathf.RoundToInt(p.y * 1000), Mathf.RoundToInt(p.z * 1000));

		/// The mesh's pieces as lists of point indices: faces joined through shared points (and points at the same
		/// place, as flat-shaded writers repeat them), then parts whose boxes touch joined into one piece (a barrel's
		/// hoops round its staves, a bench's legs under its seat). Boxes are matched through a grid of cells, so a
		/// building's thousands of faces stay quick.
		public static List<List<int>> Pieces(MeshData m)
		{
			var parent = new int[m.Positions.Count];
			for (var i = 0; i < parent.Length; i++)
			{
				parent[i] = i;
			}
			int Find(int i)
			{
				while (parent[i] != i)
				{
					i = parent[i] = parent[parent[i]];
				}
				return i;
			}

			void Union(int a, int b)
			{
				a = Find(a);
				b = Find(b);
				if (a != b)
				{
					parent[b] = a;
				}
			}

			var at = new Dictionary<Vector3Int, int>();
			for (var i = 0; i < parent.Length; i++)
			{
				var key = Key(m.Positions[i]);
				if (at.TryGetValue(key, out var first))
				{
					Union(first, i);
				}
				else
				{
					at[key] = i;
				}
			}

			var used = new bool[parent.Length];
			for (var f = 0; f < m.FaceCount; f++)
			{
				var s = m.FaceStart[f];
				for (var k = 0; k < m.FaceSize[f]; k++)
				{
					used[m.Corners[s + k]] = true;
					Union(m.Corners[s], m.Corners[s + k]);
				}
			}

			var byRoot = new Dictionary<int, int>();
			var islands = new List<List<int>>();
			var boxes = new List<Bounds>();
			for (var i = 0; i < parent.Length; i++)
			{
				if (!used[i])
				{
					continue;
				}
				var r = Find(i);
				if (!byRoot.TryGetValue(r, out var index))
				{
					byRoot[r] = index = islands.Count;
					islands.Add(new List<int>());
					boxes.Add(new Bounds(m.Positions[i], Vector3.zero));
				}

				islands[index].Add(i);
				var box = boxes[index];
				box.Encapsulate(m.Positions[i]);
				boxes[index] = box;
			}

			// Parts whose boxes touch are one piece
			var group = new int[islands.Count];
			for (var i = 0; i < group.Length; i++)
			{
				group[i] = i;
			}
			int Root(int i)
			{
				while (group[i] != i)
				{
					i = group[i] = group[group[i]];
				}
				return i;
			}

			const float touch = 0.02f, cell = 2;
			var cells = new Dictionary<Vector3Int, List<int>>();
			for (var i = 0; i < islands.Count; i++)
			{
				var box = boxes[i];
				box.Expand(touch);
				boxes[i] = box;
				var lo = Vector3Int.FloorToInt(box.min / cell);
				var hi = Vector3Int.FloorToInt(box.max / cell);
				for (var x = lo.x; x <= hi.x; x++)
				{
					for (var y = lo.y; y <= hi.y; y++)
				{
					for (var z = lo.z; z <= hi.z; z++)
				{
					var c = new Vector3Int(x, y, z);
					if (!cells.TryGetValue(c, out var list))
					{
						cells[c] = list = new List<int>();
					}
					foreach (var j in list)
					{
						if (Root(j) == Root(i) || !boxes[j].Intersects(box))
						{
							continue;
						}
						group[Root(i)] = Root(j);
					}

					list.Add(i);
				}
				}
				}
			}

			var pieces = new Dictionary<int, List<int>>();
			for (var i = 0; i < islands.Count; i++)
			{
				var r = Root(i);
				if (!pieces.TryGetValue(r, out var list))
				{
					pieces[r] = list = new List<int>();
				}
				list.AddRange(islands[i]);
			}

			return new List<List<int>>(pieces.Values);
		}
	}
}
