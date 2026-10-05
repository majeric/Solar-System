using System;
using UnityEngine;

namespace GeometryNodes
{
	/// Casts a ray from each element of the geometry being evaluated onto a target mesh, Blender's way: the outputs
	/// are fields, so the rays are cast when a geometry node (Set Position, Store Named Attribute) reads them, from
	/// its own elements. Source Position defaults to where each element is; the target is caught when this node
	/// runs. Attribute is a field on the target (its faces, or its points interpolated across the hit triangle)
	/// read back at each hit. Misses give zeros, as Blender's do: select on Is Hit.
	[GeoNode("Sample/Raycast")]
	public class RaycastNode : GeoNode
	{
		private sealed class Hits
		{
			public bool[] IsHit;
			public Vector3[] Position, Normal;
			public float[] Distance;
			public ProximityHit[] Raw;
		}

		public override void Define()
		{
			Setting("Data Type", "Float", "Float", "Vector", "Color");
			Setting("Domain", "Face", "Face", "Point");
			InGeometry("Target Geometry");
			In("Attribute", ValueKind.Float);
			InVector("Source Position");
			InVector("Ray Direction", Vector3.down);
			InFloat("Ray Length", 100);
			Out("Is Hit", ValueKind.Bool);
			Out("Hit Position", ValueKind.Vector);
			Out("Hit Normal", ValueKind.Vector);
			Out("Hit Distance", ValueKind.Float);
			Out("Attribute", ValueKind.Float);
		}

		public override void Configure()
		{
			var kind = NamedAttributeNode.Kind(Data?.GetSetting("Data Type", "Float") ?? "Float");
			Input("Attribute").Kind = kind;
			Input("Attribute").Default = Field.Default(kind).Constant;
			Output("Attribute").Kind = kind;
		}

		public override void Run(NodeContext ctx)
		{
			var mesh = ctx.GeometryRead("Target Geometry").Mesh;
			var srcConnected = ctx.IsConnected("Source Position");
			var src = ctx.Field("Source Position");
			var dir = ctx.Field("Ray Direction");
			var len = ctx.Field("Ray Length");
			var attr = ctx.Field("Attribute");
			var kind = NamedAttributeNode.Kind(ctx.Setting("Data Type"));
			var domain = ctx.Setting("Domain") == "Point" ? Domain.Point : Domain.Face;

			ProximityTree tree = null;
			Vector3[] faceNormals = null;
			var memo = new WorldFields.Memo<Hits>(c =>
			{
				if (tree == null && mesh != null)
				{
					var prims = new ProximityPrimitives();
					prims.AddFaces(mesh);
					tree = new ProximityTree(prims);
					faceNormals = new Vector3[mesh.FaceCount];
					for (var f = 0; f < faceNormals.Length; f++)
					{
						faceNormals[f] = mesh.FaceNormal(f);
					}
				}

				var o = WorldFields.Positions(c, src, srcConnected);
				var d = dir.Vectors(c);
				var l = len.Floats(c);
				var h = new Hits
				{
					IsHit = new bool[c.Count], Position = new Vector3[c.Count], Normal = new Vector3[c.Count], Distance = new float[c.Count],
					Raw = new ProximityHit[c.Count],
				};
				if (tree == null)
				{
					return h;
				}
				for (var i = 0; i < c.Count; i++)
				{
					if (!tree.Raycast(o[i], d[i].normalized, l[i], out var hit))
					{
						continue;
					}
					h.IsHit[i] = true;
					h.Position[i] = o[i] + d[i].normalized * hit.Distance;
					h.Normal[i] = faceNormals[hit.Owner];
					h.Distance[i] = hit.Distance;
					h.Raw[i] = hit;
				}

				return h;
			});

			ctx.Set("Is Hit", Field.Of(c => memo.Get(c).IsHit));
			ctx.Set("Hit Position", Field.Of(c => memo.Get(c).Position));
			ctx.Set("Hit Normal", Field.Of(c => memo.Get(c).Normal));
			ctx.Set("Hit Distance", Field.Of(c => memo.Get(c).Distance));

			// The target's attribute, evaluated once on the target when first asked for
			Array values = null;
			Array Values()
			{
				if (values != null)
				{
					return values;
				}
				var g = new Geometry { Mesh = mesh };
				values = mesh != null ? Conv.To(kind, attr.Eval(new FieldContext(g, domain))) : Conv.To(kind, Array.Empty<float>());
				return values;
			}

			switch (kind)
			{
				case ValueKind.Vector:
					ctx.Set("Attribute", Field.Of(c => Sample(memo.Get(c), (Vector3[])Values(), domain, (a, w) => a * w, (a, b) => a + b)));
					break;
				case ValueKind.Color:
					ctx.Set("Attribute", Field.Of(c => Sample(memo.Get(c), (Color[])Values(), domain, (a, w) => a * w, (a, b) => a + b)));
					break;
				default:
					ctx.Set("Attribute", Field.Of(c => Sample(memo.Get(c), (float[])Values(), domain, (a, w) => a * w, (a, b) => a + b)));
					break;
			}
		}

		/// Each hit's value: its face's, or its triangle's points blended by the hit's weights
		private static T[] Sample<T>(Hits h, T[] values, Domain domain, Func<T, float, T> scale, Func<T, T, T> add)
		{
			var r = new T[h.IsHit.Length];
			if (values.Length == 0)
			{
				return r;
			}
			for (var i = 0; i < r.Length; i++)
			{
				if (!h.IsHit[i])
				{
					continue;
				}
				var hit = h.Raw[i];
				if (domain == Domain.Face)
				{
					r[i] = values[hit.Owner];
				}
				else
				{
					r[i] = add(add(scale(values[hit.A], hit.Weights.x), scale(values[hit.B], hit.Weights.y)), scale(values[hit.C], hit.Weights.z));
				}
			}

			return r;
		}
	}
}
