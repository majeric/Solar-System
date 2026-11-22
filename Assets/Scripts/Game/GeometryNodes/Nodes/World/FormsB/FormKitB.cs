using System;
using System.Collections.Generic;
using UnityEngine;
using GeometryNodes;

namespace Heliopause.GeometryNodes
{
	/// Which sides of a box to write: a box standing on something needs no bottom, one under a roof no top
	[Flags]
	public enum BoxSides
	{
		None = 0, Front = 1, Back = 2, Left = 4, Right = 8, Top = 16, Bottom = 32,
		Walls = Front | Back | Left | Right,
		Standing = Walls | Top,
		All = Standing | Bottom,
	}

	/// The small drawing kit Saltmere's, Carrowmoor's and Appleforth's building forms share: boxes, flat quads on a
	/// wall, windows, roofs, solar panels and shrubs, all written as flat-coloured faces into a PrismWriter. Front is
	/// +z, a building stands on y = 0 and is centred on x = 0, z = 0.
	public static class FormKitB
	{
		// The solarpunk base: light walls, blue glass (alpha 0 so the shaders leave it clean), pale roofs, cyan only
		// for railings, green for everything planted
		public static readonly Color White = new(0.97f, 0.97f, 0.96f);
		public static readonly Color Cream = new(0.95f, 0.92f, 0.85f);
		public static readonly Color Glass = new(0.20f, 0.42f, 0.68f, 0);
		public static readonly Color Railing = new(0.45f, 0.86f, 0.95f, 0);
		public static readonly Color Stone = new(0.62f, 0.60f, 0.56f);
		public static readonly Color DarkStone = new(0.46f, 0.45f, 0.43f);
		public static readonly Color Wood = new(0.56f, 0.41f, 0.28f);
		public static readonly Color DarkWood = new(0.38f, 0.28f, 0.20f);
		public static readonly Color LightWood = new(0.80f, 0.68f, 0.50f);
		public static readonly Color Roof = PitchedRoofNode.Pale;
		public static readonly Color Panel = PitchedRoofNode.Panel;
		public static readonly Color Green = new(0.36f, 0.58f, 0.27f);
		public static readonly Color Hedge = new(0.28f, 0.48f, 0.23f);
		public static readonly Color Dark = new(0.14f, 0.15f, 0.17f);

		public static Vector3 V(float x, float y, float z) => new(x, y, z);

		/// How thick a quad laid on its own is (m): a window's frame, glass and mullion, a door, a panel or a sign stand off their wall in
		/// steps of 2 cm, so each is a plate this thick behind its face, its face where it was and a hair clear of the step behind it
		/// (Majeric, 2026-11-20: "not have any planes"; they were sheets the finish closed with a back face)
		public const float Sheet = 0.012f;

		/// A flat quad on a plane of constant z, facing s (+1 front, -1 back): a face of the solid being written, or on its own a plate
		/// Sheet thick behind it
		public static void QuadZ(PrismWriter w, float x0, float x1, float y0, float y1, float z, int s, Color c) =>
			Quad(w, new[] { V(x0, y0, z), V(x1, y0, z), V(x1, y1, z), V(x0, y1, z) }, new Vector3(0, 0, s), c);

		/// A flat quad on a plane of constant x, facing s, as QuadZ
		public static void QuadX(PrismWriter w, float z0, float z1, float y0, float y1, float x, int s, Color c) =>
			Quad(w, new[] { V(x, y0, z0), V(x, y0, z1), V(x, y1, z1), V(x, y1, z0) }, new Vector3(s, 0, 0), c);

		/// A flat quad on a plane of constant y, facing s (+1 up), as QuadZ
		public static void QuadY(PrismWriter w, float x0, float x1, float z0, float z1, float y, int s, Color c) =>
			Quad(w, new[] { V(x0, y, z0), V(x1, y, z0), V(x1, y, z1), V(x0, y, z1) }, new Vector3(0, s, 0), c);

		private static void Quad(PrismWriter w, Vector3[] points, Vector3 facing, Color c)
		{
			if (FormMesh.Inside(w))
			{
				FormMesh.Poly(w, points, facing, c);
			}
			else
			{
				FormMesh.Slab(w, points, facing, Sheet, c, c);
			}
		}

