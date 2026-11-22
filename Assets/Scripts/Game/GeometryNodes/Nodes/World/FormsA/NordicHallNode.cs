using UnityEngine;
using GeometryNodes;

namespace Heliopause.GeometryNodes
{
	/// Wintermarch's long hall (Nordic and Sami building, Icelandic turf houses): a stone plinth, thick white cladding,
	/// deep windows on every side, a flue and an arctic entry porch under a planted roof, fitted into Width along x by
	/// Depth along z (front towards +z), under a turf barrel vault running the hall's length with glass ends and solar.
	/// The vault covers Width by the hall's footprint's depth (Depth less FrontReserve) and the overhangs. (The solarpunk
	/// revision, docs/solarpunk-building-review.md: the vault replaces the turf pitched roof the graph put on top, and
	/// the porch's pitch is a planted flat roof; Majeric's call, no pitched roofs at all.)
	[GeoNode("World/Nordic Hall")]
	public class NordicHallNode : GeoNode
	{
		public const float Plinth = 0.45f;
		public const float StoreyHeight = 2.4f;
		public const float RoofOverhang = 0.35f;

		/// The porch, its steps and the back overhang take this much of the depth, so the hall's footprint is Depth less this
		public const float FrontReserve = 2.35f;

		/// The porch's front stands this far in from the block's front, so the steps down from its door stay inside the block
		public const float PorchSetBack = 0.65f;

		/// The vault's rise over its half span
		public const float Pitch = 0.7f;

		public static readonly Color Cladding = new(0.96f, 0.95f, 0.92f);
		public static readonly Color Stone = new(0.50f, 0.50f, 0.50f);
		public static readonly Color Door = new(0.78f, 0.56f, 0.22f);
		public static readonly Color Turf = new(0.30f, 0.44f, 0.21f);
		public static readonly Color Steel = new(0.56f, 0.58f, 0.60f);

		public override void Define()
		{
			InFloat("Width", 14);
			InFloat("Depth", 9);
			InInt("Storeys", 1);
			InInt("Seed");
			OutGeometry("Mesh");
			Out("Eave", ValueKind.Float);
		}

		public static float EaveFor(int storeys) => Plinth + StoreyHeight * Mathf.Clamp(storeys, 1, 2);

		public override void Run(NodeContext ctx)
		{
			float width = Mathf.Max(7, ctx.Float("Width"));
			float depth = Mathf.Max(6.5f, ctx.Float("Depth"));
			int storeys = Mathf.Clamp(ctx.Int("Storeys"), 1, 2);
			PrismWriter w = new PrismWriter();
			Build(w, width, depth, storeys, ctx.Int("Seed"));
			ctx.Set("Mesh", new Geometry { Mesh = FormMesh.Finish(w) });
			ctx.Set("Eave", EaveFor(storeys));
		}

