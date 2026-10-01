using System.Collections.Generic;
using UnityEngine;

namespace GeometryNodes
{
	[GeoNode("Input/Noise Texture")]
	public class NoiseTextureNode : GeoNode
	{
		public override void Define()
		{
			InVector("Vector");
			InFloat("Scale", 5);
			InFloat("Detail", 2);
			InFloat("Roughness", 0.5f);
			InFloat("Lacunarity", 2);
			Out("Fac", ValueKind.Float);
			Out("Color", ValueKind.Color);
		}

		public override void Run(NodeContext ctx)
		{
			var vecConnected = ctx.IsConnected("Vector");
			var vec = ctx.Field("Vector");
			var scale = ctx.Field("Scale");
			var detail = ctx.Field("Detail");
			var rough = ctx.Field("Roughness");
			var lac = ctx.Field("Lacunarity");
			Vector3[] Coords(FieldContext c) => vecConnected ? vec.Vectors(c) : c.Geometry?.Positions(c.Domain) ?? new Vector3[c.Count];
			ctx.Set("Fac", Field.Of(c =>
			{
				var p = Coords(c);
				var s = scale.Floats(c);
				var d = detail.Floats(c);
				var r = rough.Floats(c);
				var l = lac.Floats(c);
				var o = new float[c.Count];
				for (var i = 0; i < o.Length; i++) o[i] = Noise.Fractal(p[i] * s[i], d[i], r[i], l[i]);
				return o;
			}));
			ctx.Set("Color", Field.Of(c =>
			{
				var p = Coords(c);
				var s = scale.Floats(c);
				var d = detail.Floats(c);
				var r = rough.Floats(c);
				var l = lac.Floats(c);
				var o = new Color[c.Count];
				for (var i = 0; i < o.Length; i++)
				{
					var q = p[i] * s[i];
					o[i] = new Color(Noise.Fractal(q, d[i], r[i], l[i]), Noise.Fractal(q + new Vector3(31.7f, 17.3f, 5.1f), d[i], r[i], l[i]),
						Noise.Fractal(q + new Vector3(-9.2f, 43.9f, 27.5f), d[i], r[i], l[i]), 1);
				}

				return o;
			}));
		}
	}
}
