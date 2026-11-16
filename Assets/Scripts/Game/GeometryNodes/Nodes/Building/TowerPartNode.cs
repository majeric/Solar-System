using System.Collections.Generic;
using GeometryNodes;
using UnityEngine;

namespace Heliopause.GeometryNodes
{
	/// The parts a city's tall buildings are put together from (Majeric, 2026-11-05, choosing concepts A, B and C: one body rising, not
	/// houses stacked; "the flat bottoms" taken away), each made at one plan and scaled across by the composer (CityComposer) but never
	/// up, so storeys keep their height and neighbouring storeys line up into one surface. The plan is the village kit's shell footprint
	/// (an 8 by 6 superellipse) or, for the round forms, a circle 8 across; heights are metres. A storey is its wall and windows; the
	/// band over it (a ledge, a deeper terrace, a turned tray or a bowl of a platform) closes it and the next storey stands on it, and
	/// whatever stands out from the wall curves back into it underneath, so no overhang shows a flat underside
	public static class TowerParts
	{
		public enum Part
		{
			/// A storey's wall from 0 to Wall, windows round it
			Storey,

			/// The same round a circle
			RoundStorey,

			/// The band over a storey, from Wall to Pitch: standing Ledge out of the wall, its underside curving back in, a planter at its edge
			Ledge,

			/// The same standing Terrace out: a terrace to walk out on
			Terrace,

			/// A ledge round a circle
			RoundLedge,

			/// A twisting tower's terrace: from a round core out to a long superellipse, curving under, planted at its edge
			Tray,

			/// A planted platform round a core, a whole storey deep: a bowl under it from the core out to its rim
			Platform,

			/// A planted roof on the top storey's band
			Roof,

			/// The same round a circle
			RoundRoof,
		}

		/// A storey's pitch and its wall's height under the band over it (m)
		public const float Pitch = 3.4f, Wall = 2.6f;

		/// The plan: the footprint's half width and depth, and the circle's radius, at the parts' size
		public const float HalfWidth = 4, HalfDepth = 3, Radius = 4;

		/// How far a ledge and a terrace stand out of the wall, a tray's long and short reach, and a platform's radius, at the parts' size
		public const float Ledge = 0.2f, Terrace = 0.65f, TrayLong = 7.4f, TrayShort = 4.9f, PlatformRadius = 8.6f;

		/// What the parts are made of: material slots (the kit's: 0 plain, 1 planting, 2 stucco), glass and timber
		internal static readonly Color Glass = new Color(0.28f, 0.42f, 0.58f, 0f), Timber = new Color(0.33f, 0.23f, 0.15f), Moss = new Color(0.42f, 0.55f, 0.25f);

		internal const int Plain = 0, Planting = 1, Stucco = 2;

		/// The plan's outline: the footprint or the circle
		public static List<Vector2> Outline(bool round, int resolution) =>
			round ? BuildingOps.Superellipse(Radius, Radius, 2, resolution) : BuildingOps.Superellipse(HalfWidth, HalfDepth, 2.6f, resolution);