		/// A flat outline that may be concave (a stepped gable), ear-clipped, facing the way given
		public static void Fill(PrismWriter w, List<Vector3> points, Vector3 facing, Color c)
		{
			MeshData temp = new MeshData();
			FillCurveNode.Fill(temp, points);
			for (int f = 0; f < temp.FaceCount; f++)
			{
				List<Vector3> face = new List<Vector3>();
				for (int i = 0; i < temp.FaceSize[f]; i++)
				{
					face.Add(temp.Positions[temp.Corner(f, i)]);
				}

				FormMesh.Poly(w, face, facing, c);
			}
		}

		private struct KeptBox
		{
			public PrismWriter Writer;
			public Vector3 Min, Max;
			public Color Colour;
			public BoxSides Sides;
			public Color? Top;
		}

		/// The boxes of the form being built on this thread, kept from KeepBoxes to DrawBoxes; null when none is
		[System.ThreadStatic] private static List<KeptBox> kept;

		/// From here until DrawBoxes, boxes are kept, not drawn, so that a form's boxes are known together, whichever of
		/// its drawings (walls, roof, details) each belongs to. A box that is part of a larger solid being written is
		/// drawn at once as before, to stay in that solid
		public static void KeepBoxes() => kept = new List<KeptBox>();

		/// Draws the kept boxes, first putting them through BoxSeparation in the order they were made: a later box's
		/// face lying in an earlier box's, facing the same way and of another colour, is pulled inside it, so the two
		/// don't fight. Structure is written before what is fixed to it, so it is the structure's face that shows
		public static void DrawBoxes()
		{
			List<KeptBox> boxes = kept;
			kept = null;
			if (boxes == null || boxes.Count == 0)
			{
				return;
			}

			Vector3[] min = new Vector3[boxes.Count], max = new Vector3[boxes.Count];
			int[] look = new int[boxes.Count], faces = new int[boxes.Count];
			for (int i = 0; i < boxes.Count; i++)
			{
				min[i] = boxes[i].Min;
				max[i] = boxes[i].Max;
				look[i] = boxes[i].Colour.GetHashCode() | 1;
				BoxSides sides = boxes[i].Sides;
				faces[i] = ((sides & BoxSides.Right) != 0 ? BoxSeparation.FaceBit(0, true) : 0) | ((sides & BoxSides.Left) != 0 ? BoxSeparation.FaceBit(0, false) : 0)
					| ((sides & BoxSides.Top) != 0 ? BoxSeparation.FaceBit(1, true) : 0) | ((sides & BoxSides.Bottom) != 0 ? BoxSeparation.FaceBit(1, false) : 0)
					| ((sides & BoxSides.Front) != 0 ? BoxSeparation.FaceBit(2, true) : 0) | ((sides & BoxSides.Back) != 0 ? BoxSeparation.FaceBit(2, false) : 0);
			}

			BoxSeparation.Apply(min, max, look, BoxSeparation.Inset, faces);
			for (int i = 0; i < boxes.Count; i++)
			{
				Box(boxes[i].Writer, min[i], max[i], boxes[i].Colour, boxes[i].Sides, boxes[i].Top);
			}
		}

		/// A closed box between two corners, the sides given
		public static void Box(PrismWriter w, Vector3 min, Vector3 max, Color c, BoxSides sides = BoxSides.Standing, Color? top = null)
		{
			if (max.x - min.x < 1e-4f || max.y - min.y < 1e-4f || max.z - min.z < 1e-4f)
			{
				return;
			}

			if (kept != null && !FormMesh.Inside(w))
			{
				kept.Add(new KeptBox { Writer = w, Min = min, Max = max, Colour = c, Sides = sides, Top = top });
				return;
			}

			FormMesh.Begin(w);
			if ((sides & BoxSides.Front) != 0)
			{
				QuadZ(w, min.x, max.x, min.y, max.y, max.z, 1, c);
			}
			if ((sides & BoxSides.Back) != 0)
			{
				QuadZ(w, min.x, max.x, min.y, max.y, min.z, -1, c);
			}
			if ((sides & BoxSides.Left) != 0)
			{
				QuadX(w, min.z, max.z, min.y, max.y, min.x, -1, c);
			}
			if ((sides & BoxSides.Right) != 0)
			{
				QuadX(w, min.z, max.z, min.y, max.y, max.x, 1, c);
			}
			if ((sides & BoxSides.Top) != 0)
			{
				QuadY(w, min.x, max.x, min.z, max.z, max.y, 1, top ?? c);
			}
			if ((sides & BoxSides.Bottom) != 0)
			{
				QuadY(w, min.x, max.x, min.z, max.z, min.y, -1, c);
			}

			FormMesh.End(w);
		}

