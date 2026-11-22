using System.Collections.Generic;
using UnityEngine;
using GeometryNodes;

namespace Heliopause.GeometryNodes
{
	/// Dryfield's courtyard house: thick white rammed-earth wings round a paved court with a tree and a small pool,
	/// after the Mediterranean and North African courtyard house and Hassan Fathy's earth vaults. It fills the block it
	/// is given (Width across x, Depth along z, front towards +z) with a margin of 0.15 m, so a block builder can carve
	/// houses to fit. Small deep windows face the street and larger glazed doors face the court. The wings are roofed
	/// either as flat terraces (one carries a solar pergola) or as a row of small barrel vaults, which the seed picks. In the
	/// house style (the solarpunk revision, docs/solarpunk-building-review.md): the vaults' curves are planted turf, every other
	/// flat terrace is a roof garden of shrubs, the parapet round the roof curves at its corners, and the court has a planter of
	/// shrubs in each corner.
	[GeoNode("World/Courtyard House")]
	public class CourtyardHouseNode : GeoNode
	{
		public const float Storey = 3.1f;
		public const float Margin = 0.15f;

		public override void Define()
		{
			InFloat("Width", 16);
			InFloat("Depth", 14);
			InInt("Storeys", 2);
			InInt("Seed");
			OutGeometry("Mesh");
			Out("Top", ValueKind.Float);
		}

		public override void Run(NodeContext ctx)
		{
			float width = Mathf.Max(8, ctx.Float("Width"));
			float depth = Mathf.Max(8, ctx.Float("Depth"));
			int storeys = Mathf.Clamp(ctx.Int("Storeys"), 1, 3);
			int seed = ctx.Int("Seed");
			PrismWriter w = new PrismWriter();
			float top = Build(w, width, depth, storeys, seed);
			ctx.Set("Mesh", new Geometry { Mesh = FormMesh.Finish(w) });
			ctx.Set("Top", top);
		}

		/// The house's wing depth for a block, shared with the wind catcher's placement
		public static float WingFor(float hx, float hz)
		{
			float wing = Mathf.Clamp(Mathf.Min(hx, hz) * 0.6f, 2.6f, 5f);
			return Mathf.Max(1.8f, Mathf.Min(wing, Mathf.Min(hx, hz) - 1.3f));
		}

