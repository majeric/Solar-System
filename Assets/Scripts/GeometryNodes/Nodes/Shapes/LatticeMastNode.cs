using UnityEngine;

namespace GeometryNodes
{
	/// A lattice mast standing on the origin: Sides legs (three for a guyed weather mast, four for a pylon) on a
	/// polygon Width across a side, braced at every Pitch by a ring of bars and a zigzag of diagonals, all square bars.
	/// Dozens of bars at steady steps are tedious as nodes and cheap as a loop, so this is one node.
	[GeoNode("Mesh/Lattice Mast")]
	public class LatticeMastNode : GeoNode
	{
		public static readonly Color Lattice = new(0.86f, 0.87f, 0.88f);

		public override void Define()
		{
			InFloat("Height", 22);
			InFloat("Width", 1);
			InInt("Sides", 3);
			InFloat("Pitch", 1.4f);
			InFloat("Leg", 0.09f);
			InFloat("Ring", 0.05f);
			InFloat("Brace", 0.04f);
			InColor("Color", Lattice);
			OutGeometry("Mesh");
		}

		public override void Run(NodeContext ctx)
		{
			var height = Mathf.Max(0.1f, ctx.Float("Height"));
			var sides = Mathf.Clamp(ctx.Int("Sides"), 3, 12);
			var width = Mathf.Max(0.05f, ctx.Float("Width"));
			var levels = Mathf.Max(1, Mathf.RoundToInt(height / Mathf.Max(0.1f, ctx.Float("Pitch"))));
			var colour = ctx.Color("Color");
			var leg = ctx.Float("Leg");
			var ring = ctx.Float("Ring");
			var brace = ctx.Float("Brace");
			var w = new PrismWriter();

			// The legs on a regular polygon, one corner towards +z
			var r = width / (2 * Mathf.Sin(Mathf.PI / sides));
			var corners = new Vector3[sides];
			for (var i = 0; i < sides; i++)
			{
				var a = Mathf.PI / 2 + 2 * Mathf.PI * i / sides;
				corners[i] = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * r;
			}

			foreach (var c in corners)
			{
				Beam(w, c, c + Vector3.up * height, leg, colour);
			}
			for (var k = 0; k <= levels; k++)
			{
				var y0 = height * k / levels;
				var y1 = height * (k + 1) / levels;
				for (var i = 0; i < sides; i++)
				{
					var a = corners[i];
					var b = corners[(i + 1) % sides];
					if (ring > 0)
					{
						Beam(w, a + Vector3.up * y0, b + Vector3.up * y0, ring, colour);
					}
					if (k < levels && brace > 0)
					{
						Beam(w, a + Vector3.up * y0, b + Vector3.up * y1, brace, colour);
					}
				}
			}

			ctx.Set("Mesh", new Geometry { Mesh = w.Finish(null) });
		}

		/// A square bar from a to b, width across, its sides square to the world's up where it can be
		public static void Beam(PrismWriter w, Vector3 a, Vector3 b, float width, Color colour)
		{
			var along = b - a;
			var length = along.magnitude;
			if (length < 1e-4f || width <= 0)
			{
				return;
			}
			var d = along / length;
			var x = Vector3.Cross(d, Mathf.Abs(d.y) < 0.9f ? Vector3.up : Vector3.right).normalized * (width / 2);
			var y = Vector3.Cross(x, d).normalized * (width / 2);
			Vector3 P(Vector3 o, int i, int j) => o + x * i + y * j;
			w.Polygon(new[] { P(a, -1, -1), P(a, 1, -1), P(a, 1, 1), P(a, -1, 1) }, -d, colour);
			w.Polygon(new[] { P(b, -1, -1), P(b, 1, -1), P(b, 1, 1), P(b, -1, 1) }, d, colour);
			w.Polygon(new[] { P(a, 1, -1), P(b, 1, -1), P(b, 1, 1), P(a, 1, 1) }, x, colour);
			w.Polygon(new[] { P(a, -1, -1), P(b, -1, -1), P(b, -1, 1), P(a, -1, 1) }, -x, colour);
			w.Polygon(new[] { P(a, -1, 1), P(b, -1, 1), P(b, 1, 1), P(a, 1, 1) }, y, colour);
			w.Polygon(new[] { P(a, -1, -1), P(b, -1, -1), P(b, 1, -1), P(a, 1, -1) }, -y, colour);
		}
	}
}