		public static void Box(PrismWriter w, float x0, float x1, float y0, float y1, float z0, float z1, Color c, BoxSides sides = BoxSides.Standing, Color? top = null) =>
			Box(w, V(x0, y0, z0), V(x1, y1, z1), c, sides, top);

		/// How far below a threshold a stoop's steps run on (m): the buildings stand on a level yard or pad (FarmPlanner.YardPads,
		/// Heroes.Pads), so this covers the fall left at its banked edge, and the ground a model meets when it is looked at alone on rough
		/// ground: on the Model Review's 12 degree slope with 2.6 m bumps a door stood up to 2.3 m over the grass and the old 1.1 m of steps
		/// stopped short (Majeric's review: "Stairs don't extend to the ground"). The flight runs out about 5 m, under the ground where it is level
		public const float StoopDepth = 2.5f;

		/// Stone steps out from an edge at z, facing s along z, width wide centred on x: each a riser down from the threshold top and a
		/// tread further out, every one standing on bottom, so they run on below the floor line and meet falling ground wherever it
		/// drops away; on level ground they lie under it (Majeric's review: "steps, stairs and ramps must reach the ground")
		public static void StoopZ(PrismWriter w, float x, float z, int s, float wide, float top, Color c, float depth = StoopDepth)
		{
			float bottom = top - depth;
			for (int k = 1; top - k * HumanScale.Riser > bottom + 0.01f; k++)
			{
				float z0 = z + s * HumanScale.Tread * (k - 1), z1 = z + s * HumanScale.Tread * k;
				Box(w, x - wide / 2, x + wide / 2, bottom, top - k * HumanScale.Riser, Mathf.Min(z0, z1), Mathf.Max(z0, z1), c, BoxSides.All);
			}
		}

		/// The same out from an edge at x, facing s along x, wide centred on z
		public static void StoopX(PrismWriter w, float z, float x, int s, float wide, float top, Color c, float depth = StoopDepth)
		{
			float bottom = top - depth;
			for (int k = 1; top - k * HumanScale.Riser > bottom + 0.01f; k++)
			{
				float x0 = x + s * HumanScale.Tread * (k - 1), x1 = x + s * HumanScale.Tread * k;
				Box(w, Mathf.Min(x0, x1), Mathf.Max(x0, x1), bottom, top - k * HumanScale.Riser, z - wide / 2, z + wide / 2, c, BoxSides.All);
			}
		}

		/// A window on a wall facing s along z: a frame quad, the glass on it and a mullion down the middle
		public static void WindowZ(PrismWriter w, float cx, float cy, float z, int s, float ww, float wh, Color frame, Color glass)
		{
			QuadZ(w, cx - ww / 2 - 0.07f, cx + ww / 2 + 0.07f, cy - wh / 2 - 0.07f, cy + wh / 2 + 0.07f, z + s * 0.02f, s, frame);
			QuadZ(w, cx - ww / 2, cx + ww / 2, cy - wh / 2, cy + wh / 2, z + s * 0.04f, s, glass);
			QuadZ(w, cx - 0.025f, cx + 0.025f, cy - wh / 2, cy + wh / 2, z + s * 0.05f, s, frame);
		}

		/// A window on a wall facing s along x
		public static void WindowX(PrismWriter w, float cz, float cy, float x, int s, float ww, float wh, Color frame, Color glass)
		{
			QuadX(w, cz - ww / 2 - 0.07f, cz + ww / 2 + 0.07f, cy - wh / 2 - 0.07f, cy + wh / 2 + 0.07f, x + s * 0.02f, s, frame);
			QuadX(w, cz - ww / 2, cz + ww / 2, cy - wh / 2, cy + wh / 2, x + s * 0.04f, s, glass);
			QuadX(w, cz - 0.025f, cz + 0.025f, cy - wh / 2, cy + wh / 2, x + s * 0.05f, s, frame);
		}