		private static float Build(PrismWriter w, float width, float depth, int storeys, int seed)
		{
			float hx = width / 2 - Margin;
			float hz = depth / 2 - Margin;
			float wing = WingFor(hx, hz);
			float chx = hx - wing, chz = hz - wing;
			float h = Storey * storeys;
			Color wall = FormKit.Hash(seed, 1) < 0.5f ? FormKit.Lime : new Color(0.93f, 0.86f, 0.75f);
			Color deck = FormKit.Sand;

			// Walls: outside facing out, court side facing in, a paved court floor
			List<Vector2> outer = new List<Vector2> { new(-hx, -hz), new(hx, -hz), new(hx, hz), new(-hx, hz) };
			List<Vector2> court = new List<Vector2> { new(-chx, -chz), new(chx, -chz), new(chx, chz), new(-chx, chz) };
			w.Walls(outer, 0, h, true, wall);
			w.Walls(court, 0, h, false, wall);
			// (the ring under the walls closes them as one solid round the court, and the court's paving is a plate of its own a hair in
			// from the court's walls: the court was a hole capped twice, a sheet: Majeric, 2026-11-20, "not have any planes")
			for (int k = 0; k < 4; k++)
			{
				Vector2 o0 = outer[k], o1 = outer[(k + 1) % 4], c0 = court[k], c1 = court[(k + 1) % 4];
				FormMesh.Poly(w, new[] { new Vector3(o0.x, 0, o0.y), new Vector3(o1.x, 0, o1.y), new Vector3(c1.x, 0, c1.y), new Vector3(c0.x, 0, c0.y) }, Vector3.down, wall);
			}

			FormMesh.Slab(w, new[] { new Vector3(-chx + 0.002f, 0.04f, -chz + 0.002f), new Vector3(chx - 0.002f, 0.04f, -chz + 0.002f), new Vector3(chx - 0.002f, 0.04f, chz - 0.002f),
				new Vector3(-chx + 0.002f, 0.04f, chz - 0.002f) }, Vector3.up, 0.038f, FormKit.Paving, FormKit.Paving);

			// The four wing terraces (plan rectangles), then their roofs
			(float x0, float x1, float z0, float z1, bool longAlongX)[] wings =
			{
				(-hx, hx, -hz, -chz, true),
				(-hx, hx, chz, hz, true),
				(-hx, -chx, -chz, chz, false),
				(chx, hx, -chz, chz, false),
			};
			int pergolaWing = FormKit.Hash(seed, 2) < 0.5f ? 1 : 3;
			float top = h;
			for (int k = 0; k < wings.Length; k++)
			{
				(float x0, float x1, float z0, float z1, bool longAlongX) r = wings[k];
				bool vaulted = k == 0 || (k == 2 && FormKit.Hash(seed, 3) < 0.7f) || (k == 3 && FormKit.Hash(seed, 4) < 0.35f);
				FormMesh.Poly(w, new[] { new Vector3(r.x0, h, r.z0), new Vector3(r.x1, h, r.z0), new Vector3(r.x1, h, r.z1), new Vector3(r.x0, h, r.z1) }, Vector3.up, deck);
				if (vaulted)
				{
					top = Mathf.Max(top, VaultRow(w, r.x0, r.x1, r.z0, r.z1, r.longAlongX, h, wall));
				}
				else if (k == pergolaWing)
				{
					top = Mathf.Max(top, Pergola(w, r.x0, r.x1, r.z0, r.z1, r.longAlongX, h));
				}
				else
				{
					RoofGarden(w, k, r.x0, r.x1, r.z0, r.z1, hx, hz, h, seed);
				}
			}

			// Parapets: round the outside, curving at its corners, and the court's rim
			const float parapet = 0.5f;
			CurvedParapet(w, hx, hz, h, parapet, wall);
			FormKit.Box(w, new Vector3(-chx, h, -chz), new Vector3(chx, h + 0.35f, -chz + 0.25f), wall);
			FormKit.Box(w, new Vector3(-chx, h, chz - 0.25f), new Vector3(chx, h + 0.35f, chz), wall);
			FormKit.Box(w, new Vector3(-chx, h, -chz + 0.25f), new Vector3(-chx + 0.25f, h + 0.35f, chz - 0.25f), wall);
			FormKit.Box(w, new Vector3(chx - 0.25f, h, -chz + 0.25f), new Vector3(chx, h + 0.35f, chz - 0.25f), wall);

			Windows(w, hx, hz, chx, chz, storeys, seed);
			Gateway(w, hz, wall);
			Court(w, chx, chz, seed, wall);
			return top + 0.1f;
		}

		/// A flat wing's roof garden: a bed of planted earth over the terrace, clear of the parapet (0.5 m in from the outside, 0.3 m
		/// from the court's rim, a hair from the next wing's), with shrubs along it
		private static void RoofGarden(PrismWriter w, int wing, float x0, float x1, float z0, float z1, float hx, float hz, float h, int seed)
		{
			// (0.5 m in from the outside, so the bed's corners clear the parapet's curved corners too)
			float InsetX(float edge) => Mathf.Abs(Mathf.Abs(edge) - hx) < 0.01f ? 0.5f : 0.3f;
			float InsetZ(float edge) => wing >= 2 ? 0.05f : Mathf.Abs(Mathf.Abs(edge) - hz) < 0.01f ? 0.5f : 0.3f;
			float bx0 = x0 + InsetX(x0), bx1 = x1 - InsetX(x1);
			float bz0 = z0 + InsetZ(z0), bz1 = z1 - InsetZ(z1);
			if (bx1 - bx0 < 0.8f || bz1 - bz0 < 0.8f)
			{
				return;
			}

			const float Earth = 0.3f;
			FormMesh.Slab(w, new[] { new Vector3(bx0, h + Earth + 0.002f, bz0), new Vector3(bx1, h + Earth + 0.002f, bz0), new Vector3(bx1, h + Earth + 0.002f, bz1),
				new Vector3(bx0, h + Earth + 0.002f, bz1) }, Vector3.up, Earth, FormKitB.Green, FormKit.Sand);
			bool alongX = bx1 - bx0 >= bz1 - bz0;
			float length = alongX ? bx1 - bx0 : bz1 - bz0;
			int shrubs = Mathf.Max(1, Mathf.FloorToInt(length / 2.2f));
			for (int k = 0; k < shrubs; k++)
			{
				float t = (k + 0.5f) / shrubs;
				Vector3 at = alongX ? new Vector3(Mathf.Lerp(bx0, bx1, t), h + Earth + 0.2f, (bz0 + bz1) / 2) : new Vector3((bx0 + bx1) / 2, h + Earth + 0.2f, Mathf.Lerp(bz0, bz1, t));
				FormKit.Blob(w, at, new Vector3(0.5f, 0.35f, 0.5f), k % 2 == 0 ? FormKit.Leaf : FormKit.LeafDark, seed + wing * 10 + k);
			}
		}

