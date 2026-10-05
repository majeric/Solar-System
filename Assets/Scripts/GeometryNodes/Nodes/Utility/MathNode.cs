using System;
using UnityEngine;

namespace GeometryNodes
{
	[GeoNode("Utility/Math")]
	public class MathNode : GeoNode
	{
		public static readonly string[] Operations =
		{
			"Add", "Subtract", "Multiply", "Divide", "Multiply Add", "Power", "Logarithm", "Square Root", "Absolute", "Exponent",
			"Minimum", "Maximum", "Less Than", "Greater Than", "Sign", "Round", "Floor", "Ceil", "Truncate", "Fraction", "Modulo",
			"Wrap", "Snap", "Ping-Pong", "Sine", "Cosine", "Tangent", "Arcsine", "Arccosine", "Arctangent", "Arctan2", "To Radians", "To Degrees", "Smooth Minimum", "Smooth Maximum",
		};

		public override void Define()
		{
			Setting("Operation", "Add", Operations);
			InFloat("A", 0.5f);
			InFloat("B", 0.5f);
			InFloat("C");
			InBool("Clamp");
			Out("Value", ValueKind.Float);
		}

		public override void Run(NodeContext ctx)
		{
			var op = ctx.Setting("Operation");
			var a = ctx.Field("A");
			var b = ctx.Field("B");
			var c = ctx.Field("C");
			Field r;
			switch (op)
			{
				case "Subtract": r = Field.Map(a, b, (x, y) => x - y); break;
				case "Multiply": r = Field.Map(a, b, (x, y) => x * y); break;
				case "Divide": r = Field.Map(a, b, (x, y) => y != 0 ? x / y : 0); break;
				case "Multiply Add": r = Field.Map(a, b, c, (x, y, z) => x * y + z); break;
				case "Power": r = Field.Map(a, b, (x, y) => Mathf.Pow(x, y)); break;
				case "Logarithm": r = Field.Map(a, b, (x, y) => x > 0 && y > 0 ? Mathf.Log(x, y) : 0); break;
				case "Square Root": r = Field.Map(a, x => x > 0 ? Mathf.Sqrt(x) : 0); break;
				case "Absolute": r = Field.Map(a, Mathf.Abs); break;
				case "Exponent": r = Field.Map(a, Mathf.Exp); break;
				case "Minimum": r = Field.Map(a, b, Mathf.Min); break;
				case "Maximum": r = Field.Map(a, b, Mathf.Max); break;
				case "Less Than": r = Field.Map(a, b, (x, y) => x < y ? 1 : 0); break;
				case "Greater Than": r = Field.Map(a, b, (x, y) => x > y ? 1 : 0); break;
				case "Sign": r = Field.Map(a, x => Mathf.Sign(x)); break;
				case "Round": r = Field.Map(a, x => Mathf.Round(x)); break;
				case "Floor": r = Field.Map(a, x => Mathf.Floor(x)); break;
				case "Ceil": r = Field.Map(a, x => Mathf.Ceil(x)); break;
				case "Truncate": r = Field.Map(a, x => (float)Math.Truncate(x)); break;
				case "Fraction": r = Field.Map(a, x => x - Mathf.Floor(x)); break;
				case "Modulo": r = Field.Map(a, b, (x, y) => y != 0 ? x % y : 0); break;
				case "Wrap": r = Field.Map(a, b, c, (x, max, min) => { var range = max - min; return range != 0 ? x - range * Mathf.Floor((x - min) / range) : min; }); break;
				case "Snap": r = Field.Map(a, b, (x, y) => y != 0 ? Mathf.Floor(x / y) * y : x); break;
				case "Ping-Pong": r = Field.Map(a, b, (x, y) => y != 0 ? Mathf.PingPong(x, y) : 0); break;
				case "Sine": r = Field.Map(a, Mathf.Sin); break;
				case "Cosine": r = Field.Map(a, Mathf.Cos); break;
				case "Tangent": r = Field.Map(a, Mathf.Tan); break;
				case "Arcsine": r = Field.Map(a, x => Mathf.Asin(Mathf.Clamp(x, -1, 1))); break;
				case "Arccosine": r = Field.Map(a, x => Mathf.Acos(Mathf.Clamp(x, -1, 1))); break;
				case "Arctangent": r = Field.Map(a, Mathf.Atan); break;
				case "Arctan2": r = Field.Map(a, b, Mathf.Atan2); break;
				case "To Radians": r = Field.Map(a, x => x * Mathf.Deg2Rad); break;
				case "To Degrees": r = Field.Map(a, x => x * Mathf.Rad2Deg); break;
				case "Smooth Minimum": r = Field.Map(a, b, c, SmoothMin); break;
				case "Smooth Maximum": r = Field.Map(a, b, c, (x, y, k) => -SmoothMin(-x, -y, k)); break;
				default: r = Field.Map(a, b, (x, y) => x + y); break;
			}

			if (ctx.Bool("Clamp"))
			{
				r = Field.Map(r, Mathf.Clamp01);
			}
			ctx.Set("Value", r);
		}

		private static float SmoothMin(float a, float b, float k)
		{
			if (k <= 0)
			{
				return Mathf.Min(a, b);
			}
			var h = Mathf.Max(k - Mathf.Abs(a - b), 0) / k;
			return Mathf.Min(a, b) - h * h * k * 0.25f;
		}
	}
}
