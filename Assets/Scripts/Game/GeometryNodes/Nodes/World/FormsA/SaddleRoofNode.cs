using System.Collections.Generic;
using UnityEngine;
using GeometryNodes;

namespace Heliopause.GeometryNodes
{
	/// Thwaite's saddle roof (after the Toraja tongkonan and Minangkabau houses): a thick thatch-coloured gable whose
	/// ridge and eaves sweep up at both ends, with slopes that sag a little between ridge and eave. It spans Length
	/// along x and Span across z, centred on the origin, with its eaves Eave above y = 0 at the middle. Rise 0 and
	/// Curl 0 pick the proportions from the size. Solar lays a band of panels on the front slope, as wide as the
	/// share given.
	[GeoNode("World/Saddle Roof")]
	public class SaddleRoofNode : GeoNode
	{
		public const float Thickness = 0.24f;

		public static readonly Color Thatch = new(0.72f, 0.58f, 0.34f);
		public static readonly Color Underside = new(0.48f, 0.35f, 0.21f);
		public static readonly Color RidgeTimber = new(0.36f, 0.25f, 0.16f);

		/// Rows across the roof, as shares of the half span from the eave (1) to the ridge (0)
		private static readonly float[] Shares = { 1f, 0.5f, 0.15f, 0f };

		public override void Define()
		{
			InFloat("Length", 14);
			InFloat("Span", 9);
			InFloat("Eave", 3.5f);
			InFloat("Rise");
			InFloat("Curl");
			InFloat("Solar", 0.5f);
			InColor("Color", Thatch);
			OutGeometry("Mesh");
			Out("Top", ValueKind.Float);
		}

		/// A steep roof: the rise is nearly half the span
		public static float AutoRise(float span) => Mathf.Clamp(span * 0.34f, 1.8f, 5f);

		/// How far the ridge climbs at the ends
		public static float AutoCurl(float length) => Mathf.Clamp(length * 0.13f, 0.8f, 2.4f);

		/// The roof's top surface at a point in plan
		public static float Surface(float x, float z, float length, float span, float eave, float rise, float curl)
		{
			float u = Mathf.Clamp01(Mathf.Abs(x) / (length / 2));
			float lift = curl * Mathf.Pow(u, 2.4f);
			float eaves = eave + lift * 0.5f;
			float ridge = eave + rise + lift;
			float s = Mathf.Clamp01(Mathf.Abs(z) / (span / 2));
			return eaves + (ridge - eaves) * Mathf.Pow(1 - s, 1.3f);
		}

		public override void Run(NodeContext ctx)
		{
			float length = Mathf.Max(3, ctx.Float("Length"));
			float span = Mathf.Max(3, ctx.Float("Span"));
			float eave = ctx.Float("Eave");
			float rise = ctx.Float("Rise") > 0 ? ctx.Float("Rise") : AutoRise(span);
			float curl = ctx.Float("Curl") > 0 ? ctx.Float("Curl") : AutoCurl(length);
			PrismWriter w = new PrismWriter();
			Build(w, length, span, eave, rise, curl, Mathf.Clamp01(ctx.Float("Solar")), ctx.Color("Color"));
			ctx.Set("Mesh", new Geometry { Mesh = FormMesh.Finish(w) });
			ctx.Set("Top", eave + rise + curl);
		}

		public static void Build(PrismWriter w, float length, float span, float eave, float rise, float curl, float solar, Color thatch)
		{
			const int stations = 12;
			// Columns across the roof from the back eave to the front eave
			List<float> zs = new List<float>();
			for (int k = 0; k < Shares.Length; k++)
			{
				zs.Add(-Shares[k] * span / 2);
			}

			for (int k = Shares.Length - 2; k >= 0; k--)
			{
				zs.Add(Shares[k] * span / 2);
			}

			Vector3 P(float x, float z, float drop) => new(x, Surface(x, z, length, span, eave, rise, curl) - drop, z);
			for (int i = 0; i < stations; i++)
			{
				float x0 = Mathf.Lerp(-length / 2, length / 2, i / (float)stations);
				float x1 = Mathf.Lerp(-length / 2, length / 2, (i + 1) / (float)stations);
				float mid = (x0 + x1) / 2;
				for (int j = 0; j < zs.Count - 1; j++)
				{
					bool ridgeBand = j == Shares.Length - 2 || j == Shares.Length - 1;
					bool panel = solar > 0.01f && j == zs.Count - 1 - 2 && Mathf.Abs(mid) < solar * length * 0.42f;
					Color c = ridgeBand ? RidgeTimber : panel ? FormKit.Solar : thatch;
					FormMesh.Poly(w, new[] { P(x0, zs[j], 0), P(x1, zs[j], 0), P(x1, zs[j + 1], 0), P(x0, zs[j + 1], 0) }, Vector3.up, c);
					FormMesh.Poly(w, new[] { P(x0, zs[j], Thickness), P(x1, zs[j], Thickness), P(x1, zs[j + 1], Thickness), P(x0, zs[j + 1], Thickness) }, Vector3.down, Underside);
				}

				// Eave fascia on both sides
				foreach (int j in new[] { 0, zs.Count - 1 })
				{
					FormMesh.Poly(w, new[] { P(x0, zs[j], 0), P(x1, zs[j], 0), P(x1, zs[j], Thickness), P(x0, zs[j], Thickness) }, new Vector3(0, 0, j == 0 ? -1 : 1), Underside);
				}
			}

			// Gable-end fascia: the thick edge of the roof at each end
			foreach (float x in new[] { -length / 2, length / 2 })
			{
				for (int j = 0; j < zs.Count - 1; j++)
				{
					FormMesh.Poly(w, new[] { P(x, zs[j], 0), P(x, zs[j + 1], 0), P(x, zs[j + 1], Thickness), P(x, zs[j], Thickness) }, new Vector3(Mathf.Sign(x), 0, 0), Underside);
				}
			}
		}
	}
}