		/// A flat door-shaped quad with a round head (an arch) on a wall facing s along z
		public static void ArchZ(PrismWriter w, float cx, float y0, float width, float height, float z, int s, Color c, int steps = 6)
		{
			float r = width / 2;
			float spring = height - r;
			List<Vector3> pts = new List<Vector3> { V(cx - r, y0, z), V(cx + r, y0, z) };
			for (int i = 0; i <= steps; i++)
			{
				float a = Mathf.PI * i / steps;
				pts.Add(V(cx + Mathf.Cos(a) * r, y0 + spring + Mathf.Sin(a) * r, z));
			}

			FormMesh.Poly(w, pts, new Vector3(0, 0, s), c);
		}

		/// A roof over an eave rectangle (half sizes hx, hz about cx, cz, at height yEave) rising to a ridge along x of
		/// half length rl and height yRidge: a gable when rl = hx, a hip when it is shorter. Slopes face out and up, the
		/// ends are written in end colour when they are vertical, and a flat soffit closes the underside.
		public static void RoofX(PrismWriter w, float cx, float cz, float hx, float hz, float yEave, float yRidge, float rl, Color slope, Color end, bool soffit = true)
		{
			FormMesh.Begin(w);
			rl = Mathf.Clamp(rl, 0, hx);
			float rise = yRidge - yEave;
			Vector3 a = V(cx - hx, yEave, cz + hz), b = V(cx + hx, yEave, cz + hz), c = V(cx + hx, yEave, cz - hz), d = V(cx - hx, yEave, cz - hz);
			Vector3 rf0 = V(cx - rl, yRidge, cz), rf1 = V(cx + rl, yRidge, cz);
			FormMesh.Poly(w, new[] { a, b, rf1, rf0 }, new Vector3(0, hz, rise), slope);
			FormMesh.Poly(w, new[] { c, d, rf0, rf1 }, new Vector3(0, hz, -rise), slope);
			bool hip = hx > rl + 1e-3f;
			Color endC = hip ? slope : end;
			float lean = hip ? (hx - rl) / Mathf.Max(0.01f, rise) : 0;
			FormMesh.Poly(w, new[] { d, a, rf0 }, new Vector3(-1, lean, 0), endC);
			FormMesh.Poly(w, new[] { b, c, rf1 }, new Vector3(1, lean, 0), endC);
			if (soffit)
			{
				FormMesh.Poly(w, new[] { d, c, b, a }, Vector3.down, end);
			}

			FormMesh.End(w);
		}

		/// A roof whose ridge runs along z (a gable facing front): the same with x and z swapped
		public static void RoofZ(PrismWriter w, float cx, float cz, float hx, float hz, float yEave, float yRidge, Color slope, Color end, bool soffit = true)
		{
			FormMesh.Begin(w);
			float rise = yRidge - yEave;
			Vector3 a = V(cx - hx, yEave, cz + hz), b = V(cx + hx, yEave, cz + hz), c = V(cx + hx, yEave, cz - hz), d = V(cx - hx, yEave, cz - hz);
			Vector3 f = V(cx, yRidge, cz + hz), r = V(cx, yRidge, cz - hz);
			FormMesh.Poly(w, new[] { d, a, f, r }, new Vector3(-rise, hx, 0), slope);
			FormMesh.Poly(w, new[] { b, c, r, f }, new Vector3(rise, hx, 0), slope);
			FormMesh.Poly(w, new[] { a, b, f }, Vector3.forward, end);
			FormMesh.Poly(w, new[] { c, d, r }, Vector3.back, end);
			if (soffit)
			{
				FormMesh.Poly(w, new[] { d, c, b, a }, Vector3.down, end);
			}

			FormMesh.End(w);
		}

