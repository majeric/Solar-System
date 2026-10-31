using System.Collections.Generic;
using UnityEngine;

namespace World
{
	/// One plan cell of the countryside, laid out flat on its own plane (a gnomonic map about its site, where the
	/// Voronoi edges with its neighbours are straight lines) and draped over the ground read on a grid. The fillers
	/// place pieces in plan metres (x east, y north); this turns them into matrices in the planet's frame.
	public sealed class CountrysideCell
	{
		/// The ground grid's step (m), and how far it reaches past the cell
		private const float Step = 10, Pad = 12;

		public readonly PlanCell Plan;
		public readonly Vector3 O, E, N;
		public readonly float R;

		/// The cell's outline, anticlockwise, and per edge (from corner i to i + 1) the neighbour that made it (-1: none)
		public readonly List<Vector2> Poly = new();
		public readonly List<int> EdgeOwner = new();

		/// The long axis's direction in plan metres, and the centroid
		public Vector2 Axis { get; private set; } = Vector2.right;
		public Vector2 Centroid { get; private set; }

		/// The farthest corner from the centroid (m)
		public float Reach { get; private set; }

		/// The plots the cell holds (a farm's fields, a works' ground), kept so the crop plants are made on them again
		public readonly List<Plot> Plots = new();

		/// A rectangle on the cell's plane: its centre, its long direction and its half sizes along and across it
		public struct Plot
		{
			public Vector2 Centre, Axis, Half;

			/// Whether this is a farm's holding (fields with a boundary) rather than a feature's ground
			public bool Holding;

			public Vector2 Across => new(-Axis.y, Axis.x);

			/// The corners, anticlockwise
			public List<Vector2> Corners() => new()
			{
				Centre - Axis * Half.x - Across * Half.y, Centre + Axis * Half.x - Across * Half.y,
				Centre + Axis * Half.x + Across * Half.y, Centre - Axis * Half.x + Across * Half.y,
			};

			/// Inside, or within margin of it
			public bool Near(Vector2 p, float margin)
			{
				Vector2 d = p - Centre;
				return Mathf.Abs(Vector2.Dot(d, Axis)) < Half.x + margin && Mathf.Abs(Vector2.Dot(d, Across)) < Half.y + margin;
			}
		}

		private readonly List<Vector2> _outline = new();
		private readonly List<int> _owners = new();
		private Vector2 _centroid, _axis;
		private float _reach;
		private bool _narrowed;

		/// The instances made: per piece, their matrices in the planet's frame; Detail separately (made near only)
		public readonly Dictionary<CountrysidePiece, List<Matrix4x4>> Groups = new();
		public readonly Dictionary<CountrysidePiece, List<Matrix4x4>> Details = new();

		/// Each instance's seat, beside its matrix: its direction from the planet's centre (xyz) and the ground's
		/// distance from the centre under it when placed (w), so it can be moved up or down in place when the ground
		/// under it changes (a patch of fine ground arriving or leaving) instead of the cell being built again
		public readonly Dictionary<CountrysidePiece, List<Vector4>> GroupSeats = new();
		public readonly Dictionary<CountrysidePiece, List<Vector4>> DetailSeats = new();
		public bool DetailMade;

		/// When the cell, and its crop plants, first appeared (unscaled seconds): they grow in over a moment
		public float Born, DetailBorn;
		public Bounds Bounds;
		public Vector3 Centre;
		public int Instances;

		/// Water on the cell's plane: rivers as stretches with a half-width, lakes as discs (a == b), banks included
		public readonly List<(Vector2 a, Vector2 b, float radius)> Water = new();

		/// How far above the sea anything stands (m): a bank, so nothing is planted in the surf
		public const float SeaBank = 1.5f;

		/// The railway's corridor (a point in the planet's frame, a margin past the line's own half-width), or null;
		/// set by the streamer from the rail network
		public static System.Func<Vector3, float, bool> Rail;

		/// How far past the railway's corridor everything keeps (m)
		public const float RailMargin = 5;

		/// The ground's exact distance from the planet's centre under a direction (a raycast), or null: asked where
		/// the grid is too coarse to trust, on steep ground and over cliffs and cuts, where a grid square's corners
		/// differ by more than Steep metres (between them the grid would hold a thing in the air)
		public static System.Func<Vector3, float> Probe;

		public const float Steep = 0.8f;

		/// Whether a stretch is drawn across ground that dips or rises under it by more than this (m): it isn't
		public const float Span = 1.2f;

