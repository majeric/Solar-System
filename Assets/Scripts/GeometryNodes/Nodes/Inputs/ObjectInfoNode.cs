using System.Collections.Generic;
using UnityEngine;

namespace GeometryNodes
{
	/// A project mesh or a prefab or scene object as geometry (triangles become faces; submeshes the material
	/// index). "As Instance" keeps a prefab as one instance for the renderer to instantiate instead.
	[GeoNode("Input/Object Info")]
	public class ObjectInfoNode : GeoNode
	{
		public override void Define()
		{
			Setting("Transform", "Original", "Original", "Relative");
			InObject("Object");
			InBool("As Instance");
			OutGeometry();
			Out("Location", ValueKind.Vector);
			Out("Rotation", ValueKind.Vector);
			Out("Scale", ValueKind.Vector);
		}

		public override void Run(NodeContext ctx)
		{
			var o = ctx.Object("Object");
			var geo = Geometry.Empty;
			var relative = ctx.Setting("Transform") == "Relative";
			switch (o)
			{
				case Mesh mesh:
					geo.Mesh = FromMesh(mesh, Matrix4x4.identity);
					break;
				case GameObject go:
				{
					var t = go.transform;
					ctx.Set("Location", t.position);
					ctx.Set("Rotation", t.eulerAngles);
					ctx.Set("Scale", t.lossyScale);
					if (ctx.Bool("As Instance"))
					{
						var inst = geo.InstancesOrNew();
						inst.Add(inst.AddRef(new InstanceRef { Prefab = go }), relative ? t.localToWorldMatrix : Matrix4x4.identity);
					}
					else
					{
						var mesh = new MeshData();
						foreach (var mf in go.GetComponentsInChildren<MeshFilter>())
						{
							if (mf.sharedMesh == null)
							{
								continue;
							}
							var local = t.worldToLocalMatrix * mf.transform.localToWorldMatrix;
							mesh.Append(FromMesh(mf.sharedMesh, relative ? t.localToWorldMatrix * local : local));
						}

						geo.Mesh = mesh;
					}

					break;
				}
			}

			ctx.Set("Geometry", geo);
		}

		public static MeshData FromMesh(Mesh mesh, Matrix4x4 m)
		{
			var d = new MeshData();
			var verts = mesh.vertices;
			foreach (var v in verts)
			{
				d.Positions.Add(m.MultiplyPoint3x4(v));
			}
			d.PointAttrs.Grow(verts.Length);
			var colors = mesh.colors;
			if (colors != null && colors.Length == verts.Length)
			{
				d.PointAttrs.Set("color", colors);
			}
			var uvs = mesh.uv;
			var hasUv = uvs != null && uvs.Length == verts.Length;
			var materials = new List<int>();
			var cornerUv = new List<Vector3>();
			for (var s = 0; s < mesh.subMeshCount; s++)
			{
				var tris = mesh.GetTriangles(s);
				for (var i = 0; i + 2 < tris.Length; i += 3)
				{
					d.AddFace(tris[i], tris[i + 1], tris[i + 2]);
					materials.Add(s);
					if (hasUv)
					{
						cornerUv.Add(uvs[tris[i]]);
						cornerUv.Add(uvs[tris[i + 1]]);
						cornerUv.Add(uvs[tris[i + 2]]);
					}
				}
			}

			d.FaceAttrs.Set("material", materials.ToArray());
			if (hasUv)
			{
				d.CornerAttrs.Set("uv", cornerUv.ToArray());
			}
			if (m.determinant < 0)
			{
				d.FlipAll();
			}
			return d;
		}
	}
}
