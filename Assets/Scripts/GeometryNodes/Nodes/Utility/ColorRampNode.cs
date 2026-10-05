using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace GeometryNodes
{
	/// Blender's Color Ramp: a colour picked along a ramp of stops by Fac (0..1). Stops are text, "position: r, g, b"
	/// separated by semicolons (an optional fourth number is alpha), e.g. "0: 1, 0.5, 0; 1: 0.2, 0.4, 0"; Constant
	/// holds each stop's colour up to the next, Ease eases between them.
	[GeoNode("Utility/Color Ramp")]
	public class ColorRampNode : GeoNode
	{
		public override void Define()
		{
			Setting("Interpolation", "Linear", "Linear", "Ease", "Constant");
			SettingText("Stops", "0: 0, 0, 0; 1: 1, 1, 1");
			InFloat("Fac", 0.5f);
			Out("Color", ValueKind.Color);
			Out("Alpha", ValueKind.Float);
		}

		public override void Run(NodeContext ctx)
		{
			var stops = Parse(ctx.Setting("Stops"));
			var mode = ctx.Setting("Interpolation");
			var fac = ctx.Field("Fac");
			ctx.Set("Color", Field.Of(c =>
			{
				var f = fac.Floats(c);
				var r = new Color[c.Count];
				for (var i = 0; i < r.Length; i++)
				{
					r[i] = Sample(stops, f[i], mode);
				}
				return r;
			}));
			ctx.Set("Alpha", Field.Of(c =>
			{
				var f = fac.Floats(c);
				var r = new float[c.Count];
				for (var i = 0; i < r.Length; i++)
				{
					r[i] = Sample(stops, f[i], mode).a;
				}
				return r;
			}));
		}

		/// The stops, sorted by position
		public static List<(float At, Color Colour)> Parse(string text)
		{
			var stops = new List<(float, Color)>();
			foreach (var part in (text ?? "").Split(';'))
			{
				var colon = part.IndexOf(':');
				if (colon < 0)
				{
					continue;
				}
				var at = float.Parse(part.Substring(0, colon).Trim(), CultureInfo.InvariantCulture);
				var v = part.Substring(colon + 1).Split(',');
				float N(int k, float d) => k < v.Length ? float.Parse(v[k].Trim(), CultureInfo.InvariantCulture) : d;
				stops.Add((at, new Color(N(0, 0), N(1, 0), N(2, 0), N(3, 1))));
			}

			stops.Sort((a, b) => a.Item1.CompareTo(b.Item1));
			if (stops.Count == 0)
			{
				stops.Add((0, Color.black));
			}
			return stops;
		}

		public static Color Sample(List<(float At, Color Colour)> stops, float f, string mode)
		{
			if (f <= stops[0].At)
			{
				return stops[0].Colour;
			}
			for (var k = 1; k < stops.Count; k++)
			{
				if (f > stops[k].At)
				{
					continue;
				}
				if (mode == "Constant")
				{
					return stops[k - 1].Colour;
				}
				var span = stops[k].At - stops[k - 1].At;
				var t = span > 0 ? (f - stops[k - 1].At) / span : 1;
				if (mode == "Ease")
				{
					t = t * t * (3 - 2 * t);
				}
				return Color.Lerp(stops[k - 1].Colour, stops[k].Colour, t);
			}

			return stops[stops.Count - 1].Colour;
		}
	}
}
