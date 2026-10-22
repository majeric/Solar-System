using System.Collections.Generic;
using UnityEngine;
using GeometryNodes;

namespace Heliopause.GeometryNodes
{
	/// What the street sees at eye level, the half of the grammar that was missing: the ground storey's frontage, built
	/// along the runs of a footprint that face the street. Kind is a number, not a setting, so one graph serves every
	/// brief: 0 a shop-front (a stall riser, a band of glass in bays between slim piers, an awning and a sign band
	/// over it), 1 a doorway (a shallow reveal and a lintel at the frontmost bay), 2 blank wall, 3 a yard gate (gate
	/// piers and a slatted gate across an opening, for a farmyard or a works).
	///
	/// A shop in use is what the eye reads as a lived-in street, and most of the signs of use are cheap geometry: an
	/// awning over the pavement, a sign band, and with Sign a board hung out on a bracket over the way. Shuttered puts
	/// a solid panel in a share of the bays - a stock room, a unit between tenants - which a working street has one or
	/// two of. The bays are counted along the run, so a wide frontage gets more of them and two neighbours of
	/// different frontage never line up the same way.
	///
	/// Doors outputs a point at each way in, facing out, for paths to run to, as Building/Doors does.
	[GeoNode("Building/Ground Floor")]
	public class GroundFloorNode : GeoNode
	{
		/// The kinds, as BuildingGroundFloor orders them
		public const int ShopFront = 0, Doorway = 1, Blank = 2, YardGate = 3;

		public static readonly Color Shutter = new(0.93f, 0.93f, 0.91f);
		/// A hanging sign's board: a painted dark green, the colour English shop boards have always been
		public static readonly Color SignBoard = new(0.14f, 0.29f, 0.22f);
		public static readonly Color Slat = new(0.56f, 0.41f, 0.28f);

		public override void Define()
		{
			InGeometry("Footprint");
			InFloat("Base Height");
			InFloat("Height", 3.5f);
			InVector("Front", Vector3.forward);
			InGeometry("Face Towards");
			InInt("Kind");
			InFloat("Bay Width", 2.6f);
			InFloat("Shuttered");
			InFloat("Sign");
			InFloat("Awning", 0.9f);
			InColor("Frame Color", FloorsNode.White);
			InColor("Glass Color", FloorsNode.Glass);
			InColor("Shutter Color", Shutter);
			InColor("Gate Color", Slat);
			InColor("Sign Color", SignBoard);
			InInt("Seed");
			OutGeometry("Mesh");
			OutGeometry("Doors");
		}

		public override void Run(NodeContext ctx)
		{
			int kind = ctx.Int("Kind");
			float y0 = ctx.Float("Base Height");
			float storey = Mathf.Max(1.2f, ctx.Float("Height"));
			float bay = Mathf.Max(1.2f, ctx.Float("Bay Width"));
			float shuttered = Mathf.Clamp01(ctx.Float("Shuttered"));
			float sign = Mathf.Clamp01(ctx.Float("Sign"));
			float awning = Mathf.Max(0, ctx.Float("Awning"));
			Color frame = ctx.Color("Frame Color");
			Color glass = ctx.Color("Glass Color");
			Color shutter = ctx.Color("Shutter Color");
			Color gate = ctx.Color("Gate Color");
			Color board = ctx.Color("Sign Color");
			int seed = ctx.Int("Seed");
			Vector3 front3 = ctx.Vector("Front");
			Vector2 front = new Vector2(front3.x, front3.z);
			front = front.sqrMagnitude > 1e-8f ? front.normalized : Vector2.up;
			CurveData towards = ctx.GeometryRead("Face Towards").Curves;
			PrismWriter w = new PrismWriter();
			PointCloud doors = new PointCloud();
			List<Vector3> rotations = new List<Vector3>();
			int run = 0;
			foreach (List<Vector2> outline in BuildingOps.Outlines(ctx.GeometryRead("Footprint")))
			{
				Vector2 facing = front;
				if (towards != null && towards.PointCount > 1)
				{
					facing = DoorsNode.Towards(towards, RoofOps.Centre(outline), front);
				}
				List<(Vector2 A, Vector2 B)> facingEdges = FacingEdges(outline, facing);
				// A curved or banded front comes in as several short runs, so the sign hangs over the middle of the
				// stretch rather than over whichever run happens to be longest
				int middle = facingEdges.Count / 2;
				int edgeIndex = -1;
				foreach ((Vector2 A, Vector2 B) edge in facingEdges)
				{
					edgeIndex++;
					Vector2 along = edge.B - edge.A;
					float length = along.magnitude;
					if (length < 1.5f)
					{
						continue;
					}
					along /= length;
					Vector2 normal = new Vector2(along.y, -along.x);
					if (Vector2.Dot(normal, facing) < 0)
					{
						normal = -normal;
					}
					switch (kind)
					{
						case ShopFront:
							Shop(w, edge.A, along, normal, length, y0, storey, bay, shuttered, awning, frame, glass, shutter, seed + run);
							if (sign > 0.01f && edgeIndex == middle)
							{
								Hanging(w, edge.A + along * (length / 2), along, normal, y0 + storey - 0.8f, frame, board);
							}
							Way(doors, rotations, edge.A + along * (length / 2), normal, y0);
							break;
						case Doorway:
							Reveal(w, edge.A + along * (length / 2), along, normal, y0, storey, frame);
							Way(doors, rotations, edge.A + along * (length / 2), normal, y0);
							break;
						case YardGate:
							Gate(w, edge.A + along * (length / 2), along, normal, Mathf.Min(length - 0.6f, 4.4f), y0, frame, gate);
							Way(doors, rotations, edge.A + along * (length / 2), normal, y0);
							break;
					}

					run++;
				}
			}

			doors.Attrs.Set("rotation", rotations.ToArray());
			ctx.Set("Mesh", new Geometry { Mesh = w.Finish(null) });
			ctx.Set("Doors", new Geometry { Points = doors });
		}