		/// How far a stretch's middle may stand off (or into) the ground before it is halved (m)
		public const float Sag = 0.3f;

		private Rect _grid;
		private int _nx, _ny;
		private float[] _radius;
		private bool _boundsSet;

		public CountrysideCell(PlanCell plan, PlanCell[] cells, float radius)
		{
			Plan = plan;
			R = radius;
			O = new Vector3(plan.x, plan.y, plan.z).normalized;
			E = Vector3.Cross(Vector3.up, O);
			if (E.sqrMagnitude < 1e-6f)
			{
				E = Vector3.right;
			}

			E.Normalize();
			N = Vector3.Cross(O, E).normalized;
			Outline(cells);
		}

		/// A plan point's direction from the planet's centre
		public Vector3 Dir(Vector2 p) => (O * R + E * p.x + N * p.y).normalized;

		/// The neighbour's site on the plane (gnomonic), and the half-plane a x + b y &lt;= c that keeps this cell's side
		private void HalfPlane(PlanCell n, out Vector2 normal, out float c)
		{
			Vector3 d = new Vector3(n.x, n.y, n.z).normalized;
			// dot(O R + E x + N y, O - d) &gt;= 0
			normal = new Vector2(Vector3.Dot(E, d), Vector3.Dot(N, d));
			c = R * (1 - Vector3.Dot(O, d));
			float len = normal.magnitude;
			if (len > 1e-9f)
			{
				normal /= len;
				c /= len;
			}
		}

		private void Outline(PlanCell[] cells)
		{
			const float Box = 260;
			List<Vector2> poly = new List<Vector2> { new(-Box, -Box), new(Box, -Box), new(Box, Box), new(-Box, Box) };
			List<int> owner = new List<int> { -1, -1, -1, -1 };
			foreach (int id in Plan.neighbours)
			{
				HalfPlane(cells[id], out Vector2 n, out float c);
				List<Vector2> next = new List<Vector2>();
				List<int> nextOwner = new List<int>();
				for (int i = 0; i < poly.Count; i++)
				{
					Vector2 a = poly[i], b = poly[(i + 1) % poly.Count];
					float da = Vector2.Dot(n, a) - c, db = Vector2.Dot(n, b) - c;
					if (da <= 0)
					{
						next.Add(a);
						nextOwner.Add(owner[i]);
					}

					if ((da <= 0) != (db <= 0))
					{
						Vector2 x = a + (b - a) * (da / (da - db));
						next.Add(x);
						// Leaving the half-plane: the new edge runs along the clip line; entering: the old edge goes on
						nextOwner.Add(da <= 0 ? id : owner[i]);
					}
				}

				poly = next;
				owner = nextOwner;
				if (poly.Count < 3)
				{
					break;
				}
			}

			Poly.AddRange(poly);
			EdgeOwner.AddRange(owner);
			Shape();
		}

		/// Lay out within a plot instead of the whole cell (Inside, Clip, Poly, Centroid, Axis and Reach become the
		/// plot's, its edges owned by no neighbour) until Widen
		public void Narrow(Plot plot)
		{
			if (!_narrowed)
			{
				_outline.Clear();
				_outline.AddRange(Poly);
				_owners.Clear();
				_owners.AddRange(EdgeOwner);
				_centroid = Centroid;
				_axis = Axis;
				_reach = Reach;
				_narrowed = true;
			}

			Poly.Clear();
			Poly.AddRange(plot.Corners());
			EdgeOwner.Clear();
			EdgeOwner.AddRange(new[] { -1, -1, -1, -1 });
			Centroid = plot.Centre;
			Axis = plot.Axis;
			Reach = plot.Half.magnitude;
		}

		/// Back to the whole cell
		public void Widen()
		{
			if (!_narrowed)
			{
				return;
			}

			Poly.Clear();
			Poly.AddRange(_outline);
			EdgeOwner.Clear();
			EdgeOwner.AddRange(_owners);
			Centroid = _centroid;
			Axis = _axis;
			Reach = _reach;
			_narrowed = false;
		}

		private void Shape()
		{
			// Centroid and the long axis (the outline's principal direction)
			Vector2 sum = Vector2.zero;
			foreach (Vector2 p in Poly)
			{
				sum += p;
			}

			Centroid = Poly.Count > 0 ? sum / Poly.Count : Vector2.zero;
			float xx = 0, yy = 0, xy = 0;
			foreach (Vector2 p in Poly)
			{
				Vector2 d = p - Centroid;
				xx += d.x * d.x;
				yy += d.y * d.y;
				xy += d.x * d.y;
			}

			foreach (Vector2 p in Poly)
			{
				Reach = Mathf.Max(Reach, (p - Centroid).magnitude);
			}

			float angle = 0.5f * Mathf.Atan2(2 * xy, xx - yy);
			Axis = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
		}

