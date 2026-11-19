using UnityEngine;
using GeometryNodes;
using static Heliopause.GeometryNodes.FormKitB;

namespace Heliopause.GeometryNodes
{
	/// Carrowmoor's turf-roofed house (Alpine and Norwegian farm houses): a stone ground floor with the timber upper
	/// storeys jettied out over it at front and back, a balcony on the front, and a steep, thick turf roof whose
	/// strips of green differ, with a ridge log, bargeboards, a stone chimney and a patch of solar. The roof
	/// overhangs the walls on all sides, so the house fills its block to the eaves.
	[GeoNode("World/Turf House")]
	public class TurfHouseNode : FormNodeB
	{
		protected override float DefaultWidth => 14;
		protected override float DefaultDepth => 11;
		protected override int DefaultStoreys => 2;

		private const float StoneHeight = 2.9f;
		private const float UpperHeight = 2.7f;
		private const float Thick = 0.25f;
		private const float Slope = 0.8f;

		protected override float Build(NodeContext ctx, FormSpec f, FormParts parts)
		{
			float hx = f.Width / 2, hz = f.Depth / 2;
			int storeys = Mathf.Clamp(f.Storeys, 1, 3);
			float ux = hx - 0.9f;
			float uz = hz - 0.8f;
			float sz = storeys > 1 ? uz - 0.3f : uz;
			float hu = StoneHeight + (storeys - 1) * UpperHeight;
			float ez = uz;
			float eaveBottom = hu - Slope * (hz - ez);
			float ridgeBottom = hu + Slope * ez;
			float ridgeTop = ridgeBottom + Thick;
			Color timber = Tone(Wood, 0.92f + 0.16f * f.Rnd(1));
			PrismWriter wall = parts.Walls;

			// The stone ground floor on its plinth, then the timber storeys jettied over it
			Box(wall, -ux, ux, -0.5f, StoneHeight, -sz, sz, Stone, storeys > 1 ? BoxSides.Walls : BoxSides.Walls);
			Box(wall, -ux - 0.05f, ux + 0.05f, -0.5f, 0.45f, -sz - 0.05f, sz + 0.05f, DarkStone, BoxSides.Standing);
			if (storeys > 1)
			{
				Box(wall, -ux, ux, StoneHeight, hu, -uz, uz, timber, BoxSides.Walls | BoxSides.Bottom);
				// Corbels under the jetty at the front corners
				Box(wall, -ux, -ux + 0.25f, StoneHeight - 0.4f, StoneHeight, sz, uz, DarkWood, BoxSides.Standing);
				Box(wall, ux - 0.25f, ux, StoneHeight - 0.4f, StoneHeight, sz, uz, DarkWood, BoxSides.Standing);
			}

			// The gable ends, up to the underside of the roof: timber above a stone floor, stone if there is only one
			Color gableColour = storeys > 1 ? timber : Stone;
			FormMesh.Poly(wall, new[] { V(ux, hu, -ez), V(ux, hu, ez), V(ux, ridgeBottom, 0) }, Vector3.right, gableColour);
			FormMesh.Poly(wall, new[] { V(-ux, hu, ez), V(-ux, hu, -ez), V(-ux, ridgeBottom, 0) }, Vector3.left, gableColour);

			Roof(parts.Roof, f, hx, hz, eaveBottom, ridgeBottom, ridgeTop, ux);
			Details(parts.Details, f, storeys, ux, uz, sz, hz, hu, ridgeBottom, timber);
			return ridgeTop + 0.9f;
		}