		/// A rounded rectangle at height y, its corners turned in three steps of radius r: the outline of a planted roof or eave in the
		/// house style, which has no pitched roofs (Majeric, 2026-11-21: "no pitched roofs at all"; docs/solarpunk-building-review.md)
		public static List<Vector3> Rounded(float x0, float x1, float z0, float z1, float y, float r)
		{
			List<Vector3> points = new List<Vector3>();
			(float cx, float cz, float a0)[] corners = { (x1 - r, z0 + r, -90), (x1 - r, z1 - r, 0), (x0 + r, z1 - r, 90), (x0 + r, z0 + r, 180) };
			foreach ((float cx, float cz, float a0) in corners)
			{
				for (int i = 0; i <= 3; i++)
				{
					float a = (a0 + i * 30) * Mathf.Deg2Rad;
					points.Add(V(cx + Mathf.Cos(a) * r, y, cz + Mathf.Sin(a) * r));
				}
			}

			return points;
		}

		/// A planted roof or eave: a slab thick under its top at y, the rounded outline, a planted top over a timber edge and underside
		public static void PlantedRoof(PrismWriter w, float x0, float x1, float z0, float z1, float y, float thick, float r) =>
			FormMesh.Slab(w, Rounded(x0, x1, z0, z1, y, r), Vector3.up, thick, Green, LightWood);

		/// A planted barrel vault running along z from z0 to z1, over x from cx - half to cx + half, springing at y and rising rise: one closed
		/// solid, its curve turf, its two ends glass (Carrowmoor's round glass ends), its underside timber. A roof with no pitch for the
		/// forms that had one (Majeric, 2026-11-21: "no pitched roofs at all")
		public static void PlantedVaultZ(PrismWriter w, float cx, float half, float z0, float z1, float y, float rise, int segments = 8)
		{
			// (the springings exactly at y: cos and sin of pi in floats leave a hair of height there, which after the finish's slide could
			// weld apart from the underside's corner and be capped as a sliver, depending only on how many solids came before)
			Vector3 At(int k, float z)
			{
				if (k == 0 || k == segments)
				{
					return V(cx + (k == 0 ? half : -half), y, z);
				}

				float a = Mathf.PI * k / segments;
				return V(cx + Mathf.Cos(a) * half, y + Mathf.Sin(a) * rise, z);
			}

			List<Vector3> front = new List<Vector3>(), back = new List<Vector3>();
			FormMesh.Begin(w);
			for (int k = 0; k <= segments; k++)
			{
				front.Add(At(k, z1));
				back.Add(At(k, z0));
				if (k < segments)
				{
					float a = Mathf.PI * (k + 0.5f) / segments;
					FormMesh.Poly(w, new[] { At(k, z1), At(k, z0), At(k + 1, z0), At(k + 1, z1) }, new Vector3(Mathf.Cos(a) * rise, Mathf.Sin(a) * half, 0), Tone(Green, 0.95f + 0.1f * Hash(k, 7)));
				}
			}

			FormMesh.Poly(w, front, Vector3.forward, Glass);
			FormMesh.Poly(w, back, Vector3.back, Glass);
			FormMesh.Poly(w, new[] { V(cx - half, y, z0), V(cx + half, y, z0), V(cx + half, y, z1), V(cx - half, y, z1) }, Vector3.down, LightWood);
			FormMesh.End(w);
		}

		/// A solar panel on a flat roof at y, from x0 to x1, tilted up from zFront to zBack, on four timber legs; a plate, not a sheet
		public static void SolarOnLegs(PrismWriter w, float x0, float x1, float zFront, float zBack, float y)
		{
			float lo = Mathf.Min(x0, x1), hi = Mathf.Max(x0, x1);
			FormMesh.Slab(w, new[] { V(lo, y + 0.38f, zFront), V(hi, y + 0.38f, zFront), V(hi, y + 0.98f, zBack), V(lo, y + 0.98f, zBack) },
				new Vector3(0, zFront - zBack, 0.6f), 0.06f, Panel, Tone(Panel, 0.7f));
			foreach (float x in new[] { lo + 0.15f, hi - 0.15f })
			{
				Box(w, x - 0.05f, x + 0.05f, y + 0.002f, y + 0.9f, zBack + 0.05f, zBack + 0.15f, LightWood, BoxSides.All);
				Box(w, x - 0.05f, x + 0.05f, y + 0.002f, y + 0.33f, zFront - 0.15f, zFront - 0.05f, LightWood, BoxSides.All);
			}
		}