		private static void Build(PrismWriter w, float width, float depth, int storeys, int seed)
		{
			float hx = width / 2 - RoofOverhang;
			float zBack = -depth / 2 + RoofOverhang;
			float zFront = depth / 2 - FrontReserve + RoofOverhang;
			float eave = EaveFor(storeys);

			// Plinth, then the clad walls
			FormKit.Box(w, new Vector3(-hx - 0.05f, 0, zBack - 0.05f), new Vector3(hx + 0.05f, Plinth, zFront + 0.05f), Stone);
			FormKit.Box(w, new Vector3(-hx, Plinth, zBack), new Vector3(hx, eave, zFront), Cladding);

			// Windows: pairs along the long walls, one in each gable end
			int pairs = Mathf.Max(1, Mathf.FloorToInt(2 * hx / 3.4f));
			for (int s = 0; s < storeys; s++)
			{
				for (int k = 0; k < pairs; k++)
				{
					float x = Mathf.Lerp(-hx, hx, (k + 0.5f) / pairs);
					float y = Plinth + 0.85f + s * StoreyHeight;
					FormKit.Window(w, new Vector3(x, 0, zBack), Vector3.back, 0.9f, 0.9f, y, FormKit.Lime, FormKit.Glass, 0.14f);
					FormKit.Window(w, new Vector3(x, 0, zFront), Vector3.forward, 0.9f, 0.9f, y, FormKit.Lime, FormKit.Glass, 0.14f);
				}
			}

			float mid = (zBack + zFront) / 2;
			for (int s = 0; s < storeys; s++)
			{
				FormKit.Window(w, new Vector3(-hx, 0, mid), Vector3.left, 0.8f, 0.8f, Plinth + 0.9f + s * StoreyHeight, FormKit.Lime, FormKit.Glass, 0.14f);
				FormKit.Window(w, new Vector3(hx, 0, mid), Vector3.right, 0.8f, 0.8f, Plinth + 0.9f + s * StoreyHeight, FormKit.Lime, FormKit.Glass, 0.14f);
			}

			// The arctic porch: a boxed entry with a window each side under its own planted roof, on one side of the front
			float side = (seed & 1) == 0 ? -1 : 1;
			float px = side * Mathf.Min(hx * 0.4f, 3.2f);
			float pw = 1.3f;
			float ph = Plinth + 2.2f;
			float pf = depth / 2 - PorchSetBack;
			FormKit.Box(w, new Vector3(px - pw, 0, zFront), new Vector3(px + pw, Plinth, pf), Stone);
			FormKit.Box(w, new Vector3(px - pw + 0.05f, Plinth, zFront), new Vector3(px + pw - 0.05f, ph, pf - 0.05f), Cladding);
			float front = pf - 0.05f;
			FormKit.WallBox(w, new Vector3(px, 0, front), Vector3.forward, 1.1f, 2.0f, 0.1f, FormKit.DarkTimber, Plinth);
			FormKit.WallQuad(w, new Vector3(px, 0, front), Vector3.forward, 0.85f, 1.85f, 0.112f, Door, Plinth);
			FormKit.Window(w, new Vector3(px - pw + 0.05f, 0, (zFront + front) / 2), Vector3.left, 0.5f, 0.6f, Plinth + 1.1f, FormKit.Lime, FormKit.Glass, 0.1f);
			FormKit.Window(w, new Vector3(px + pw - 0.05f, 0, (zFront + front) / 2), Vector3.right, 0.5f, 0.6f, Plinth + 1.1f, FormKit.Lime, FormKit.Glass, 0.1f);
			// The porch's planted flat roof, just under the vault's eave, with a shrub or two on it, and steps down from its door
			float porchTop = Mathf.Min(ph + 0.18f, eave - 0.02f);
			FormKitB.PlantedRoof(w, px - pw - 0.15f, px + pw + 0.15f, zFront, pf + 0.15f, porchTop, porchTop - ph, 0.2f);
			FormKitB.Shrub(w, new Vector3(px - pw * 0.45f, porchTop, (zFront + pf) / 2 + 0.1f), 0.32f, 0.38f, FormKitB.Hedge, seed);
			FormKitB.Shrub(w, new Vector3(px + pw * 0.5f, porchTop, (zFront + pf) / 2 - 0.1f), 0.28f, 0.32f, FormKitB.Green, seed + 1);
			FormKitB.StoopZ(w, px, pf, 1, 1.5f, Plinth, Stone);

			// Planters along the front under the windows clear of the porch
			for (int k = 0; k < pairs; k++)
			{
				float x = Mathf.Lerp(-hx, hx, (k + 0.5f) / pairs);
				if (Mathf.Abs(x - px) > pw + 0.75f)
				{
					FormKitB.Planter(w, x, 0, zFront + 0.05f, 1.2f, 0.4f, FormKit.Timber, FormKitB.Green);
				}
			}

			// The turf vault along the hall, its glass ends over the gable ends, and solar on its front flank
			float zc = (zBack + zFront) / 2;
			float half = (zFront - zBack) / 2 + RoofOverhang;
			float rise = half * Pitch;
			Vaults.X(w, zc, half, -width / 2, width / 2, eave, rise, Turf);
			VaultSolar.Panels(w, new Vector3(0, eave, zc), Vector3.forward, Vector3.right, half, rise, 2, -width / 2 + 0.5f, width / 2 - 0.5f, Mathf.Max(1, Mathf.RoundToInt(width / 3.2f)));

			// A steel flue up from the vault's crown, on the porch's far side
			Vector3 flue = new Vector3(-side * Mathf.Min(hx * 0.45f, 3.5f), eave + rise, zc);
			FormKit.Cylinder(w, flue, 0.14f, 0.7f, 8, Steel);
			FormKit.Cylinder(w, flue + Vector3.up * 0.7f, 0.22f, 0.12f, 8, Steel);
		}
	}
}