		/// Inside the outline, at least margin in from every edge
		public bool Inside(Vector2 p, float margin)
		{
			for (int i = 0; i < Poly.Count; i++)
			{
				Vector2 a = Poly[i], b = Poly[(i + 1) % Poly.Count];
				Vector2 edge = b - a;
				// Anticlockwise: inside is to the left
				float cross = edge.x * (p.y - a.y) - edge.y * (p.x - a.x);
				if (cross < margin * edge.magnitude)
				{
					return false;
				}
			}

			return true;
		}

		/// Where a line through q along u crosses the outline inset by margin: the stretch [t0, t1], false if it misses
		public bool Clip(Vector2 q, Vector2 u, float margin, out float t0, out float t1)
		{
			t0 = -1e6f;
			t1 = 1e6f;
			for (int i = 0; i < Poly.Count; i++)
			{
				Vector2 a = Poly[i], b = Poly[(i + 1) % Poly.Count];
				Vector2 edge = b - a;
				float len = edge.magnitude;
				if (len < 1e-4f)
				{
					continue;
				}

				Vector2 inward = new Vector2(-edge.y, edge.x) / len;
				// inward . (q + t u - a) &gt;= margin
				float s = Vector2.Dot(inward, q - a) - margin, k = Vector2.Dot(inward, u);
				if (Mathf.Abs(k) < 1e-9f)
				{
					if (s < 0)
					{
						return false;
					}

					continue;
				}

				float t = -s / k;
				if (k > 0)
				{
					t0 = Mathf.Max(t0, t);
				}
				else
				{
					t1 = Mathf.Min(t1, t);
				}
			}

			return t1 > t0;
		}

		/// The ground grid's rays: the directions to cast, in order (the streamer casts them over frames)
		public List<Vector3> GroundRays()
		{
			float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
			foreach (Vector2 p in Poly)
			{
				minX = Mathf.Min(minX, p.x);
				maxX = Mathf.Max(maxX, p.x);
				minY = Mathf.Min(minY, p.y);
				maxY = Mathf.Max(maxY, p.y);
			}

			_grid = Rect.MinMaxRect(minX - Pad, minY - Pad, maxX + Pad, maxY + Pad);
			_nx = Mathf.Max(2, Mathf.CeilToInt(_grid.width / Step) + 1);
			_ny = Mathf.Max(2, Mathf.CeilToInt(_grid.height / Step) + 1);
			_radius = new float[_nx * _ny];
			List<Vector3> rays = new List<Vector3>(_nx * _ny);
			for (int j = 0; j < _ny; j++)
			{
				for (int i = 0; i < _nx; i++)
				{
					rays.Add(Dir(new Vector2(_grid.xMin + i * Step, _grid.yMin + j * Step)));
				}
			}

			return rays;
		}

		/// A ray's answer: the ground's distance from the planet's centre, or 0 where it missed
		public void SetGround(int index, float radius) => _radius[index] = radius;

		/// The ground's distance from the planet's centre under a plan point (0: no ground there)
		public float Ground(Vector2 p)
		{
			float fx = Mathf.Clamp((p.x - _grid.xMin) / Step, 0, _nx - 1.001f), fy = Mathf.Clamp((p.y - _grid.yMin) / Step, 0, _ny - 1.001f);
			int i = (int)fx, j = (int)fy;
			fx -= i;
			fy -= j;
			float a = _radius[j * _nx + i], b = _radius[j * _nx + i + 1], c = _radius[(j + 1) * _nx + i], d = _radius[(j + 1) * _nx + i + 1];
			if (a <= 0 || b <= 0 || c <= 0 || d <= 0)
			{
				return Probe != null ? Probe(Dir(p)) : 0;
			}

			if (Probe != null && Mathf.Max(Mathf.Max(a, b), Mathf.Max(c, d)) - Mathf.Min(Mathf.Min(a, b), Mathf.Min(c, d)) > Steep)
			{
				float exact = Probe(Dir(p));
				if (exact > 0)
				{
					return exact;
				}
			}

			return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
		}

