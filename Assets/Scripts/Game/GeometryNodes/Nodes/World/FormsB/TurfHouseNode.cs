using System.Collections.Generic;
using UnityEngine;
using GeometryNodes;
using static Heliopause.GeometryNodes.FormKitB;

namespace Heliopause.GeometryNodes
{
	/// Carrowmoor's turf-roofed house (Alpine and Norwegian farm houses): a stone ground floor with the timber upper
	/// storeys jettied out over it at front and back, a balcony on the front, and over it all a turf barrel vault running the house's
	/// length with round glass ends (Carrowmoor's city language), a stone chimney through its crown and solar laid on its sunny side.
	/// The vault replaces the pitched turf roof it had (Majeric, 2026-11-21: "no pitched roofs at all";
	/// docs/solarpunk-building-review.md); it springs from the eaves, out over the walls at front and back to the block's edge.
	[GeoNode("World/Turf House")]
	public class TurfHouseNode : FormNodeB
	{
		protected override float DefaultWidth => 14;
		protected override float DefaultDepth => 11;
		protected override int DefaultStoreys => 2;

		private const float StoneHeight = 2.9f;
		private const float UpperHeight = 2.7f;
		private const int Segments = 8;

		protected override float Build(NodeContext ctx, FormSpec f, FormParts parts)
		{
			float hx = f.Width / 2, hz = f.Depth / 2;
			int storeys = Mathf.Clamp(f.Storeys, 1, 3);
			float ux = hx - 0.9f;
			float uz = hz - 0.8f;
			float sz = storeys > 1 ? uz - 0.3f : uz;
			float hu = StoneHeight + (storeys - 1) * UpperHeight;
			float rise = Mathf.Clamp(hz * 0.55f, 2.2f, 3.4f);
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

			Roof(parts.Roof, ux, hz, hu, rise);
			Details(parts.Details, f, storeys, ux, uz, sz, hz, hu, timber);
			return hu + rise + 0.9f;
		}

		/// A point on the vault's curve: k steps of Segments from its front edge (k = 0) over to its back edge, at x
		private static Vector3 VaultAt(int k, float x, float hz, float y, float rise)
		{
			float a = Mathf.PI * k / Segments;
			return V(x, y + Mathf.Sin(a) * rise, Mathf.Cos(a) * hz);
		}

		/// The turf vault, one closed solid running along x over the house, its curve in strips of slightly different greens, its round ends
		/// glass and its underside timber; then a stone chimney through the crown and a solar panel laid on the sunny side
		private static void Roof(PrismWriter roof, float ux, float hz, float y, float rise)
		{
			float x0 = -ux - 0.35f, x1 = ux + 0.35f;
			List<Vector3> right = new List<Vector3>(), left = new List<Vector3>();
			FormMesh.Begin(roof);
			for (int k = 0; k <= Segments; k++)
			{
				right.Add(VaultAt(k, x1, hz, y, rise));
				left.Add(VaultAt(Segments - k, x0, hz, y, rise));
				if (k < Segments)
				{
					float a = Mathf.PI * (k + 0.5f) / Segments;
					Color turf = Tone(new Color(0.28f, 0.46f, 0.20f), 0.92f + 0.16f * Hash(k, 31));
					FormMesh.Poly(roof, new[] { VaultAt(k, x0, hz, y, rise), VaultAt(k, x1, hz, y, rise), VaultAt(k + 1, x1, hz, y, rise), VaultAt(k + 1, x0, hz, y, rise) },
						new Vector3(0, Mathf.Sin(a) * hz, Mathf.Cos(a) * rise), turf);
				}
			}

			FormMesh.Poly(roof, right, Vector3.right, Glass);
			FormMesh.Poly(roof, left, Vector3.left, Glass);
			FormMesh.Poly(roof, new[] { V(x0, y, hz), V(x1, y, hz), V(x1, y, -hz), V(x0, y, -hz) }, Vector3.down, DarkWood);
			FormMesh.End(roof);

			Chimney(roof, ux * 0.55f, 0f, y + rise - 0.4f, y + rise + 0.9f, 0.7f, Stone, DarkStone);
			// Solar on the front facet nearest the crown, inset along it and lifted clear of the turf
			float xa = -ux * 0.7f, xb = ux * 0.2f;
			if (xb - xa > 1.5f)
			{
				Vector3 lo0 = VaultAt(2, xa, hz, y, rise), lo1 = VaultAt(2, xb, hz, y, rise);
				Vector3 hi0 = VaultAt(3, xa, hz, y, rise), hi1 = VaultAt(3, xb, hz, y, rise);
				Vector3 n = Vector3.Cross(hi0 - lo0, lo1 - lo0).normalized;
				if (n.y < 0)
				{
					n = -n;
				}

				Vector3 lift = n * 0.1f;
				Vector3 a0 = Vector3.Lerp(lo0, hi0, 0.12f) + lift, a1 = Vector3.Lerp(lo1, hi1, 0.12f) + lift;
				Vector3 b0 = Vector3.Lerp(lo0, hi0, 0.88f) + lift, b1 = Vector3.Lerp(lo1, hi1, 0.88f) + lift;
				FormMesh.Slab(roof, new[] { a0, a1, b1, b0 }, n, 0.05f, Panel, Tone(Panel, 0.7f));
			}
		}

		private static void Details(PrismWriter d, FormSpec f, int storeys, float ux, float uz, float sz, float hz, float hu, Color timber)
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