		/// A part, in the earth given, at the resolution given (fewer points for a far stand-in, and no windows when it's few)
		public static MeshData Build(Part part, Color earth, int resolution = 28)
		{
			Writer w = new Writer();
			bool round = part is Part.RoundStorey or Part.RoundLedge or Part.RoundRoof or Part.Tray or Part.Platform;
			List<Vector2> outline = Outline(round, resolution);
			switch (part)
			{
				case Part.Storey:
				case Part.RoundStorey:
					w.Prism(outline, 0, Wall, earth, Stucco);
					if (resolution >= 16)
					{
						Windows(w, outline, round ? 9 : 10);
					}
					break;
				case Part.Ledge:
				case Part.Terrace:
				case Part.RoundLedge:
				{
					float out1 = part == Part.Terrace ? Terrace : Ledge;
					Band(w, outline, BuildingOps.Inset(outline, -out1), earth);
					break;
				}
				case Part.Tray:
				{
					List<Vector2> rim = BuildingOps.Superellipse(TrayLong, TrayShort, 2.6f, resolution);
					Band(w, outline, rim, earth);
					break;
				}
				case Part.Platform:
				{
					List<Vector2> rim = BuildingOps.Superellipse(PlatformRadius, PlatformRadius, 2, resolution);
					w.Walls(outline, 0, 0.3f, earth, Stucco);
					w.Cap(outline, 0, false, earth, Stucco);
					Soffit(w, outline, 0.3f, rim, Pitch - 0.5f, earth, 0.5f, 1.6f);
					w.Walls(rim, Pitch - 0.5f, Pitch, earth, Stucco);
					Planter(w, rim, earth);
					// (its top: planted from the planter to a paved ring round the core, which the next storey stands on)
					List<Vector2> paved = BuildingOps.Inset(outline, -0.6f);
					w.Ring(BuildingOps.Inset(rim, 0.12f), paved, Pitch, true, Moss, Planting);
					w.Ring(paved, outline, Pitch, true, earth, Stucco);
					w.Cap(outline, Pitch, true, earth, Stucco);
					break;
				}
				case Part.Roof:
				case Part.RoundRoof:
				{
					// (a parapet round a sunk planted top)
					List<Vector2> edge = BuildingOps.Inset(outline, -0.08f), inner = BuildingOps.Inset(outline, 0.3f);
					w.Walls(edge, 0, 0.6f, earth, Stucco);
					w.Cap(edge, 0, false, earth, Stucco);
					w.Ring(edge, inner, 0.6f, true, earth, Stucco);
					w.Walls(inner, 0.4f, 0.6f, earth, Stucco, false);
					w.Cap(inner, 0.4f, true, Moss, Planting);
					break;
				}
			}
			return w.Finish();
		}

		/// The band over a storey: the wall carried up from Wall, curving out underneath to the rim, the rim's edge, the top, and a planter
		/// at the edge. The two outlines have the same number of points, matched in order
		internal static void Band(Writer w, List<Vector2> wall, List<Vector2> rim, Color earth)
		{
			// (the rim's edge runs on up as the planter's outside, so every edge is shared by two faces)
			List<Vector2> inner = BuildingOps.Inset(rim, 0.12f);
			w.Cap(wall, Wall, false, earth, Stucco);
			Soffit(w, wall, Wall, rim, Wall + 0.5f, earth, 0.75f, 0.35f);
			w.Walls(rim, Wall + 0.5f, Pitch + 0.45f, earth, Stucco);
			w.Walls(inner, Pitch, Pitch + 0.45f, earth, Stucco, false);
			w.Ring(rim, inner, Pitch + 0.45f, true, Moss, Planting);
			w.Cap(inner, Pitch, true, earth, Stucco);
		}

		/// An underside from an outline at y0 out to a rim at y1, bending at a share of the way out and of the way up, so it curves
		internal static void Soffit(Writer w, List<Vector2> from, float y0, List<Vector2> to, float y1, Color earth, float across, float up)
		{
			List<Vector2> bend = new List<Vector2>(from.Count);
			for (int i = 0; i < from.Count; i++)
			{
				bend.Add(Vector2.Lerp(from[i], to[i], across));
			}
			float yb = Mathf.Lerp(y0, y1, up);
			w.Between(from, y0, bend, yb, earth, Stucco);
			w.Between(bend, yb, to, y1, earth, Stucco);
		}

		/// A low planted wall round a rim's edge: stucco outside, planting along its top
		private static void Planter(Writer w, List<Vector2> rim, Color earth)
		{
			List<Vector2> inner = BuildingOps.Inset(rim, 0.12f);
			w.Walls(rim, Pitch, Pitch + 0.45f, earth, Stucco);
			w.Walls(inner, Pitch, Pitch + 0.45f, earth, Stucco, false);
			w.Ring(rim, inner, Pitch + 0.45f, true, Moss, Planting);
		}

		/// Windows round a storey, spaced evenly along the wall: a pane of glass on the wall, a timber head and sill
		private static void Windows(Writer w, List<Vector2> outline, int count)
		{
			float length = 0;
			for (int i = 0; i < outline.Count; i++)
			{
				length += (outline[(i + 1) % outline.Count] - outline[i]).magnitude;
			}
			for (int k = 0; k < count; k++)
			{
				float at = length * (k + 0.5f) / count;
				for (int i = 0; i < outline.Count; i++)
				{
					Vector2 a = outline[i], b = outline[(i + 1) % outline.Count];
					float edge = (b - a).magnitude;
					if (at > edge)
					{
						at -= edge;
						continue;
					}
					Vector2 along = (b - a) / edge, middle = a + along * at;
					Vector2 out1 = new Vector2(along.y, -along.x);
					w.Box(middle, along, out1, 0.04f, 0.85f, 0.75f, 2.35f, 0.03f, Glass, Plain);
					w.Box(middle, along, out1, 0.07f, 0.97f, 2.35f, 2.47f, 0.06f, Timber, Plain);
					w.Box(middle, along, out1, 0.07f, 0.97f, 0.63f, 0.75f, 0.09f, Timber, Plain);
					break;
				}
			}
		}