		private static void Roof(PrismWriter roof, FormSpec f, float hx, float hz, float eaveBottom, float ridgeBottom, float ridgeTop, float ux)
		{
			float eaveTop = eaveBottom + Thick;
			// The turf, in strips along the roof, each a slightly different green
			int strips = Mathf.Clamp(Mathf.RoundToInt(f.Width / 1.5f), 4, 14);
			for (int side = 0; side < 2; side++)
			{
				float sz = side == 0 ? 1 : -1;
				for (int i = 0; i < strips; i++)
				{
					float x0 = Mathf.Lerp(-hx, hx, i / (float)strips);
					float x1 = Mathf.Lerp(-hx, hx, (i + 1) / (float)strips);
					float shade = 0.9f + 0.2f * f.Rnd(100 + i * 2 + side);
					Color turf = new Color(0.28f * shade, 0.46f * (0.95f + 0.1f * f.Rnd(200 + i)), 0.20f * shade);
					FormMesh.Poly(roof, new[] { V(x0, eaveTop, sz * hz), V(x1, eaveTop, sz * hz), V(x1, ridgeTop, 0), V(x0, ridgeTop, 0) }, new Vector3(0, 1, sz * Slope), turf);
				}

				// Underside, the fascia at the eave and the bargeboards at both ends
				FormMesh.Poly(roof, new[] { V(-hx, eaveBottom, sz * hz), V(hx, eaveBottom, sz * hz), V(hx, ridgeBottom, 0), V(-hx, ridgeBottom, 0) }, new Vector3(0, -1, -sz * Slope), DarkWood);
				QuadZ(roof, -hx, hx, eaveBottom, eaveTop, sz * hz, (int)sz, Wood);
				foreach (int end in new[] { -1, 1 })
				{
					FormMesh.Poly(roof, new[] { V(end * hx, ridgeBottom, 0), V(end * hx, ridgeTop, 0), V(end * hx, eaveTop, sz * hz), V(end * hx, eaveBottom, sz * hz) }, new Vector3(end, 0, 0), Wood);
				}
			}

			// The ridge log, a stone chimney through the turf, and solar on the front slope
			Box(roof, -hx, hx, ridgeTop, ridgeTop + 0.16f, -0.14f, 0.14f, DarkWood, BoxSides.Standing);
			Chimney(roof, ux * 0.55f, 0f, ridgeBottom - 0.2f, ridgeTop + 0.9f, 0.7f, Stone, DarkStone);
			float xa = -ux * 0.7f, xb = ux * 0.2f;
			if (xb - xa > 1.5f)
			{
				float s0 = 0.28f, s1 = 0.82f;
				Vector3 a0 = V(xa, Mathf.Lerp(eaveTop, ridgeTop, s0), Mathf.Lerp(hz, 0, s0)), a1 = V(xb, a0.y, a0.z);
				Vector3 b0 = V(xa, Mathf.Lerp(eaveTop, ridgeTop, s1), Mathf.Lerp(hz, 0, s1)), b1 = V(xb, b0.y, b0.z);
				PanelOn(roof, a0, a1, b1, b0, Panel);
			}
		}

