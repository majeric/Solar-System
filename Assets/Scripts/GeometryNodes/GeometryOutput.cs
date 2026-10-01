using System.Collections.Generic;
using UnityEngine;

namespace GeometryNodes
{
	/// A graph's geometry as Unity meshes in the project's code-built style: flat shaded (every face its own
	/// vertices), vertex-coloured from the "color" attribute, one Mesh per material index, plus instances for the
	/// renderer to place and box colliders. Build(parent) makes the GameObjects.
	public sealed class GeometryOutput
	{
		public struct MeshPart
		{
			public int Material;
			public Mesh Mesh;
		}

		public struct Instance
		{
			public Matrix4x4 Transform;
			public Mesh Mesh;
			public GameObject Prefab;
			public int Material;
		}

		public readonly List<MeshPart> Meshes = new();
		public readonly List<Instance> Instances = new();
		public readonly List<IColliderData> Colliders = new();
		public readonly List<PointLightData> Lights = new();
		public readonly List<Vector3> Points = new();
		public readonly List<Vector3[]> Curves = new();
		public readonly List<string> Errors = new();
		public double Milliseconds;
		public int Vertices;
		public int Triangles;

		public static GeometryOutput From(GraphResult result, bool realiseInstances = true)
		{
			var o = new GeometryOutput { Milliseconds = result.Milliseconds };
			foreach (var e in result.Errors) o.Errors.Add(e.ToString());
			result.Geometry.CollectLights(o.Lights, Matrix4x4.identity);
			var g =realiseInstances ? RealizeInstancesNode.Realize(result.Geometry, 0) : result.Geometry;
			if (g.Mesh != null && g.Mesh.FaceCount > 0)
			{
				foreach (var part in ToMeshes(g.Mesh))
				{
					o.Meshes.Add(part);
					o.Vertices += part.Mesh.vertexCount;
					o.Triangles += part.Mesh.triangles.Length / 3;
				}
			}

			if (g.Instances != null)
			{
				var meshCache = new Dictionary<InstanceRef, List<MeshPart>>();
				for (var i = 0; i < g.Instances.Count; i++)
				{
					var r = g.Instances.Refs[g.Instances.RefIndex[i]];
					var m = g.Instances.Transforms[i];
					if (r.Prefab != null)
					{
						o.Instances.Add(new Instance { Transform = m, Prefab = r.Prefab });
					}
					else if (r.Mesh != null)
					{
						o.Instances.Add(new Instance { Transform = m, Mesh = r.Mesh });
					}
					else if (r.Geometry != null)
					{
						var realised = RealizeInstancesNode.Realize(r.Geometry, 1);
						if (!meshCache.TryGetValue(r, out var parts)) meshCache[r] = parts = ToMeshes(realised.Mesh);
						foreach (var p in parts) o.Instances.Add(new Instance { Transform = m, Mesh = p.Mesh, Material = p.Material });
						foreach (var collider in realised.Colliders) o.Colliders.Add(collider.Transformed(m));
					}
				}
			}

			o.Colliders.AddRange(g.Colliders);
			if (g.Points != null) o.Points.AddRange(g.Points.Positions);
			if (g.Curves != null)
			{
				for (var s = 0; s < g.Curves.SplineCount; s++)
				{
					var n = g.Curves.SplineSize[s] + (g.Curves.Cyclic[s] ? 1 : 0);
					var pts = new Vector3[n];
					for (var i = 0; i < n; i++) pts[i] = g.Curves.Point(s, i % g.Curves.SplineSize[s]);
					o.Curves.Add(pts);
				}
			}

			return o;
		}