		/// The parts' faces with their colours and material slots
		internal sealed class Writer
		{
			private readonly PrismWriter prisms = new PrismWriter();
			private readonly List<int> slots = new List<int>();

			private void Slot(int slot, int faces)
			{
				while (slots.Count < faces)
				{
					slots.Add(slot);
				}
			}

			private int Faces => prisms.Mesh.FaceCount;

			public void Prism(List<Vector2> poly, float y0, float y1, Color colour, int slot)
			{
				prisms.Prism(poly, y0, y1, colour, colour, colour);
				Slot(slot, Faces);
			}

			public void Walls(List<Vector2> poly, float y0, float y1, Color colour, int slot, bool outward = true)
			{
				prisms.Walls(poly, y0, y1, outward, colour);
				Slot(slot, Faces);
			}

			public void Cap(List<Vector2> poly, float y, bool up, Color colour, int slot)
			{
				prisms.Cap(poly, y, up, colour);
				Slot(slot, Faces);
			}

			public void Ring(List<Vector2> a, List<Vector2> b, float y, bool up, Color colour, int slot)
			{
				prisms.Ring(a, b, y, up, colour);
				Slot(slot, Faces);
			}

			/// Faces between two outlines of the same count at two heights, facing out of the first and down
			public void Between(List<Vector2> a, float ya, List<Vector2> b, float yb, Color colour, int slot)
			{
				int n = Mathf.Min(a.Count, b.Count);
				for (int k = 0; k < n; k++)
				{
					Vector2 a0 = a[k], a1 = a[(k + 1) % n], b0 = b[k], b1 = b[(k + 1) % n];
					Vector2 edge = a1 - a0;
					Vector3 facing = new Vector3(edge.y, 0, -edge.x).normalized + Vector3.down * 0.5f;
					prisms.Polygon(new[] { new Vector3(a0.x, ya, a0.y), new Vector3(a1.x, ya, a1.y), new Vector3(b1.x, yb, b1.y), new Vector3(b0.x, yb, b0.y) }, facing, colour);
				}
				Slot(slot, Faces);
			}

			/// A box standing on the wall at middle: across it along the wall, out from it by its depth, from y0 to y1
			/// One face through the points, turned to face facing
			public void Face(IList<Vector3> points, Vector3 facing, Color colour, int slot)
			{
				prisms.Polygon(points, facing, colour);
				Slot(slot, Faces);
			}

			public void Box(Vector2 middle, Vector2 along, Vector2 out1, float depth, float across, float y0, float y1, float proud, Color colour, int slot)
			{
				Vector2 back = middle + out1 * (proud - depth), front = middle + out1 * proud;
				List<Vector2> poly = new List<Vector2>
				{
					back - along * across / 2, back + along * across / 2, front + along * across / 2, front - along * across / 2,
				};
				// (counter-clockwise in plan, as the prisms take their outlines)
				if ((poly[1].x - poly[0].x) * (poly[2].y - poly[0].y) - (poly[1].y - poly[0].y) * (poly[2].x - poly[0].x) < 0)
				{
					poly.Reverse();
				}

				boxes.Add(new Kept { Poly = poly, Y0 = y0, Y1 = y1, Colour = colour, Slot = slot, Along = along, Out = out1, Square = Mathf.Abs(Vector2.Dot(along, out1)) < 1e-3f });
			}

			/// A box kept until Finish, when the part's boxes are known together (BoxSeparation)
			private struct Kept
			{
				public List<Vector2> Poly;
				public float Y0, Y1;
				public Color Colour;
				public int Slot;
				public Vector2 Along, Out;
				public bool Square;
			}

			private readonly List<Kept> boxes = new List<Kept>();

