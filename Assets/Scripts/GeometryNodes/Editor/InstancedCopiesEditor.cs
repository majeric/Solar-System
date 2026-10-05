using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace GeometryNodes.Editor
{
	/// InstancedCopies' inspector: what the copies are and where, a button to open their graph, and F frames all of
	/// them (they have no renderers of their own to frame)
	[CustomEditor(typeof(InstancedCopies))]
	public class InstancedCopiesEditor : UnityEditor.Editor
	{
		public override void OnInspectorGUI()
		{
			var copies = (InstancedCopies)target;
			EditorGUILayout.LabelField("Made by", copies.graph != null ? copies.graph.name : "(graph missing)", EditorStyles.boldLabel);
			EditorGUILayout.LabelField("Place", copies.place);
			EditorGUILayout.LabelField("Copies", copies.copies.ToString("N0") + " (GPU-instanced)");
			using (new EditorGUI.DisabledScope(copies.graph == null))
			{
				if (GUILayout.Button("Open Graph"))
				{
					GeometryGraphWindow.Open(copies.graph);
				}
			}

			if (GUILayout.Button("Frame Copies"))
			{
				SceneView.lastActiveSceneView?.Frame(copies.WorldBounds(), false);
			}
			using (new EditorGUI.DisabledScope(true))
			{
				EditorGUILayout.ObjectField("Graph Asset", copies.graph, typeof(GeometryGraph), false);
			}
		}

		public bool HasFrameBounds() => true;

		public Bounds OnGetFrameBounds() => ((InstancedCopies)target).WorldBounds();
	}

	/// Clicking a GPU-instanced copy in the Scene view selects its placement's holder (the copies have no objects to
	/// pick), unless something the editor would pick anyway is nearer
	[InitializeOnLoad]
	public static class InstancedCopiesPicking
	{
		private static bool _asking;
		private static readonly Dictionary<Mesh, (Vector3[] Vertices, int[] Triangles)> Shapes = new();

		static InstancedCopiesPicking()
		{
			HandleUtility.pickGameObjectCustomPasses -= Pick;
			HandleUtility.pickGameObjectCustomPasses += Pick;
		}

		private static GameObject Pick(Camera cam, int layers, Vector2 position, GameObject[] ignore, GameObject[] filter, out int materialIndex)
		{
			materialIndex = -1;
			if (_asking || cam == null)
			{
				return null;
			}
			var mouse = Event.current?.mousePosition;
			var ray = mouse.HasValue ? HandleUtility.GUIPointToWorldRay(mouse.Value) : cam.ScreenPointToRay(position);
			var copies = Nearest(ray, layers, ignore, filter, out var distance);
			if (copies == null)
			{
				return null;
			}
			if (!mouse.HasValue)
			{
				return copies.gameObject;
			}
			// What the editor would pick without us, and how far off it is: ours only if it's nearer
			GameObject regular;
			_asking = true;
			try
			{
				regular = HandleUtility.PickGameObject(mouse.Value, false, ignore, filter);
			}
			finally
			{
				_asking = false;
			}

			return regular == null || DistanceTo(regular, ray) > distance ? copies.gameObject : null;
		}

		/// The placement holder whose nearest copy the ray hits first, and how far along the ray
		public static InstancedCopies Nearest(Ray ray, int layers, GameObject[] ignore, GameObject[] filter, out float distance)
		{
			distance = float.PositiveInfinity;
			InstancedCopies best = null;
			foreach (var copies in Object.FindObjectsByType<InstancedCopies>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
			{
				var go = copies.gameObject;
				if ((layers & (1 << go.layer)) == 0)
				{
					continue;
				}
				if (ignore != null && System.Array.IndexOf(ignore, go) >= 0)
				{
					continue;
				}
				if (filter != null && filter.Length > 0 && System.Array.IndexOf(filter, go) < 0)
				{
					continue;
				}
				if (!copies.WorldBounds().IntersectRay(ray, out var entry) || entry > distance)
				{
					continue;
				}
				var toWorld = copies.RendererToWorld;
				foreach (var batch in copies.Batches())
				{
					if (!batch.mesh)
					{
						continue;
					}
					foreach (var m in batch.matrices)
					{
						var d = HitMesh(batch.mesh, toWorld * m, ray);
						if (d >= distance)
						{
							continue;
						}
						distance = d;
						best = copies;
					}
				}
			}

			return best;
		}

		/// How far along the ray it meets a mesh placed by toWorld (infinity when it misses): its bounds first, then
		/// its triangles (or the bounds alone for a mesh that can't be read)
		public static float HitMesh(Mesh mesh, Matrix4x4 toWorld, Ray ray)
		{
			var toLocal = toWorld.inverse;
			var local = new Ray(toLocal.MultiplyPoint3x4(ray.origin), toLocal.MultiplyVector(ray.direction));
			if (!mesh.bounds.IntersectRay(local, out _))
			{
				return float.PositiveInfinity;
			}
			if (!mesh.isReadable)
			{
				mesh.bounds.IntersectRay(local, out var boxAt);
				return Vector3.Distance(ray.origin, toWorld.MultiplyPoint3x4(local.GetPoint(boxAt)));
			}

			if (Shapes.Count > 1000)
			{
				Shapes.Clear();
			}
			if (!Shapes.TryGetValue(mesh, out var shape))
			{
				Shapes[mesh] = shape = (mesh.vertices, mesh.triangles);
			}
			var best = float.PositiveInfinity;
			var v = shape.Vertices;
			var t = shape.Triangles;
			for (var i = 0; i + 2 < t.Length; i += 3)
			{
				if (!RayTriangle(local, v[t[i]], v[t[i + 1]], v[t[i + 2]], out var along))
				{
					continue;
				}
				var d = Vector3.Distance(ray.origin, toWorld.MultiplyPoint3x4(local.GetPoint(along)));
				if (d < best)
				{
					best = d;
				}
			}

			return best;
		}

		/// Möller-Trumbore, either side of the triangle
		private static bool RayTriangle(Ray ray, Vector3 a, Vector3 b, Vector3 c, out float along)
		{
			along = 0;
			var e1 = b - a;
			var e2 = c - a;
			var p = Vector3.Cross(ray.direction, e2);
			var det = Vector3.Dot(e1, p);
			if (Mathf.Abs(det) < 1e-12f)
			{
				return false;
			}
			var inv = 1f / det;
			var s = ray.origin - a;
			var u = Vector3.Dot(s, p) * inv;
			if (u < 0 || u > 1)
			{
				return false;
			}
			var q = Vector3.Cross(s, e1);
			var w = Vector3.Dot(ray.direction, q) * inv;
			if (w < 0 || u + w > 1)
			{
				return false;
			}
			along = Vector3.Dot(e2, q) * inv;
			return along > 0;
		}

		/// Roughly how far along the ray an ordinary object is: its mesh's triangles, its collider, else its bounds
		private static float DistanceTo(GameObject go, Ray ray)
		{
			var best = float.PositiveInfinity;
			foreach (var filter in go.GetComponentsInChildren<MeshFilter>())
			{
				if (filter.sharedMesh)
				{
					best = Mathf.Min(best, HitMesh(filter.sharedMesh, filter.transform.localToWorldMatrix, ray));
				}
			}
			if (!float.IsInfinity(best))
			{
				return best;
			}
			foreach (var collider in go.GetComponentsInChildren<Collider>())
			{
				if (collider.Raycast(ray, out var hit, 1e7f))
				{
					best = Mathf.Min(best, hit.distance);
				}
			}
			if (!float.IsInfinity(best))
			{
				return best;
			}
			foreach (var r in go.GetComponentsInChildren<Renderer>())
			{
				if (r.bounds.IntersectRay(ray, out var at))
				{
					best = Mathf.Min(best, at);
				}
			}
			return float.IsInfinity(best) ? 0 : best;
		}
	}
}