		private static void Details(PrismWriter d, FormSpec f, int storeys, float ux, float uz, float sz, float hz, float hu, float ridgeBottom, Color timber)
		{
			// Ground floor: an arched plank door under a stone lintel, a small deep window, steps
			float doorX = -ux * 0.4f;
			// (the two steps stand on stone below the floor line and a flight runs on down from them, so on falling ground the stair still
			// reaches it: Majeric's review, "Stairs don't reach all the way to the ground")
			Box(d, doorX - 0.75f, doorX + 0.75f, -StoopDepth, 0.4f, sz, sz + 0.4f, Stone, BoxSides.All);
			Box(d, doorX - 0.9f, doorX + 0.9f, -StoopDepth, 0.2f, sz + 0.4f, sz + 0.8f, Stone, BoxSides.All);
			StoopZ(d, doorX, sz + 0.8f, 1, 1.8f, 0.2f, Stone);
			ArchZ(d, doorX, 0.4f, 1.3f, 2.3f, sz + 0.02f, 1, DarkStone);
			ArchZ(d, doorX, 0.4f, 1.1f, 2.2f, sz + 0.04f, 1, Wood);
			QuadZ(d, doorX - 0.05f, doorX + 0.05f, 0.4f, 2.3f, sz + 0.05f, 1, DarkWood);
			float winX = ux * 0.42f;
			WindowZ(d, winX, 1.7f, sz, 1, 1.0f, 1.2f, White, Glass);
			Planter(d, winX, 0.85f, sz, 1.3f, 0.3f, DarkWood, Green);
			WindowX(d, 0f, 1.7f, ux, 1, 1.0f, 1.2f, White, Glass);
			WindowX(d, 0f, 1.7f, -ux, -1, 1.0f, 1.2f, White, Glass);
			WindowZ(d, 0f, 1.7f, -sz, -1, 1.0f, 1.2f, White, Glass);
			Shrub(d, V(-ux + 0.6f, 0f, sz + 0.45f), 0.5f, 0.8f, Green, 1);
			Shrub(d, V(ux - 0.6f, 0f, sz + 0.45f), 0.5f, 0.8f, Green, 2);

			// The storeys above: windows in timber, and the balcony off the front
			for (int k = 1; k < storeys; k++)
			{
				float floor = StoneHeight + (k - 1) * UpperHeight;
				float y = floor + 1.5f;
				WindowZ(d, ux * 0.5f, y, uz, 1, 1.1f, 1.4f, White, Glass);
				WindowZ(d, 0f, y, -uz, -1, 1.1f, 1.4f, White, Glass);
				WindowX(d, 0f, y, ux, 1, 1.1f, 1.4f, White, Glass);
				WindowX(d, 0f, y, -ux, -1, 1.1f, 1.4f, White, Glass);
				if (k == 1)
				{
					float bx = -ux * 0.35f;
					float bw = Mathf.Min(3.6f, ux * 1.1f);
					QuadZ(d, bx - 0.55f, bx + 0.55f, floor + 0.14f, floor + 2.3f, uz + 0.02f, 1, DarkWood);
					QuadZ(d, bx - 0.45f, bx + 0.45f, floor + 0.2f, floor + 2.2f, uz + 0.04f, 1, Glass);
					float by = floor;
					float depth = hz - uz;
					Box(d, bx - bw / 2, bx + bw / 2, by, by + 0.14f, uz, uz + depth, LightWood, BoxSides.Standing | BoxSides.Bottom);
					Box(d, bx - bw / 2, bx - bw / 2 + 0.12f, 0f, by, uz + depth - 0.14f, uz + depth - 0.02f, DarkWood, BoxSides.Walls);
					Box(d, bx + bw / 2 - 0.12f, bx + bw / 2, 0f, by, uz + depth - 0.14f, uz + depth - 0.02f, DarkWood, BoxSides.Walls);
					Rail(d, bx - bw / 2, bx + bw / 2, uz + depth - 0.06f, by + 0.14f, true);
					Rail(d, uz, uz + depth - 0.06f, bx - bw / 2 + 0.05f, by + 0.14f, false);
					Rail(d, uz, uz + depth - 0.06f, bx + bw / 2 - 0.05f, by + 0.14f, false);
					Planter(d, bx, by + 0.14f, uz + depth - 0.4f, Mathf.Min(2.0f, bw - 0.6f), 0.28f, DarkWood, Green);
				}
			}
		}

		/// A timber rail: posts every metre and a top rail, along x (at z = at) or along z (at x = at)
		private static void Rail(PrismWriter d, float from, float to, float at, float y, bool alongX)
		{
			int n = Mathf.Max(1, Mathf.CeilToInt((to - from) / 1.0f));
			for (int i = 0; i <= n; i++)
			{
				float p = Mathf.Lerp(from, to, i / (float)n);
				if (alongX)
				{
					Box(d, p - 0.035f, p + 0.035f, y, y + 1.0f, at - 0.035f, at + 0.035f, Wood, BoxSides.Standing);
				}
				else
				{
					Box(d, at - 0.035f, at + 0.035f, y, y + 1.0f, p - 0.035f, p + 0.035f, Wood, BoxSides.Standing);
				}
			}

			if (alongX)
			{
				Box(d, from, to, y + 0.96f, y + 1.04f, at - 0.05f, at + 0.05f, Wood, BoxSides.Standing);
			}
			else
			{
				Box(d, at - 0.05f, at + 0.05f, y + 0.96f, y + 1.04f, from, to, Wood, BoxSides.Standing);
			}
		}
	}
}