			/// Draws the kept boxes. Those standing square to one another (a front's frame, glass and boards; the same frame
			/// turned a quarter) are first put through BoxSeparation in their shared frame, so no face of one is drawn in a
			/// face of another; a box it changed is redrawn from its new corners, the rest exactly as they were given
			private void DrawBoxes()
			{
				bool[] done = new bool[boxes.Count];
				for (int first = 0; first < boxes.Count; first++)
				{
					if (done[first] || !boxes[first].Square)
					{
						continue;
					}

					// The frame: the first box's along, turned into the first quarter so its quarter turns share it
					float turn = Mathf.Repeat(Mathf.Atan2(boxes[first].Along.y, boxes[first].Along.x), Mathf.PI / 2);
					Vector2 e1 = new Vector2(Mathf.Cos(turn), Mathf.Sin(turn)), e2 = new Vector2(-e1.y, e1.x);
					List<int> group = new List<int>();
					for (int k = first; k < boxes.Count; k++)
					{
						float across = Mathf.Abs(Vector2.Dot(boxes[k].Along.normalized, e1));
						if (!done[k] && boxes[k].Square && (across < 1e-3f || across > 1 - 1e-6f))
						{
							group.Add(k);
							done[k] = true;
						}
					}

					if (group.Count < 2)
					{
						continue;
					}

					Vector3[] min = new Vector3[group.Count], max = new Vector3[group.Count];
					int[] look = new int[group.Count], backs = new int[group.Count];
					for (int g = 0; g < group.Count; g++)
					{
						Kept box = boxes[group[g]];
						// Its back stands against the wall it is fixed to: where two backs lie together there, the later is
						// pushed into the wall, not pulled off it, which would leave a slit behind the box
						bool alongE1 = Mathf.Abs(Vector2.Dot(box.Out, e1)) > 0.5f;
						backs[g] = BoxSeparation.FaceBit(alongE1 ? 0 : 2, Vector2.Dot(box.Out, alongE1 ? e1 : e2) < 0);
						min[g] = new Vector3(float.MaxValue, box.Y0, float.MaxValue);
						max[g] = new Vector3(float.MinValue, box.Y1, float.MinValue);
						foreach (Vector2 corner in box.Poly)
						{
							float u = Vector2.Dot(corner, e1), v = Vector2.Dot(corner, e2);
							min[g] = new Vector3(Mathf.Min(min[g].x, u), box.Y0, Mathf.Min(min[g].z, v));
							max[g] = new Vector3(Mathf.Max(max[g].x, u), box.Y1, Mathf.Max(max[g].z, v));
						}

						look[g] = (box.Colour, box.Slot).GetHashCode() | 1;
					}

					bool[] moved = BoxSeparation.Apply(min, max, look, BoxSeparation.Inset, null, 0, backs);
					for (int g = 0; g < group.Count; g++)
					{
						if (!moved[g])
						{
							continue;
						}

						Kept box = boxes[group[g]];
						box.Poly = new List<Vector2> { e1 * min[g].x + e2 * min[g].z, e1 * max[g].x + e2 * min[g].z, e1 * max[g].x + e2 * max[g].z, e1 * min[g].x + e2 * max[g].z };
						box.Y0 = min[g].y;
						box.Y1 = max[g].y;
						boxes[group[g]] = box;
					}
				}

				foreach (Kept box in boxes)
				{
					prisms.Prism(box.Poly, box.Y0, box.Y1, box.Colour, box.Colour, box.Colour);
					Slot(box.Slot, Faces);
				}

				boxes.Clear();
			}

			public MeshData Finish()
			{
				DrawBoxes();
				MeshData mesh = prisms.Finish(null);
				mesh.FaceAttrs.Set("material", slots.ToArray());
				return mesh;
			}
		}
	}

	/// One of the city's tall buildings' parts (TowerParts), for the village kit's graphs (VillageKit)
	[GeoNode("Building/Tower Part")]
	public class TowerPartNode : GeoNode
	{
		public override void Define()
		{
			Setting("Part", "Storey", System.Enum.GetNames(typeof(TowerParts.Part)));
			InColor("Color", FloorsNode.White);
			OutGeometry("Mesh");
		}

		public override void Run(NodeContext ctx)
		{
			TowerParts.Part part = (TowerParts.Part)System.Enum.Parse(typeof(TowerParts.Part), ctx.Setting("Part"));
			ctx.Set("Mesh", new Geometry { Mesh = TowerParts.Build(part, ctx.Color("Color")) });
		}
	}
}