		/// A solar panel laid on a roof slope given by four of its corners, lifted 4 cm along its normal
		public static void PanelOn(PrismWriter w, Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, Color c)
		{
			Vector3 n = Vector3.Cross(p1 - p0, p3 - p0).normalized;
			if (n.y < 0)
			{
				n = -n;
			}

			Vector3 lift = n * 0.04f;
			FormMesh.Poly(w, new[] { p0 + lift, p1 + lift, p2 + lift, p3 + lift }, n, c);
		}

		/// A chimney stack with a cap
		public static void Chimney(PrismWriter w, float x, float z, float y0, float y1, float size, Color stone, Color cap)
		{
			Box(w, x - size / 2, x + size / 2, y0, y1, z - size / 2, z + size / 2, stone, BoxSides.Walls);
			Box(w, x - size / 2 - 0.06f, x + size / 2 + 0.06f, y1, y1 + 0.12f, z - size / 2 - 0.06f, z + size / 2 + 0.06f, cap, BoxSides.Standing | BoxSides.Bottom);
		}

		/// A low-poly shrub: a squashed dome of six sides standing at a point. Colour varies by face so a row of
		/// them is not a row of identical lumps.
		public static void Shrub(PrismWriter w, Vector3 at, float radius, float height, Color c, int seed)
		{
			FormMesh.Begin(w);
			const int n = 6;
			Vector3[] low = new Vector3[n];
			Vector3[] mid = new Vector3[n];
			float turn = (seed % 7) * 0.2f;
			for (int i = 0; i < n; i++)
			{
				float a = turn + i * Mathf.PI * 2 / n;
				low[i] = at + V(Mathf.Cos(a) * radius * 0.7f, 0, Mathf.Sin(a) * radius * 0.7f);
				float a2 = a + Mathf.PI / n;
				mid[i] = at + V(Mathf.Cos(a2) * radius, height * 0.5f, Mathf.Sin(a2) * radius);
			}

			Vector3 apex = at + V(0, height, 0);
			for (int i = 0; i < n; i++)
			{
				int j = (i + 1) % n;
				Color shade = Tone(c, 0.88f + 0.12f * ((i + seed) % 3) / 2f);
				Vector3 mouth = (low[i] + low[j] + mid[i] + mid[j]) / 4 - at;
				FormMesh.Poly(w, new[] { low[i], low[j], mid[j], mid[i] }, new Vector3(mouth.x, 0.2f, mouth.z), shade);
				Vector3 crown = (mid[i] + mid[j] + apex) / 3 - at;
				FormMesh.Poly(w, new[] { mid[i], mid[j], apex }, new Vector3(crown.x, 1, crown.z), Tone(c, 1.08f));
			}

			FormMesh.End(w);
		}

		/// A colour scaled lighter or darker, opaque
		public static Color Tone(Color c, float k) => new(Mathf.Clamp01(c.r * k), Mathf.Clamp01(c.g * k), Mathf.Clamp01(c.b * k), c.a);

		/// A planter along x: a wood box and a green top, from z to z + depth
		public static void Planter(PrismWriter w, float cx, float y, float z, float length, float depth, Color box, Color plants)
		{
			Box(w, cx - length / 2, cx + length / 2, y, y + 0.22f, z, z + depth, box, BoxSides.Walls);
			Box(w, cx - length / 2 + 0.03f, cx + length / 2 - 0.03f, y + 0.22f, y + 0.4f, z + 0.03f, z + depth - 0.03f, plants, BoxSides.Standing);
		}

		/// A 0 to 1 number from a seed and a salt, the same everywhere
		public static float Hash(int seed, int salt)
		{
			unchecked
			{
				uint h = (uint)(seed * 73856093) ^ (uint)(salt * 19349663);
				h ^= h >> 13;
				h *= 0x5bd1e995;
				h ^= h >> 15;
				return (h & 0xFFFFFF) / (float)0x1000000;
			}
		}
	}
}
