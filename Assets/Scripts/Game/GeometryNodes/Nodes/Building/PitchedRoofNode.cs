using System.Collections.Generic;
using UnityEngine;
using GeometryNodes;

namespace Heliopause.GeometryNodes
{
	/// A pitched roof over a footprint or a roof outline, for the buildings that are not flat-topped: a farmhouse is a
	/// block with a steep roof, a byre or a field shelter is a shelter with one. Eight triangles and no more: two
	/// slopes, two ends and a soffit under the eaves.
	///
	/// Pitch is the rise over the half-span, so 0 is flat (nothing is built), 0.5 a farm roof, 1 steep. Hip runs from
	/// 0, a gable whose ridge reaches both ends, to 1, a hip whose ridge shrinks to a point; in between the ridge is
	/// short and the ends lean in, which is the shape most of Humble Abode's farm buildings want. The ridge runs along
	/// x, the frontage, because that is how the envelopes are built.
	///
	/// Set over a roof outline at its own height (Building/Floors' Roof) or over a footprint with Base Height.
	[GeoNode("Building/Pitched Roof")]
	public class PitchedRoofNode : GeoNode
	{
		/// A pale roof (Majeric, 2026-10-22: "Pale"): this civilisation does not roof in slate or thatch. Just enough
		/// cooler and darker than the white walls to read as a roof.
		public static readonly Color Pale = new(0.86f, 0.87f, 0.85f);

		/// The solar panels laid on the sunward slope, as the village's own panels are painted
		public static readonly Color Panel = new(0.14f, 0.20f, 0.38f);

		public override void Define()
		{
			InGeometry("Outline");
			InFloat("Base Height");
			InFloat("Pitch", 0.5f);
			InFloat("Hip", 0.35f);
			InFloat("Overhang", 0.4f);
			InFloat("Solar");
			InColor("Color", Pale);
			InColor("End Color", FloorsNode.White);
			InColor("Solar Color", Panel);
			OutGeometry("Mesh");
			Out("Top", ValueKind.Float);
		}

		public override void Run(NodeContext ctx)
		{
			float pitch = ctx.Float("Pitch");
			float hip = Mathf.Clamp01(ctx.Float("Hip"));
			float over = Mathf.Max(0, ctx.Float("Overhang"));
			Color colour = ctx.Color("Color");
			Color ends = ctx.Color("End Color");
			float solar = Mathf.Clamp01(ctx.Float("Solar"));
			Color panels = ctx.Color("Solar Color");
			float baseHeight = ctx.Float("Base Height");
			PrismWriter w = new PrismWriter();
			float top = baseHeight;
			if (pitch > 0.05f)
			{
				foreach ((List<Vector2> poly, float y) roof in RoofOps.Roofs(ctx.GeometryRead("Outline")))
				{
					float eaves = roof.y + baseHeight;
					top = Mathf.Max(top, Roof(w, roof.poly, eaves, pitch, hip, over, colour, ends, solar, panels));
				}
			}

			w.CloseHoles();
			ctx.Set("Mesh", new Geometry { Mesh = w.Finish(null) });
			ctx.Set("Top", top);
		}

		/// One roof over an outline's bounding box in plan, grown by the overhang. Returns the ridge height.
		private static float Roof(PrismWriter w, List<Vector2> poly, float eaves, float pitch, float hip, float over, Color colour, Color ends,
			float solar, Color panels)
		{
			Vector2 min = poly[0], max = poly[0];
			foreach (Vector2 p in poly)
			{
				min = Vector2.Min(min, p);
				max = Vector2.Max(max, p);
			}
			Vector2 centre = (min + max) / 2;
			float hx = (max.x - min.x) / 2 + over;
			float hz = (max.y - min.y) / 2 + over;
			if (hx < 0.4f || hz < 0.4f)
			{
				return eaves;
			}
			float ridge = eaves + pitch * hz;
			// The ridge's half length: the whole way for a gable, nothing at all for a hip
			float rx = hx * (1 - hip);
			Vector3 At(float x, float y, float z) => new Vector3(centre.x + x, y, centre.y + z);
			Vector3 frontLeft = At(-hx, eaves, hz), frontRight = At(hx, eaves, hz);
			Vector3 backLeft = At(-hx, eaves, -hz), backRight = At(hx, eaves, -hz);
			Vector3 ridgeLeft = At(-rx, ridge, 0), ridgeRight = At(rx, ridge, 0);
			// The two slopes, facing out and up
			w.Polygon(new[] { frontLeft, frontRight, ridgeRight, ridgeLeft }, new Vector3(0, pitch, 1), colour);
			w.Polygon(new[] { backRight, backLeft, ridgeLeft, ridgeRight }, new Vector3(0, pitch, -1), colour);
			// The ends: a vertical gable triangle when the ridge reaches them, a leaning hip when it does not
			w.Polygon(new[] { backLeft, frontLeft, ridgeLeft }, new Vector3(-1, pitch * hip, 0), hip > 0.02f ? colour : ends);
			w.Polygon(new[] { frontRight, backRight, ridgeRight }, new Vector3(1, pitch * hip, 0), hip > 0.02f ? colour : ends);
			// The soffit, so the eaves have an underside from the street
			w.Polygon(new[] { frontRight, frontLeft, backLeft, backRight }, Vector3.down, ends);
			// Solar on the front slope, laid just proud of it, inset from the eaves and the ridge
			if (solar > 0.02f)
			{
				float inset = 0.5f;
				float lift = 0.04f;
				float share = Mathf.Lerp(0.2f, 1f, solar);
				Vector3 Lerp3(Vector3 a, Vector3 b2, float t) => Vector3.Lerp(a, b2, t);
				Vector3 eaveLeft = Lerp3(frontLeft, frontRight, inset / Mathf.Max(1, hx * 2));
				Vector3 eaveRight = Lerp3(frontRight, frontLeft, inset / Mathf.Max(1, hx * 2));
				Vector3 up = new Vector3(0, lift, 0);
				Vector3 topLeft = Lerp3(eaveLeft, ridgeLeft, share);
				Vector3 topRight = Lerp3(eaveRight, ridgeRight, share);
				w.Polygon(new[]
				{
					Lerp3(eaveLeft, topLeft, 0.12f) + up, Lerp3(eaveRight, topRight, 0.12f) + up, topRight + up, topLeft + up,
				}, new Vector3(0, pitch, 1), panels);
			}

			return ridge;
		}
	}
}
