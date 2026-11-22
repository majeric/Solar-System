using System.Collections.Generic;
using UnityEngine;
using GeometryNodes;
using static Heliopause.GeometryNodes.FormKitB;

namespace Heliopause.GeometryNodes
{
	/// Appleforth's pair of garden-city homes (the Garden City movement's semi-detached cottages, drawn in Appleforth's own city
	/// language, "layered eaves": Majeric's concept C): two white homes side by side, each storey set back a little under its own deep
	/// planted eave with a timber underside, and on top a planted roof with rounded corners carrying tilted solar, in place of the
	/// pitched roof and chimneys they had (Majeric, 2026-11-21: "no pitched roofs at all"; the solarpunk review,
	/// docs/solarpunk-building-review.md). Between their front doors a shared half-round glass porch, its roof planted. Every face is
	/// designed: doors with steps on the front, windows on every storey of the front, both sides and the back, a garden door at the back
	/// of each home; a front garden behind a low clipped hedge with a path to each door
	[GeoNode("World/Cottage Pair")]
	public class CottagePairNode : FormNodeB
	{
		protected override float DefaultWidth => 14;
		protected override float DefaultDepth => 15;
		protected override int DefaultStoreys => 2;

		private const float Ground = 2.7f, Upper = 2.5f, Floor = 0.15f, SetBack = 0.7f, EaveOut = 0.6f, EaveThick = 0.2f;
		private static readonly Color Plinth = new(0.80f, 0.68f, 0.56f);
		private static readonly Color Paving = new(0.80f, 0.77f, 0.71f);
		private static readonly Color Timber = LightWood;

		protected override float Build(NodeContext ctx, FormSpec f, FormParts parts)
		{
			int storeys = Mathf.Clamp(f.Storeys, 1, 3);
			float garden = Mathf.Clamp(f.Depth * 0.2f, 1.8f, 3.2f);
			float zf = f.Depth / 2 - garden;
			float zb = -f.Depth / 2 + 0.8f;
			float wx = f.Width / 2 - 0.4f;
			PrismWriter wall = parts.Walls, roof = parts.Roof, d = parts.Details;
			Color left = f.Rnd(1) < 0.5f ? White : Cream;
			Color right = f.Rnd(2) < 0.5f ? White : new Color(0.96f, 0.95f, 0.90f);

			// The plinth, then each storey: the two homes, a little narrower and set back at the front each floor, each under its eave
			Box(wall, -wx - 0.05f, wx + 0.05f, -0.3f, Floor, zb - 0.05f, zf + 0.05f, Plinth, BoxSides.All);
			float top = 0;
			for (int k = 0; k < storeys; k++)
			{
				float y0 = k == 0 ? Floor : Ground + (k - 1) * Upper + EaveThick, y1 = y0 + (k == 0 ? Ground - Floor : Upper);
				float hx = wx - k * 0.3f, front = zf - k * SetBack;
				Box(wall, -hx, 0f, y0, y1, zb, front, left, BoxSides.Standing);
				Box(wall, 0f, hx, y0, y1, zb, front, right, BoxSides.Standing);
				bool last = k == storeys - 1;
				// The eave: a planted slab with a timber edge and underside, out past the walls; the last one is the roof
				FormMesh.Slab(last ? roof : wall, Rounded(-hx - EaveOut, hx + EaveOut, zb - EaveOut * 0.6f, front + EaveOut + (k == 0 ? 0.2f : 0), y1 + EaveThick, 0.7f),
					Vector3.up, EaveThick, Green, Timber);
				Windows(d, k, y0, hx, zb, front, wx);
				top = y1 + EaveThick;
			}

			RoofTop(roof, wx - (storeys - 1) * 0.3f, zb, zf - (storeys - 1) * SetBack, top);
			Porch(wall, zf);
			Front(d, f, wx, zf);
			return top + 1.2f;
		}

		/// A rounded rectangle at height y, its corners cut in three steps of radius r, counter-clockwise seen from above
		private static List<Vector3> Rounded(float x0, float x1, float z0, float z1, float y, float r)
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

		/// On the roof: shrubs along its front, and on each home a solar panel tilted to the front on two timber legs
		private static void RoofTop(PrismWriter w, float hx, float zb, float front, float y)
		{
			foreach (int side in new[] { -1, 1 })
			{
				float x0 = side * 0.6f, x1 = side * Mathf.Max(1.6f, hx - 0.8f);
				float lo = Mathf.Min(x0, x1), hi = Mathf.Max(x0, x1);
				float za = Mathf.Lerp(zb, front, 0.55f), zz = Mathf.Lerp(zb, front, 0.25f);
				FormMesh.Slab(w, new[] { V(lo, y + 0.38f, za), V(hi, y + 0.38f, za), V(hi, y + 0.98f, zz), V(lo, y + 0.98f, zz) }, new Vector3(0, za - zz, 0.6f), 0.06f,
					Panel, Tone(Panel, 0.7f));
				foreach (float x in new[] { lo + 0.15f, hi - 0.15f })
				{
					Box(w, x - 0.05f, x + 0.05f, y + 0.002f, y + 0.9f, zz + 0.05f, zz + 0.15f, Timber, BoxSides.All);
					Box(w, x - 0.05f, x + 0.05f, y + 0.002f, y + 0.33f, za - 0.15f, za - 0.05f, Timber, BoxSides.All);
				}

				for (int i = 0; i < 3; i++)
				{
					float x = side * Mathf.Lerp(1.2f, Mathf.Max(1.5f, hx - 0.5f), i / 2f);
					Shrub(w, V(x, y, front + 0.1f), 0.38f, 0.6f, Hedge, i + (side > 0 ? 5 : 1));
				}
			}
		}