		/// The parapet round the roof's outside, 0.3 m thick, its corners curved (outside 0.9 m in radius, inside 0.6 m): one closed solid
		private static void CurvedParapet(PrismWriter w, float hx, float hz, float h, float height, Color wall)
		{
			List<Vector3> outer = FormKitB.Rounded(-hx, hx, -hz, hz, h, 0.9f), inner = FormKitB.Rounded(-hx + 0.3f, hx - 0.3f, -hz + 0.3f, hz - 0.3f, h, 0.6f);
			Vector3 up = Vector3.up * height;
			FormMesh.Begin(w);
			for (int i = 0; i < outer.Count; i++)
			{
				int j = (i + 1) % outer.Count;
				Vector3 out0 = outer[i], out1 = outer[j], in0 = inner[i], in1 = inner[j];
				Vector3 outward = (out0 + out1) / 2 - new Vector3(0, h, 0);
				FormMesh.Poly(w, new[] { out0 + up, out1 + up, in1 + up, in0 + up }, Vector3.up, wall);
				FormMesh.Poly(w, new[] { out0, out1, in1, in0 }, Vector3.down, wall);
				FormMesh.Poly(w, new[] { out0, out1, out1 + up, out0 + up }, outward, wall);
				FormMesh.Poly(w, new[] { in0, in1, in1 + up, in0 + up }, -outward, wall);
			}

			FormMesh.End(w);
		}

		/// A row of small barrel vaults along a wing, each spanning a bay (Hassan Fathy's way of roofing without timber), their curves
		/// planted turf and their ends the walls' colour
		private static float VaultRow(PrismWriter w, float x0, float x1, float z0, float z1, bool alongX, float y, Color colour)
		{
			float length = alongX ? x1 - x0 : z1 - z0;
			int bays = Mathf.Max(1, Mathf.RoundToInt((length - 0.6f) / 3.4f));
			float bay = (length - 0.6f) / bays;
			float rise = Mathf.Min(1.2f, bay * 0.4f);
			float run0 = (alongX ? z0 : x0) + 0.3f, run1 = (alongX ? z1 : x1) - 0.3f;
			float start = (alongX ? x0 : z0) + 0.3f;
			const int segments = 5;
			// u runs along the wing, r across it
			Vector3 World(float u, float v, float r) => alongX ? new Vector3(u, v, r) : new Vector3(r, v, u);
			for (int b = 0; b < bays; b++)
			{
				float centre = start + bay * (b + 0.5f);
				float half = (bay - 0.3f) / 2;
				for (int k = 0; k < segments; k++)
				{
					float t0 = Mathf.PI * k / segments, t1 = Mathf.PI * (k + 1) / segments, mid = (t0 + t1) / 2;
					Vector3 a0 = World(centre - half * Mathf.Cos(t0), y + rise * Mathf.Sin(t0), run0);
					Vector3 a1 = World(centre - half * Mathf.Cos(t0), y + rise * Mathf.Sin(t0), run1);
					Vector3 c1 = World(centre - half * Mathf.Cos(t1), y + rise * Mathf.Sin(t1), run1);
					Vector3 c0 = World(centre - half * Mathf.Cos(t1), y + rise * Mathf.Sin(t1), run0);
					FormMesh.Poly(w, new[] { a0, a1, c1, c0 }, World(-rise * Mathf.Cos(mid), half * Mathf.Sin(mid), 0), FormKitB.Green);
				}

				for (int end = 0; end < 2; end++)
				{
					float run = end == 0 ? run0 : run1;
					List<Vector3> face = new List<Vector3>();
					for (int k = 0; k <= segments; k++)
					{
						float t = Mathf.PI * k / segments;
						face.Add(World(centre - half * Mathf.Cos(t), y + rise * Mathf.Sin(t), run));
					}

					FormMesh.Poly(w, face, World(0, 0, end == 0 ? -1 : 1), colour);
				}
			}

			return y + rise;
		}