		/// A direction as a point on the cell's plane (gnomonic, so straight lines stay straight)
		public Vector2 ToPlane(Vector3 direction)
		{
			Vector3 d = direction.normalized;
			float c = Vector3.Dot(d, O);
			return c <= 0.01f ? new Vector2(1e6f, 1e6f) : new Vector2(Vector3.Dot(d, E), Vector3.Dot(d, N)) * (R / c);
		}

		/// Within a river's or lake's bank
		public bool Wet(Vector2 p)
		{
			foreach ((Vector2 a, Vector2 b, float radius) in Water)
			{
				Vector2 ab = b - a;
				float t = ab.sqrMagnitude > 1e-6f ? Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude) : 0;
				if ((a + ab * t - p).sqrMagnitude < radius * radius)
				{
					return true;
				}
			}

			return false;
		}

		/// A plan point on the ground, in the planet's frame; false where there's none, it's under or by the sea, or
		/// it's in a river or lake or on its bank
		public bool At(Vector2 p, float sea, out Vector3 point)
		{
			float r = Ground(p);
			point = Dir(p) * r;
			return r > sea + SeaBank && !Wet(p) && !(Rail != null && Rail(point, RailMargin));
		}

		/// On the railway's corridor (a gap for a level crossing)
		public bool OnRail(Vector2 p)
		{
			float r = Ground(p);
			return Rail != null && r > 0 && Rail(Dir(p) * r, RailMargin);
		}

		/// Kept clear: water, its banks, the railway, or no ground
		public bool Blocked(Vector2 p, float sea) => !At(p, sea, out Vector3 _);

		/// The ground's normal at a plan point (from the grid's slope)
		public Vector3 Normal(Vector2 p)
		{
			const float H = 3;
			Vector3 c = Dir(p) * Ground(p);
			Vector3 x = Dir(p + new Vector2(H, 0)) * Ground(p + new Vector2(H, 0));
			Vector3 y = Dir(p + new Vector2(0, H)) * Ground(p + new Vector2(0, H));
			Vector3 n = Vector3.Cross(y - c, x - c);
			if (Vector3.Dot(n, c) < 0)
			{
				n = -n;
			}

			return n.sqrMagnitude > 1e-8f ? n.normalized : Dir(p);
		}

		/// A plan direction (x east, y north) at a point as a direction in the planet's frame, square to up
		public Vector3 Along(Vector2 p, Vector2 along, Vector3 up)
		{
			Vector3 d = E * along.x + N * along.y;
			return Vector3.ProjectOnPlane(d, up).normalized;
		}

		private void Grow(Vector3 position, Vector3 up, float height)
		{
			if (!_boundsSet)
			{
				Bounds = new Bounds(position, Vector3.zero);
				_boundsSet = true;
			}

			Bounds.Encapsulate(position);
			Bounds.Encapsulate(position + up * height);
		}

		/// One instance: standing upright (or on the ground's slope), its x along a plan direction, sunk a little
		public bool Add(CountrysidePiece piece, Vector2 p, Vector2 along, float height, float sea, bool onSlope = false, float sink = 0.15f,
			bool detail = false, Vector3 stretch = default)
		{
			if (piece == null || !At(p, sea, out Vector3 point))
			{
				return false;
			}

			Vector3 up = onSlope ? Normal(p) : point.normalized;
			Vector3 x = Along(p, along, up);
			Vector3 forward = Vector3.Cross(x, up);
			float s = piece.ScaleFor(height);
			Vector3 scale = stretch == default ? Vector3.one * s : stretch;
			Matrix4x4 m = Matrix4x4.TRS(point - up * sink, Quaternion.LookRotation(forward, up), scale) * piece.Model;
			Keep(piece, m, point.normalized, point.magnitude, detail);
			Grow(point, up, Mathf.Max(height, 2));
			return true;
		}

		private void Keep(CountrysidePiece piece, Matrix4x4 m, Vector3 direction, float ground, bool detail)
		{
			Dictionary<CountrysidePiece, List<Matrix4x4>> into = detail ? Details : Groups;
			Dictionary<CountrysidePiece, List<Vector4>> seats = detail ? DetailSeats : GroupSeats;
			if (!into.TryGetValue(piece, out List<Matrix4x4> list))
			{
				into[piece] = list = new List<Matrix4x4>();
				seats[piece] = new List<Vector4>();
			}

			list.Add(m);
			seats[piece].Add(new Vector4(direction.x, direction.y, direction.z, ground));
			Instances++;
		}

