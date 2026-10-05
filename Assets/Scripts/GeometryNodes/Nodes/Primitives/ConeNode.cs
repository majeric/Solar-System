using System.Collections.Generic;
using UnityEngine;

namespace GeometryNodes
{
	[GeoNode("Mesh/Cone")]
	public class ConeNode : GeoNode
	{
		public override void Define()
		{
			InInt("Vertices", 16);
			InFloat("Radius Top");
			InFloat("Radius Bottom", 1);
			InFloat("Depth", 2);
			InBool("Fill Caps", true);
			OutGeometry("Mesh");
			Out("Top", ValueKind.Bool);
			Out("Side", ValueKind.Bool);
			Out("Bottom", ValueKind.Bool);
		}

		public override void Run(NodeContext ctx)
		{
			var m = Build(Mathf.Max(3, ctx.Int("Vertices")), ctx.Float("Radius Top"), ctx.Float("Radius Bottom"), ctx.Float("Depth"), ctx.Bool("Fill Caps"));
			ctx.Set("Mesh", new Geometry { Mesh = m });
			SelectionOutputs(ctx, m);
		}

		/// Selection fields for the cap and side faces, from a face attribute the builder marks
		public static void SelectionOutputs(NodeContext ctx, MeshData m)
		{
			ctx.Set("Top", MeshOps.AttributeField("_top", ValueKind.Bool));
			ctx.Set("Side", MeshOps.AttributeField("_side", ValueKind.Bool));
			ctx.Set("Bottom", MeshOps.AttributeField("_bottom", ValueKind.Bool));
		}

		/// A cylinder or cone along Y, centred, with the apex a single point when the top radius is zero
		public static MeshData Build(int n, float rTop, float rBottom, float depth, bool caps)
		{
			var m = new MeshData();
			var h = depth * 0.5f;
			var top = new int[n];
			var bottom = new int[n];
			var apexTop = rTop <= 1e-6f;
			var apexBottom = rBottom <= 1e-6f;
			for (var i = 0; i < n; i++)
			{
				var a = i * Mathf.PI * 2 / n;
				bottom[i] = apexBottom ? -1 : m.AddPoint(new Vector3(Mathf.Cos(a) * rBottom, -h, Mathf.Sin(a) * rBottom));
			}

			for (var i = 0; i < n; i++)
			{
				var a = i * Mathf.PI * 2 / n;
				top[i] = apexTop ? -1 : m.AddPoint(new Vector3(Mathf.Cos(a) * rTop, h, Mathf.Sin(a) * rTop));
			}

			var apexT = apexTop ? m.AddPoint(new Vector3(0, h, 0)) : -1;
			var apexB = apexBottom ? m.AddPoint(new Vector3(0, -h, 0)) : -1;
			var sides = new List<bool>();
			var tops = new List<bool>();
			var bottoms = new List<bool>();
			for (var i = 0; i < n; i++)
			{
				var j = (i + 1) % n;
				// Points run anticlockwise seen from above (x then z), so bottom i -> top i -> top j -> bottom j faces out
				if (apexTop && apexBottom)
				{
					break;
				}

				if (apexTop)
				{
					m.AddFace(bottom[i], apexT, bottom[j]);
				}
				else if (apexBottom)
				{
					m.AddFace(apexB, top[i], top[j]);
				}
				else
				{
					m.AddFace(bottom[i], top[i], top[j], bottom[j]);
				}

				sides.Add(true);
				tops.Add(false);
				bottoms.Add(false);
			}

			if (caps)
			{
				if (!apexTop)
				{
					var f = new int[n];
					for (var i = 0; i < n; i++)
					{
						f[i] = top[n - 1 - i];
					}

					m.AddFace(f);
					sides.Add(false);
					tops.Add(true);
					bottoms.Add(false);
				}

				if (!apexBottom)
				{
					m.AddFace(bottom);
					sides.Add(false);
					tops.Add(false);
					bottoms.Add(true);
				}
			}

			m.FaceAttrs.Set("_side", sides.ToArray());
			m.FaceAttrs.Set("_top", tops.ToArray());
			m.FaceAttrs.Set("_bottom", bottoms.ToArray());
			return m;
		}
	}
}
