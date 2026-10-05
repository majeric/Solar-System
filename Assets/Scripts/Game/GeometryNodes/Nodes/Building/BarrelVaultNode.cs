using System.Collections.Generic;
using UnityEngine;
using GeometryNodes;

namespace Heliopause.GeometryNodes
{
	/// The grammar's barrel vault (TownGrammar.Vault: barns, sheds, huts, greenhouses, hangars): a half-ellipse
	/// spanning Width across x, rising Rise above Bottom, run along z for Length, centred on the origin, so its ends
	/// face the front (+z) and back. The shell has an inside as well, so it reads through glass and open ends;
	/// closed ends are fans in End Color. Ribs: slim strips standing just proud along each segment's edge and
	/// across the vault every Rib Spacing (the greenhouses' white frame).
	[GeoNode("Building/Barrel Vault")]
	public class BarrelVaultNode : GeoNode
	{
		/// How far ribs stand off the shell, and their width (m): the grammar's
		private const float RibLift = 0.05f, RibWidth = 0.14f;

		public override void Define()
		{
			InFloat("Width", 8);
			InFloat("Length", 12);
			InFloat("Rise", 3);
			InFloat("Bottom");
			InInt("Segments", 12);
			InColor("Shell Color", FloorsNode.White);
			InBool("Ends", true);
			InColor("End Color", FloorsNode.White);
			InBool("Ribs");
			InColor("Rib Color", FloorsNode.White);
			InFloat("Rib Spacing", 2.5f);
			OutGeometry("Mesh");
			Out("Top", ValueKind.Float);
		}

		public override void Run(NodeContext ctx)
		{
			var hx = Mathf.Max(0.05f, ctx.Float("Width") / 2);
			var hz = Mathf.Max(0.05f, ctx.Float("Length") / 2);
			var rise = Mathf.Max(0.05f, ctx.Float("Rise"));
			var y0 = ctx.Float("Bottom");
			var segments = Mathf.Clamp(ctx.Int("Segments"), 2, 128);
			var shell = ctx.Color("Shell Color");
			var ends = ctx.Bool("Ends");
			var end = ctx.Color("End Color");
			var ribs = ctx.Bool("Ribs");
			var rib = ctx.Color("Rib Color");
			var w = new PrismWriter();
			Vector3 P(float x, float y, float z) => new(x, y, z);
			for (var k = 0; k < segments; k++)
			{
				var t0 = Mathf.PI * k / segments;
				var t1 = Mathf.PI * (k + 1) / segments;
				var x0 = -hx * Mathf.Cos(t0);
				var x1 = -hx * Mathf.Cos(t1);
				var a0 = y0 + rise * Mathf.Sin(t0);
				var a1 = y0 + rise * Mathf.Sin(t1);
				var mid = (t0 + t1) / 2;
				// The ellipse's normal there
				var outward = new Vector3(-Mathf.Cos(mid) * rise, Mathf.Sin(mid) * hx, 0).normalized;
				var quad = new[] { P(x0, a0, -hz), P(x1, a1, -hz), P(x1, a1, hz), P(x0, a0, hz) };
				w.Polygon(quad, outward, shell);
				w.Polygon(quad, -outward, shell);
				if (ends)
				{
					w.Polygon(new[] { P(x0, a0, hz), P(x1, a1, hz), P(0, y0, hz) }, Vector3.forward, end);
					w.Polygon(new[] { P(x0, a0, -hz), P(x1, a1, -hz), P(0, y0, -hz) }, Vector3.back, end);
				}

				if (!ribs)
				{
					continue;
				}
				Strip(w, P(x0, a0, -hz), P(x0, a0, hz), EdgeNormal(t0, hx, rise), rib);
				if (k == segments - 1)
				{
					Strip(w, P(x1, a1, -hz), P(x1, a1, hz), EdgeNormal(t1, hx, rise), rib);
				}
				var across = Mathf.Max(2, Mathf.RoundToInt(2 * hz / Mathf.Max(0.5f, ctx.Float("Rib Spacing"))));
				for (var r = 0; r <= across; r++)
				{
					var z = Mathf.Lerp(-hz + RibWidth / 2, hz - RibWidth / 2, (float)r / across);
					var lift = outward * RibLift;
					w.Polygon(new[] { P(x0, a0, z - RibWidth / 2) + lift, P(x1, a1, z - RibWidth / 2) + lift, P(x1, a1, z + RibWidth / 2) + lift, P(x0, a0, z + RibWidth / 2) + lift },
						outward, rib);
				}
			}

			ctx.Set("Mesh", new Geometry { Mesh = w.Finish(null) });
			ctx.Set("Top", y0 + rise);
		}

		private static Vector3 EdgeNormal(float t, float hx, float rise) => new Vector3(-Mathf.Cos(t) * rise, Mathf.Sin(t) * hx, 0).normalized;

		/// A slim strip along an edge, standing just proud of the surface
		private static void Strip(PrismWriter w, Vector3 from, Vector3 to, Vector3 outward, Color colour)
		{
			var side = Vector3.Cross(to - from, outward).normalized * RibWidth / 2;
			var lift = outward * RibLift;
			w.Polygon(new List<Vector3> { from - side + lift, to - side + lift, to + side + lift, from + side + lift }, outward, colour);
		}
	}
}