		/// A flat solar pergola: four posts and a tilted panel under which the terrace is shaded
		private static float Pergola(PrismWriter w, float x0, float x1, float z0, float z1, bool alongX, float y)
		{
			float length = (alongX ? x1 - x0 : z1 - z0);
			float across = (alongX ? z1 - z0 : x1 - x0);
			float pl = Mathf.Min(length * 0.4f, 4.5f);
			float pa = Mathf.Max(1.2f, Mathf.Min(across - 1.3f, 2.6f));
			Vector3 centre = new Vector3((x0 + x1) / 2, y, (z0 + z1) / 2);
			float sx = alongX ? pl : pa, sz = alongX ? pa : pl;
			const float post = 2.2f;
			foreach (float sxn in new[] { -1f, 1f })
			{
				foreach (float szn in new[] { -1f, 1f })
				{
					FormKit.BoxAt(w, centre + new Vector3(sxn * (sx / 2 - 0.1f), post / 2, szn * (sz / 2 - 0.1f)), new Vector3(0.14f, post, 0.14f), FormKit.DarkTimber);
				}
			}

			// The panel tilts down towards the back (south-facing front)
			Vector3 a = centre + new Vector3(-sx / 2, post + 0.45f, -sz / 2), b = centre + new Vector3(sx / 2, post + 0.45f, -sz / 2);
			Vector3 c = centre + new Vector3(sx / 2, post - 0.05f, sz / 2), d = centre + new Vector3(-sx / 2, post - 0.05f, sz / 2);
			// (the panel a plate 6 cm thick, its frame colour under it: it was a sheet)
			FormMesh.Slab(w, new[] { a, b, c, d }, Vector3.Cross(b - a, d - a).y > 0 ? Vector3.Cross(b - a, d - a) : Vector3.Cross(d - a, b - a), 0.06f, FormKit.Solar, FormKit.SolarFrame);
			return y + post + 0.45f;
		}

		private static void Windows(PrismWriter w, float hx, float hz, float chx, float chz, int storeys, int seed)
		{
			// Outer faces: small deep openings; court faces: glazed doors below, shuttered windows above
			(Vector3 from, Vector3 to, Vector3 outward, bool street)[] faces =
			{
				(new Vector3(-hx, 0, hz), new Vector3(hx, 0, hz), Vector3.forward, true),
				(new Vector3(hx, 0, -hz), new Vector3(-hx, 0, -hz), Vector3.back, true),
				(new Vector3(hx, 0, hz), new Vector3(hx, 0, -hz), Vector3.right, true),
				(new Vector3(-hx, 0, -hz), new Vector3(-hx, 0, hz), Vector3.left, true),
				(new Vector3(-chx, 0, chz), new Vector3(chx, 0, chz), Vector3.back, false),
				(new Vector3(chx, 0, -chz), new Vector3(-chx, 0, -chz), Vector3.forward, false),
				(new Vector3(chx, 0, chz), new Vector3(chx, 0, -chz), Vector3.left, false),
				(new Vector3(-chx, 0, -chz), new Vector3(-chx, 0, chz), Vector3.right, false),
			};
			for (int f = 0; f < faces.Length; f++)
			{
				float length = Vector3.Distance(faces[f].from, faces[f].to);
				float spacing = faces[f].street ? 3.1f : 2.7f;
				int count = Mathf.Max(1, Mathf.FloorToInt(length / spacing));
				for (int k = 0; k < count; k++)
				{
					float t = (k + 0.5f) / count;
					Vector3 at = Vector3.Lerp(faces[f].from, faces[f].to, t);
					// The street door takes the middle of the front
					if (f == 0 && Mathf.Abs(at.x) < 1.9f)
					{
						continue;
					}

					for (int s = 0; s < storeys; s++)
					{
						float y = s * Storey;
						if (faces[f].street)
						{
							if (s == 0 && FormKit.Hash(seed, f * 50 + k) < 0.4f)
							{
								continue;
							}

							FormKit.Window(w, at, faces[f].outward, 0.8f, 1.1f, y + 1.35f, FormKit.Lime, FormKit.Opening);
						}
						else if (s == 0)
						{
							FormKit.Window(w, at, faces[f].outward, 1.3f, 2.3f, y + 0.12f, FormKit.Timber, FormKit.Glass);
						}
						else
						{
							FormKit.Window(w, at, faces[f].outward, 0.9f, 1.3f, y + 1.1f, FormKit.Timber, FormKit.Glass);
						}
					}
				}
			}
		}