		/// The shared porch between the doors: a half-round of blue glass between white posts on the party wall, its roof planted
		private static void Porch(PrismWriter w, float zf)
		{
			const int Segments = 6;
			const float R = 1.4f, Height = Ground - 0.25f;
			List<Vector3> low = new List<Vector3>(), high = new List<Vector3>();
			for (int i = 0; i <= Segments; i++)
			{
				float a = Mathf.PI * i / Segments;
				low.Add(V(Mathf.Cos(a) * R, Floor, zf + Mathf.Sin(a) * R));
				high.Add(V(Mathf.Cos(a) * R, Height, zf + Mathf.Sin(a) * R));
			}

			FormMesh.Begin(w);
			FormMesh.Poly(w, high, Vector3.up, Green);
			FormMesh.Poly(w, low, Vector3.down, White);
			for (int i = 0; i < Segments; i++)
			{
				Vector3 mid = (low[i] + low[i + 1]) / 2;
				FormMesh.Poly(w, new[] { low[i], low[i + 1], high[i + 1], high[i] }, mid - V(0, Floor, zf), Glass);
			}

			FormMesh.Poly(w, new[] { low[Segments], low[0], high[0], high[Segments] }, Vector3.back, White);
			FormMesh.End(w);
			for (int i = 0; i <= Segments; i++)
			{
				Vector3 at = V(low[i].x * 1.02f, Floor, zf + (low[i].z - zf) * 1.02f);
				Box(w, at.x - 0.06f, at.x + 0.06f, Floor, Height + 0.05f, at.z - 0.06f, at.z + 0.06f, White, BoxSides.All);
			}
		}

		/// A storey's windows: on the front either side of the doors (or across it upstairs), down both sides, across the back; on the
		/// ground floor a garden door at the back of each home
		private static void Windows(PrismWriter d, int k, float y0, float hx, float zb, float front, float wx)
		{
			float cy = y0 + 1.4f;
			foreach (int side in new[] { -1, 1 })
			{
				if (k == 0)
				{
					if (wx > 4.2f)
					{
						WindowZ(d, side * Mathf.Lerp(3.4f, wx, 0.5f), cy, front, 1, Mathf.Min(1.4f, wx - 3.8f), 1.3f, Timber, Glass);
					}
				}
				else
				{
					WindowZ(d, side * hx * 0.3f, cy, front, 1, 1.0f, 1.3f, Timber, Glass);
					WindowZ(d, side * hx * 0.72f, cy, front, 1, 1.2f, 1.3f, Timber, Glass);
				}

				int along = Mathf.Max(1, Mathf.FloorToInt((front - zb) / 3.5f));
				for (int i = 0; i < along; i++)
				{
					WindowX(d, Mathf.Lerp(zb, front, (i + 0.5f) / along), cy, side * hx, side, 1.1f, 1.2f, Timber, Glass);
				}

				WindowZ(d, side * hx * (k == 0 ? 0.72f : 0.5f), cy, zb, -1, 1.2f, 1.2f, Timber, Glass);
				if (k == 0)
				{
					float bx = side * hx * 0.3f;
					QuadZ(d, bx - 0.55f, bx + 0.55f, Floor, Floor + 2.3f, zb - 0.02f, -1, Timber);
					QuadZ(d, bx - 0.45f, bx + 0.45f, Floor, Floor + 2.2f, zb - 0.04f, -1, Wood);
					StoopZ(d, bx, zb, -1, 1.5f, Floor, Stone);
				}
			}
		}

		/// The front doors either side of the porch, with steps and a planter beside each; the garden: a hedge with a gap to each door,
		/// and a path from each
		private static void Front(PrismWriter d, FormSpec f, float wx, float zf)
		{
			foreach (int side in new[] { -1, 1 })
			{
				float x = side * 2.3f;
				QuadZ(d, x - 0.58f, x + 0.58f, Floor, Floor + 2.3f, zf + 0.02f, 1, Timber);
				QuadZ(d, x - 0.48f, x + 0.48f, Floor, Floor + 2.2f, zf + 0.04f, 1, side < 0 ? Wood : DarkWood);
				QuadZ(d, x - 0.32f, x + 0.32f, Floor + 1.3f, Floor + 2.0f, zf + 0.06f, 1, Glass);
				StoopZ(d, x, zf, 1, 1.6f, Floor, Stone);
				Box(d, x + side * 1.05f - 0.15f, x + side * 1.05f + 0.15f, 0f, 0.3f, zf + 0.1f, zf + 0.5f, Green, BoxSides.All);
			}

			float edge = f.Depth / 2 - 0.3f;
			float[] gaps = { -2.3f, 2.3f };
			float x0 = -f.Width / 2 + 0.2f;
			for (int i = 0; i <= 2; i++)
			{
				float x1 = i < 2 ? gaps[i] - 0.6f : f.Width / 2 - 0.2f;
				if (x1 - x0 > 0.3f)
				{
					Box(d, x0, x1, 0f, 0.9f, edge - 0.25f, edge + 0.25f, Hedge, BoxSides.All);
				}

				if (i < 2)
				{
					x0 = gaps[i] + 0.6f;
				}
			}

			foreach (float gx in gaps)
			{
				Box(d, gx - 0.5f, gx + 0.5f, 0f, 0.04f, zf + 1.8f, f.Depth / 2 - 0.05f, Paving, BoxSides.All);
			}

			Shrub(d, V(-wx + 0.3f, 0f, zf + 0.5f), 0.5f, 0.9f, Green, 1);
			Shrub(d, V(wx - 0.3f, 0f, zf + 0.5f), 0.5f, 0.9f, Green, 2);
		}
	}
}