		/// A piece that runs from a to b (a wall's length, a crop ridge), stretched along x to fit, tilted with the ground
		public bool Run(CountrysidePiece piece, Vector2 a, Vector2 b, float sea, float pieceLength, float sink = 0.1f, bool stretchAll = false,
			float width = 1, float height = 1)
		{
			if (piece == null || !At(a, sea, out Vector3 pa) || !At(b, sea, out Vector3 pb) || Blocked((a + b) * 0.5f, sea))
			{
				return false;
			}

			Vector3 mid = (pa + pb) * 0.5f;
			Vector2 middle = (a + b) * 0.5f;
			float sag = Mathf.Abs(Ground(middle) - mid.magnitude);
			// Over rolling ground a long straight piece stands off it in the middle: halved until it follows the ground
			if (sag > Sag && (b - a).magnitude >= 4)
			{
				bool first = Run(piece, a, middle, sea, pieceLength, sink, stretchAll, width, height);
				bool second = Run(piece, middle, b, sea, pieceLength, sink, stretchAll, width, height);
				return first || second;
			}

			// Not bridged over a dip or through a rise (a channel, a cutting, a bank)
			if (sag > Span)
			{
				return false;
			}

			Vector3 up = mid.normalized;
			Vector3 x = pb - pa;
			float length = x.magnitude;
			if (length < 0.2f)
			{
				return false;
			}

			x /= length;
			up = Vector3.ProjectOnPlane(up, x).normalized;
			Vector3 forward = Vector3.Cross(x, up);
			Vector3 scale = stretchAll ? new Vector3(length, height, width) : new Vector3(length / pieceLength, 1, 1);
			Matrix4x4 m = Matrix4x4.TRS(mid - up * sink, Quaternion.LookRotation(forward, up), scale) * piece.Model;
			Keep(piece, m, Dir(middle), Ground(middle), false);
			Grow(mid, up, 3);
			return true;
		}

		/// The ground grid's points standing inside a box (planet frame), by index: to read again when the ground there
		/// changed
		public List<int> RaysIn(Bounds box)
		{
			List<int> found = new List<int>();
			for (int j = 0; j < _ny; j++)
			{
				for (int i = 0; i < _nx; i++)
				{
					int k = j * _nx + i;
					float r = _radius[k] > 0 ? _radius[k] : R;
					if (box.Contains(RayDirection(k) * r))
					{
						found.Add(k);
					}
				}
			}

			return found;
		}

		/// A ground grid point's direction from the planet's centre
		public Vector3 RayDirection(int index) => Dir(new Vector2(_grid.xMin + index % _nx * Step, _grid.yMin + index / _nx * Step));

		/// Move every instance seated inside a box up or down onto the ground as the grid now has it (read the grid's
		/// points there again first); returns how many moved
		public int Reseat(Bounds box) => Reseat(Groups, GroupSeats, box) + Reseat(Details, DetailSeats, box);

		private int Reseat(Dictionary<CountrysidePiece, List<Matrix4x4>> groups, Dictionary<CountrysidePiece, List<Vector4>> seats, Bounds box)
		{
			int moved = 0;
			foreach ((CountrysidePiece piece, List<Matrix4x4> matrices) in groups)
			{
				if (!seats.TryGetValue(piece, out List<Vector4> list))
				{
					continue;
				}

				for (int k = 0; k < list.Count; k++)
				{
					Vector4 seat = list[k];
					Vector3 d = new Vector3(seat.x, seat.y, seat.z);
					if (!box.Contains(d * seat.w))
					{
						continue;
					}

					float r = Ground(ToPlane(d));
					if (r <= 0 || Mathf.Abs(r - seat.w) < 0.02f)
					{
						continue;
					}

					matrices[k] = Matrix4x4.Translate(d * (r - seat.w)) * matrices[k];
					seat.w = r;
					list[k] = seat;
					moved++;
				}
			}

			return moved;
		}

		/// The cell's area (m²)
		public float Area()
		{
			float a = 0;
			for (int i = 0; i < Poly.Count; i++)
			{
				Vector2 p = Poly[i], q = Poly[(i + 1) % Poly.Count];
				a += p.x * q.y - q.x * p.y;
			}

			return Mathf.Abs(a) * 0.5f;
		}

		public void Clear()
		{
			Groups.Clear();
			Details.Clear();
			GroupSeats.Clear();
			DetailSeats.Clear();
		}

		/// Drop the crop plants (made again when the camera comes near)
		public void ClearDetails()
		{
			Details.Clear();
			DetailSeats.Clear();
			DetailMade = false;
		}
	}
}