		/// One mesh per material index: flat shaded, except faces marked by Set Shade Smooth
		public static List<MeshPart> ToMeshes(MeshData m)
		{
			var parts = new List<MeshPart>();
			if (m == null || m.FaceCount == 0) return parts;
			var smoothNormals = SmoothNormals(m);
			var materials = m.FaceAttrs.Get("material")?.Ints();
			var faceColour = m.FaceAttrs.Get("color")?.Colors();
			var cornerColour = m.CornerAttrs.Get("color")?.Colors();
			var pointColour = m.PointAttrs.Get("color")?.Colors();
			var cornerUv = m.CornerAttrs.Get("uv")?.Vectors();
			var pointUv = m.PointAttrs.Get("uv")?.Vectors();
			var byMaterial = new Dictionary<int, List<int>>();
			for (var f = 0; f < m.FaceCount; f++)
			{
				var mat = materials != null ? materials[f] : 0;
				if (!byMaterial.TryGetValue(mat, out var list)) byMaterial[mat] = list = new List<int>();
				list.Add(f);
			}

			var keys = new List<int>(byMaterial.Keys);
			keys.Sort();
			foreach (var mat in keys)
			{
				var faces = byMaterial[mat];
				var verts = new List<Vector3>();
				var normals = new List<Vector3>();
				var colours = new List<Color>();
				var uvs = new List<Vector2>();
				var tris = new List<int>();
				foreach (var f in faces)
				{
					var n = m.FaceSize[f];
					if (n < 3) continue;
					var normal = m.FaceNormal(f);
					var start = verts.Count;
					for (var i = 0; i < n; i++)
					{
						var c = m.FaceStart[f] + i;
						var p = m.Corners[c];
						verts.Add(m.Positions[p]);
						normals.Add(smoothNormals != null && smoothNormals[c] != Vector3.zero ? smoothNormals[c] : normal);
						colours.Add(cornerColour != null ? cornerColour[c] : faceColour != null ? faceColour[f] : pointColour != null ? pointColour[p] : Color.white);
						var uv = cornerUv != null ? cornerUv[c] : pointUv != null ? pointUv[p] : Vector3.zero;
						uvs.Add(new Vector2(uv.x, uv.y));
					}

					for (var i = 1; i + 1 < n; i++)
					{
						tris.Add(start);
						tris.Add(start + i);
						tris.Add(start + i + 1);
					}
				}

				var mesh = new Mesh { name = "Geometry Nodes " + mat };
				if (verts.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
				mesh.SetVertices(verts);
				mesh.SetNormals(normals);
				mesh.SetColors(colours);
				mesh.SetUVs(0, uvs);
				mesh.SetTriangles(tris, 0);
				mesh.RecalculateBounds();
				parts.Add(new MeshPart { Material = mat, Mesh = mesh });
			}

			return parts;
		}

		/// Per corner of each smooth face (Set Shade Smooth), the area-weighted average normal of the smooth faces
		/// sharing its point that meet it at less than its angle; zero elsewhere. Null when nothing is smooth.
		public static Vector3[] SmoothNormals(MeshData m)
		{
			var smooth = m.FaceAttrs.Get(SetShadeSmoothNode.Smooth)?.Bools();
			if (smooth == null || System.Array.IndexOf(smooth, true) < 0) return null;
			var angles = m.FaceAttrs.Get(SetShadeSmoothNode.AngleAttribute)?.Floats();
			var faceNormal = new Vector3[m.FaceCount];
			var weighted = new Vector3[m.FaceCount];
			var byPoint = new List<int>[m.PointCount];
			for (var f = 0; f < m.FaceCount; f++)
			{
				if (!smooth[f]) continue;
				faceNormal[f] = m.FaceNormal(f);
				weighted[f] = faceNormal[f] * m.FaceArea(f);
				for (var i = 0; i < m.FaceSize[f]; i++)
				{
					var p = m.Corners[m.FaceStart[f] + i];
					(byPoint[p] ??= new List<int>()).Add(f);
				}
			}

			var result = new Vector3[m.CornerCount];
			for (var f = 0; f < m.FaceCount; f++)
			{
				if (!smooth[f]) continue;
				var cos = Mathf.Cos((angles != null ? angles[f] : 60) * Mathf.Deg2Rad);
				for (var i = 0; i < m.FaceSize[f]; i++)
				{
					var c = m.FaceStart[f] + i;
					var sum = Vector3.zero;
					foreach (var g in byPoint[m.Corners[c]])
					{
						if (Vector3.Dot(faceNormal[f], faceNormal[g]) >= cos) sum += weighted[g];
					}

					result[c] = sum.sqrMagnitude > 1e-20f ? sum.normalized : faceNormal[f];
				}
			}

			return result;
		}

		/// Makes the GameObjects under parent: a child per mesh part, a child per instance, box colliders on the
		/// parent, a child with a point Light per light. Materials are picked by index (the last one repeats; null falls back to a plain vertex-colour material).
		public List<GameObject> Build(Transform parent, IList<Material> materials, bool colliders = true, int layer = -1)
		{
			var made = new List<GameObject>();
			Material Pick(int index)
			{
				if (materials == null || materials.Count == 0) return DefaultMaterial;
				var m = materials[Mathf.Clamp(index, 0, materials.Count - 1)];
				return m != null ? m : DefaultMaterial;
			}

			GameObject Child(string name)
			{
				var go = new GameObject(name);
				go.transform.SetParent(parent, false);
				if (layer >= 0) go.layer = layer;
				made.Add(go);
				return go;
			}

			foreach (var part in Meshes)
			{
				var go = Child("Mesh " + part.Material);
				go.AddComponent<MeshFilter>().sharedMesh = part.Mesh;
				go.AddComponent<MeshRenderer>().sharedMaterial = Pick(part.Material);
			}

			for (var i = 0; i < Instances.Count; i++)
			{
				var inst = Instances[i];
				GameObject go;
				if (inst.Prefab != null)
				{
					go = Object.Instantiate(inst.Prefab, parent, false);
					go.name = inst.Prefab.name;
					if (layer >= 0) go.layer = layer;
					made.Add(go);
				}
				else
				{
					go = Child("Instance " + i);
					go.AddComponent<MeshFilter>().sharedMesh = inst.Mesh;
					go.AddComponent<MeshRenderer>().sharedMaterial = Pick(inst.Material);
				}

				go.transform.localPosition = inst.Transform.GetColumn(3);
				go.transform.localRotation = inst.Transform.rotation;
				go.transform.localScale = inst.Transform.lossyScale;
			}

			if (colliders)
			{
				foreach (var collider in Colliders)
				{
					var go = Child("Collider");
					collider.Build(go);
				}
			}

			for (var i = 0; i < Lights.Count; i++)
			{
				var l = Lights[i];
				var go = Child("Light " + i);
				go.transform.localPosition = l.Position;
				var light = go.AddComponent<Light>();
				light.type = LightType.Point;
				light.color = l.Color;
				light.range = l.Range;
				light.intensity = l.Intensity;
				light.shadows = l.Shadows ? LightShadows.Soft : LightShadows.None;
			}

			return made;
		}

		private static Material _default;

		/// A plain lit vertex-colour material for previews (the game's own structure shaders are set per renderer)
		public static Material DefaultMaterial
		{
			get
			{
				if (_default != null) return _default;
				var shader = Shader.Find("HumbleAbode/Structure") ?? Shader.Find("Standard");
				_default = new Material(shader) { name = "Geometry Nodes Default" };
				return _default;
			}
		}
	}
}