		/// A point at a way in, facing out along the wall's normal
		private static void Way(PointCloud doors, List<Vector3> rotations, Vector2 at, Vector2 normal, float y0)
		{
			Vector2 out2 = at + normal * 0.5f;
			doors.Add(new Vector3(out2.x, y0, out2.y));
			rotations.Add(new Vector3(0, Mathf.Atan2(normal.x, normal.y) * Mathf.Rad2Deg, 0));
		}

		/// A shop-front along one run: a stall riser and a sign band the whole way, glass in bays between slim piers,
		/// and an awning sloping out over them. A share of the bays is shuttered, spread along the run rather than
		/// clumped, so the shut ones read as a pattern somebody left behind.
		private static void Shop(PrismWriter w, Vector2 a, Vector2 along, Vector2 normal, float length, float y0, float storey,
			float bay, float shuttered, float awning, Color frame, Color glass, Color shutter, int seed)
		{
			int bays = Mathf.Max(1, Mathf.RoundToInt(length / bay));
			float step = length / bays;
			float riser = 0.45f;
			float head = y0 + storey - 0.75f;
			Band(w, a, along, normal, length, y0, y0 + riser, 0.1f, frame);
			Band(w, a, along, normal, length, head, y0 + storey - 0.08f, 0.16f, frame);
			for (int k = 0; k <= bays; k++)
			{
				Pier(w, a + along * Mathf.Clamp(step * k, 0.12f, length - 0.12f), along, normal, y0 + riser, head, frame);
			}
			for (int k = 0; k < bays; k++)
			{
				Vector2 mid = a + along * (step * (k + 0.5f));
				bool shut = (k * 7 + seed) % 10 < Mathf.RoundToInt(shuttered * 10);
				Panel(w, mid, along, normal, step - 0.34f, y0 + riser, head, shut ? 0.08f : 0.02f, shut ? shutter : glass);
			}

			if (awning > 0.05f)
			{
				Awning(w, a, along, normal, length, head, awning, frame);
			}
		}

		/// A flat panel standing proud of the wall over a stretch of it (glass, or a shutter closed over it)
		private static void Panel(PrismWriter w, Vector2 mid, Vector2 along, Vector2 normal, float width, float y0, float y1, float proud, Color colour)
		{
			if (width < 0.2f)
			{
				return;
			}
			Vector2 half = along * (width / 2);
			Vector2 p = normal * proud;
			Vector3 Corner(Vector2 xz, float y) => new Vector3(xz.x, y, xz.y);
			w.Polygon(new[]
			{
				Corner(mid - half + p, y0), Corner(mid + half + p, y0), Corner(mid + half + p, y1), Corner(mid - half + p, y1),
			}, new Vector3(normal.x, 0, normal.y), colour);
		}

		/// A band standing proud the whole way along a run (a stall riser, a sign band): a shallow box, so its top and
		/// bottom catch the light
		private static void Band(PrismWriter w, Vector2 a, Vector2 along, Vector2 normal, float length, float y0, float y1, float proud, Color colour)
		{
			Box(w, a, a + along * length, normal, proud, y0, y1, colour);
		}

		/// A slim pier between two bays
		private static void Pier(PrismWriter w, Vector2 at, Vector2 along, Vector2 normal, float y0, float y1, Color colour)
		{
			Box(w, at - along * 0.13f, at + along * 0.13f, normal, 0.12f, y0, y1, colour);
		}