		/// The street door: a plastered portal with an arched timber door
		private static void Gateway(PrismWriter w, float hz, Color wall)
		{
			Vector3 at = new Vector3(0, 0, hz);
			FormKit.WallBox(w, at, Vector3.forward, 2.7f, 3.5f, 0.14f, wall);
			FormKit.Arch(w, at, Vector3.forward, 1.7f, 1.9f, 0.55f, FormKit.Opening, 0.152f);
			FormKit.Arch(w, at, Vector3.forward, 1.4f, 1.8f, 0.5f, FormKit.Timber, 0.165f);
		}

		/// The court: a tree and a small pool with a stone curb, and a planter of shrubs in each corner, clear of the glazed doors
		private static void Court(PrismWriter w, float chx, float chz, int seed, Color wall)
		{
			for (int k = 0; k < 4; k++)
			{
				float sx = k % 2 == 0 ? -1 : 1, sz = k < 2 ? -1 : 1;
				Vector3 corner = new Vector3(sx * (chx - 0.4f), 0, sz * (chz - 0.4f));
				FormKit.BoxAt(w, corner + Vector3.up * 0.242f, new Vector3(0.7f, 0.4f, 0.7f), wall, true);
				FormKit.Blob(w, corner + Vector3.up * 0.62f, new Vector3(0.4f, 0.32f, 0.4f), k % 2 == 0 ? FormKit.Leaf : FormKit.LeafDark, seed + 30 + k);
			}

			float room = Mathf.Min(chx, chz);
			float treeSide = FormKit.Hash(seed, 7) < 0.5f ? -1 : 1;
			Vector3 tree = new Vector3(treeSide * Mathf.Min(chx * 0.35f, 2f), 0, 0);
			float scale = Mathf.Clamp(room * 0.45f, 0.9f, 2.2f);
			FormKit.Cylinder(w, tree + Vector3.up * 0.04f, 0.16f * scale / 1.2f, scale * 1.6f, 6, FormKit.DarkTimber, 0.1f * scale / 1.2f);
			FormKit.Blob(w, tree + new Vector3(0, scale * 2.0f, 0), new Vector3(scale, scale * 0.8f, scale), FormKit.Olive, seed + 1);
			FormKit.Blob(w, tree + new Vector3(scale * 0.5f, scale * 1.6f, scale * 0.3f), new Vector3(scale * 0.6f, scale * 0.5f, scale * 0.6f), FormKit.Leaf, seed + 2);
			float pool = Mathf.Clamp(room * 0.4f, 0.8f, 1.3f);
			Vector3 poolAt = new Vector3(-treeSide * Mathf.Min(chx * 0.4f, 2.4f), 0, 0);
			FormKit.BoxAt(w, poolAt + Vector3.up * 0.15f, new Vector3(pool * 2, 0.22f, pool * 2), FormKit.StoneGrey);
			FormMesh.Slab(w, new[]
			{
				poolAt + new Vector3(-pool * 0.85f, 0.27f, -pool * 0.85f), poolAt + new Vector3(pool * 0.85f, 0.27f, -pool * 0.85f),
				poolAt + new Vector3(pool * 0.85f, 0.27f, pool * 0.85f), poolAt + new Vector3(-pool * 0.85f, 0.27f, pool * 0.85f),
			}, Vector3.up, 0.008f, FormKit.Water, FormKit.Water);
		}

	}
}
