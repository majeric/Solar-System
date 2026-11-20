using UnityEngine;
using GeometryNodes;

namespace Heliopause.GeometryNodes
{
	/// Wintermarch's long hall below its turf roof (Nordic and Sami building, Icelandic turf houses): a stone plinth, thick
	/// pale cladding, small deep windows, a flue and an arctic entry porch, fitted into Width along x by Depth along z
	/// (front towards +z). The roof is the existing Pitched Roof over the hall's footprint, which is Width less 2 x
	/// RoofOverhang by Depth less FrontReserve and stands RoofCentreZ from the block's middle: the graph feeds it
	/// those, and this node says where the eaves are (Eave).
	[GeoNode("World/Nordic Hall")]
	public class NordicHallNode : GeoNode
	{
		public const float Plinth = 0.45f;
		public const float StoreyHeight = 2.4f;
		public const float RoofOverhang = 0.35f;

		/// The porch and the back overhang take this much of the depth, so the roof's footprint is Depth less this
		public const float FrontReserve = 1.9f;

		/// The roof's footprint is centred this far back from the block's middle
		public const float RoofCentreZ = -0.6f;

		public const float Pitch = 0.7f;

		public static readonly Color Cladding = new(0.88f, 0.87f, 0.82f);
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
			float zFront = depth / 2 - 1.55f;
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
			FormKit.Window(w, new Vector3(-hx, 0, mid), Vector3.left, 0.8f, 0.8f, Plinth + 0.9f, FormKit.Lime, FormKit.Glass, 0.14f);
			FormKit.Window(w, new Vector3(hx, 0, mid), Vector3.right, 0.8f, 0.8f, Plinth + 0.9f, FormKit.Lime, FormKit.Glass, 0.14f);

			// The arctic porch: a boxed entry with its own small turf roof, on one side of the front
			float side = (seed & 1) == 0 ? -1 : 1;
			float px = side * Mathf.Min(hx * 0.4f, 3.2f);
			float pw = 1.3f;
			float ph = Plinth + 2.2f;
			FormKit.Box(w, new Vector3(px - pw, 0, zFront), new Vector3(px + pw, Plinth, depth / 2 - 0.1f), Stone);
			FormKit.Box(w, new Vector3(px - pw + 0.05f, Plinth, zFront), new Vector3(px + pw - 0.05f, ph, depth / 2 - 0.15f), Cladding);
			float front = depth / 2 - 0.15f;
			FormKit.WallBox(w, new Vector3(px, 0, front), Vector3.forward, 1.1f, 2.0f, 0.1f, FormKit.DarkTimber, Plinth);
			FormKit.WallQuad(w, new Vector3(px, 0, front), Vector3.forward, 0.85f, 1.85f, 0.112f, Door, Plinth);
			FormKit.Window(w, new Vector3(px - pw + 0.05f, 0, (zFront + front) / 2), Vector3.left, 0.5f, 0.6f, Plinth + 1.1f, FormKit.Lime, FormKit.Glass, 0.1f);
			float ridge = ph + 0.8f;
			Vector3 a = new Vector3(px - pw - 0.15f, ph, zFront), b = new Vector3(px - pw - 0.15f, ph, depth / 2);
			Vector3 c = new Vector3(px + pw + 0.15f, ph, depth / 2), d = new Vector3(px + pw + 0.15f, ph, zFront);
			Vector3 r0 = new Vector3(px, ridge, zFront), r1 = new Vector3(px, ridge, depth / 2);
			// (the porch's roof one closed solid: two turf slopes, the eaves' underside, its back end and its front gable in the cladding; it was
			// two sheets over a gable, Majeric, 2026-11-20: "not have any planes")
			FormMesh.Begin(w);
			FormMesh.Poly(w, new[] { a, b, r1, r0 }, new Vector3(-1, 1, 0), Turf);
			FormMesh.Poly(w, new[] { d, c, r1, r0 }, new Vector3(1, 1, 0), Turf);
			FormMesh.Poly(w, new[] { a, d, c, b }, Vector3.down, Cladding);
			FormMesh.Poly(w, new[] { a, r0, d }, Vector3.back, Cladding);
			FormMesh.Poly(w, new[] { b, r1, c }, Vector3.forward, Cladding);
			FormMesh.End(w);

			// A steel flue through the roof near the ridge, on the porch's far side
			float halfSpan = (depth - FrontReserve) / 2 + RoofOverhang;
			float roofTop = eave + Pitch * halfSpan;
			Vector3 flue = new Vector3(-side * Mathf.Min(hx * 0.45f, 3.5f), eave - 0.4f, RoofCentreZ);
			FormKit.Cylinder(w, flue, 0.14f, roofTop - eave + 0.4f + 0.7f, 8, Steel);
			FormKit.Cylinder(w, flue + Vector3.up * (roofTop - eave + 1.1f), 0.22f, 0.12f, 8, Steel);
		}
	}
}