		/// A sign hung out over the pavement: an arm off the wall under the awning, and a board swinging below it,
		/// painted on both sides so it is read coming either way along the street. Ten triangles, and the thing the
		/// eye reads first as a street in use.
		private static void Hanging(PrismWriter w, Vector2 at, Vector2 along, Vector2 normal, float y, Color arm, Color board)
		{
			Box(w, at - along * 0.05f, at + along * 0.05f, normal, 1.05f, y + 0.04f, y + 0.14f, arm);
			Vector2 hung = at + normal * 0.96f;
			Vector3 Corner(Vector2 xz, float h) => new Vector3(xz.x, h, xz.y);
			Vector2 half = along * 0.45f;
			Vector2 out2 = normal * 0.03f;
			w.Polygon(new[]
			{
				Corner(hung - half + out2, y - 0.6f), Corner(hung + half + out2, y - 0.6f),
				Corner(hung + half + out2, y + 0.05f), Corner(hung - half + out2, y + 0.05f),
			}, new Vector3(normal.x, 0, normal.y), board);
			w.Polygon(new[]
			{
				Corner(hung + half - out2, y - 0.6f), Corner(hung - half - out2, y - 0.6f),
				Corner(hung - half - out2, y + 0.05f), Corner(hung + half - out2, y + 0.05f),
			}, new Vector3(-normal.x, 0, -normal.y), board);
		}

		/// A shallow reveal and a lintel round a doorway, so a plain wall still has somewhere to go in
		private static void Reveal(PrismWriter w, Vector2 at, Vector2 along, Vector2 normal, float y0, float storey, Color colour)
		{
			float head = y0 + Mathf.Min(2.7f, storey - 0.4f);
			Box(w, at - along * 1.3f, at - along * 1.0f, normal, 0.14f, y0, head + 0.26f, colour);
			Box(w, at + along * 1.0f, at + along * 1.3f, normal, 0.14f, y0, head + 0.26f, colour);
			Box(w, at - along * 1.3f, at + along * 1.3f, normal, 0.18f, head, head + 0.26f, colour);
		}

		/// A yard gate: two piers and a gate of slats between them, standing a little proud of the wall
		private static void Gate(PrismWriter w, Vector2 at, Vector2 along, Vector2 normal, float width, float y0, Color frame, Color slat)
		{
			if (width < 1.6f)
			{
				return;
			}
			float half = width / 2;
			Box(w, at - along * half, at - along * (half - 0.3f), normal, 0.3f, y0, y0 + 2.2f, frame);
			Box(w, at + along * (half - 0.3f), at + along * half, normal, 0.3f, y0, y0 + 2.2f, frame);
			for (int k = 0; k < 5; k++)
			{
				float y = y0 + 0.25f + k * 0.35f;
				Box(w, at - along * (half - 0.32f), at + along * (half - 0.32f), normal, 0.16f, y, y + 0.2f, slat);
			}
		}

		/// An awning sloping out and down from a head height over the whole run
		private static void Awning(PrismWriter w, Vector2 a, Vector2 along, Vector2 normal, float length, float head, float reach, Color colour)
		{
			Vector2 b = a + along * length;
			Vector2 outward = normal * reach;
			Vector3 Corner(Vector2 xz, float y) => new Vector3(xz.x, y, xz.y);
			Vector3[] top =
			{
				Corner(a + normal * 0.16f, head + 0.3f), Corner(a + outward, head - 0.05f),
				Corner(b + outward, head - 0.05f), Corner(b + normal * 0.16f, head + 0.3f),
			};
			w.Polygon(top, Vector3.up, colour);
			w.Polygon(new[] { top[3], top[2], top[1], top[0] }, Vector3.down, colour);
		}

		/// A box between two points along a wall, standing proud of it, from y0 to y1
		private static void Box(PrismWriter w, Vector2 a, Vector2 b, Vector2 normal, float proud, float y0, float y1, Color colour)
		{
			if (y1 - y0 < 0.02f)
			{
				return;
			}
			Vector2 p = normal * proud;
			List<Vector2> poly = new List<Vector2> { a, b, b + p, a + p };
			if (BuildingOps.SignedArea(poly) < 0)
			{
				poly.Reverse();
			}
			w.Prism(poly, y0, y1, colour, colour, colour);
		}

		/// The outline's edges whose outward normal faces the street (within 45 degrees of it)
		private static List<(Vector2, Vector2)> FacingEdges(List<Vector2> poly, Vector2 front)
		{
			List<(Vector2, Vector2)> edges = new List<(Vector2, Vector2)>();
			int n = poly.Count;
			for (int k = 0; k < n; k++)
			{
				Vector2 a = poly[k];
				Vector2 b = poly[(k + 1) % n];
				Vector2 e = b - a;
				if (e.sqrMagnitude < 1e-8f)
				{
					continue;
				}
				if (Vector2.Dot(new Vector2(e.y, -e.x).normalized, front) > 0.7f)
				{
					edges.Add((a, b));
				}
			}

			return edges;
		}
	}
}
