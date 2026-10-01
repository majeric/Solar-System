using System;
using UnityEngine;

namespace GeometryNodes
{
	[GeoNode("Utility/Vector Math")]
	public class VectorMathNode : GeoNode
	{
		public static readonly string[] Operations =
		{
			"Add", "Subtract", "Multiply", "Divide", "Multiply Add", "Cross Product", "Project", "Reflect", "Dot Product", "Distance", "Length",
			"Scale", "Normalize", "Absolute", "Minimum", "Maximum", "Floor", "Ceil", "Fraction", "Modulo", "Wrap", "Snap", "Sine", "Cosine",
		};

		public override void Define()
		{
			Setting("Operation", "Add", Operations);
			InVector("A");
			InVector("B");
			InVector("C");
			InFloat("Scale", 1);
			Out("Vector", ValueKind.Vector);
			Out("Value", ValueKind.Float);
		}

		public override void Run(NodeContext ctx)
		{
			var op = ctx.Setting("Operation");
			var a = ctx.Field("A");
			var b = ctx.Field("B");
			var c = ctx.Field("C");
			var s = ctx.Field("Scale");
			Field v = null, f = null;
			switch (op)
			{
				case "Subtract": v = Field.MapVec(a, b, (x, y) => x - y); break;
				case "Multiply": v = Field.MapVec(a, b, Vector3.Scale); break;
				case "Divide": v = Field.MapVec(a, b, (x, y) => new Vector3(y.x != 0 ? x.x / y.x : 0, y.y != 0 ? x.y / y.y : 0, y.z != 0 ? x.z / y.z : 0)); break;
				case "Multiply Add": v = Field.MapVec(Field.MapVec(a, b, Vector3.Scale), c, (x, y) => x + y); break;
				case "Cross Product": v = Field.MapVec(a, b, Vector3.Cross); break;
				case "Project": v = Field.MapVec(a, b, Vector3.Project); break;
				case "Reflect": v = Field.MapVec(a, b, (x, y) => Vector3.Reflect(x, y.normalized)); break;
				case "Dot Product": f = Field.MapVecToFloat(a, b, Vector3.Dot); break;
				case "Distance": f = Field.MapVecToFloat(a, b, Vector3.Distance); break;
				case "Length": f = Field.MapVecToFloat(a, a, (x, _) => x.magnitude); break;
				case "Scale": v = Field.MapVec(a, s, (x, y) => x * y.x); break;
				case "Normalize": v = Field.MapVec(a, x => x.normalized); break;
				case "Absolute": v = Field.MapVec(a, x => new Vector3(Mathf.Abs(x.x), Mathf.Abs(x.y), Mathf.Abs(x.z))); break;
				case "Minimum": v = Field.MapVec(a, b, Vector3.Min); break;
				case "Maximum": v = Field.MapVec(a, b, Vector3.Max); break;
				case "Floor": v = Field.MapVec(a, x => new Vector3(Mathf.Floor(x.x), Mathf.Floor(x.y), Mathf.Floor(x.z))); break;
				case "Ceil": v = Field.MapVec(a, x => new Vector3(Mathf.Ceil(x.x), Mathf.Ceil(x.y), Mathf.Ceil(x.z))); break;
				case "Fraction": v = Field.MapVec(a, x => x - new Vector3(Mathf.Floor(x.x), Mathf.Floor(x.y), Mathf.Floor(x.z))); break;
				case "Modulo": v = Field.MapVec(a, b, (x, y) => new Vector3(y.x != 0 ? x.x % y.x : 0, y.y != 0 ? x.y % y.y : 0, y.z != 0 ? x.z % y.z : 0)); break;
				case "Wrap": v = Field.MapVec(Field.MapVec(a, b, (x, y) => x - y), c, (x, y) => x); break;
				case "Snap": v = Field.MapVec(a, b, (x, y) => new Vector3(y.x != 0 ? Mathf.Floor(x.x / y.x) * y.x : x.x, y.y != 0 ? Mathf.Floor(x.y / y.y) * y.y : x.y, y.z != 0 ? Mathf.Floor(x.z / y.z) * y.z : x.z)); break;
				case "Sine": v = Field.MapVec(a, x => new Vector3(Mathf.Sin(x.x), Mathf.Sin(x.y), Mathf.Sin(x.z))); break;
				case "Cosine": v = Field.MapVec(a, x => new Vector3(Mathf.Cos(x.x), Mathf.Cos(x.y), Mathf.Cos(x.z))); break;
				default: v = Field.MapVec(a, b, (x, y) => x + y); break;
			}

			ctx.Set("Vector", v ?? Field.Const(Vector3.zero));
			ctx.Set("Value", f ?? Field.Const(0f));
		}
	}
}
