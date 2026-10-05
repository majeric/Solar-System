using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace GeometryNodes.Editor
{
	/// For rebuilding a modelled part as a graph: splits a mesh in a model (an FBX or prefab asset) into its separate
	/// pieces (triangles joined by shared points) and lists each piece's bounds, size and material in the model's
	/// frame. A rail, ribs or a row of doors show as pieces of the same size at regular steps.
	///   python tools/unity.py eval 'return GeometryNodes.Editor.ModelPieces.Describe("Assets/Graphics/Models/Ship/Ship.fbx", "Lockers");'
	public static class ModelPieces
	{
		public struct Piece
		{
			public Bounds Bounds;
			public string Material;
			public int Triangles;
		}

		public static List<Piece> Split(string assetPath, string meshName)
		{
			var model = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
			var filter = model.GetComponentsInChildren<MeshFilter>(true).First(m => m.name == meshName);
			var renderer = filter.GetComponent<MeshRenderer>();
			var mesh = filter.sharedMesh;
			var world = mesh.vertices.Select(v => filter.transform.TransformPoint(v)).ToArray();
			// Points at the same place are one point (meshes split their vertices at hard edges and seams)
			var key = new Dictionary<Vector3Int, int>();
			var id = new int[world.Length];
			for (var i = 0; i < world.Length; i++)
			{
				var k = Vector3Int.RoundToInt(world[i] * 1000);
				if (!key.TryGetValue(k, out id[i]))
				{
					key[k] = id[i] = key.Count;
				}
			}

			var parent = Enumerable.Range(0, key.Count).ToArray();
			int Find(int x) { while (parent[x] != x)
				{
					x = parent[x] = parent[parent[x]];
				}

				return x; }
			var triangles = new List<(int a, int b, int c, int sub)>();
			for (var s = 0; s < mesh.subMeshCount; s++)
			{
				var idx = mesh.GetIndices(s);
				for (var t = 0; t + 2 < idx.Length; t += 3)
				{
					triangles.Add((idx[t], idx[t + 1], idx[t + 2], s));
					parent[Find(id[idx[t]])] = Find(id[idx[t + 1]]);
					parent[Find(id[idx[t + 1]])] = Find(id[idx[t + 2]]);
				}
			}

			var pieces = new Dictionary<int, Piece>();
			var materials = new Dictionary<int, Dictionary<int, int>>();
			foreach (var (a, b, c, sub) in triangles)
			{
				var root = Find(id[a]);
				if (!pieces.TryGetValue(root, out var p))
				{
					p = new Piece { Bounds = new Bounds(world[a], Vector3.zero) };
				}

				p.Bounds.Encapsulate(world[a]);
				p.Bounds.Encapsulate(world[b]);
				p.Bounds.Encapsulate(world[c]);
				p.Triangles++;
				pieces[root] = p;
				if (!materials.TryGetValue(root, out var m))
				{
					materials[root] = m = new Dictionary<int, int>();
				}

				m[sub] = (m.TryGetValue(sub, out var n) ? n : 0) + 1;
			}

			var names = renderer.sharedMaterials;
			return pieces.Select(kv =>
			{
				var p = kv.Value;
				p.Material = string.Join("+", materials[kv.Key].OrderByDescending(x => x.Value).Select(x => names[x.Key] ? names[x.Key].name : "?"));
				return p;
			}).OrderBy(p => p.Bounds.center.z).ThenBy(p => p.Bounds.center.y).ThenBy(p => p.Bounds.center.x).ToList();
		}

		public static string Describe(string assetPath, string meshName, int limit = 80)
		{
			var pieces = Split(assetPath, meshName);
			var sb = new StringBuilder();
			sb.AppendLine($"{meshName}: {pieces.Count} pieces (centre, size, material, triangles), by z");
			foreach (var p in pieces.Take(limit))
			{
				sb.AppendLine($"  {p.Bounds.center:0.000} size {p.Bounds.size:0.000} {p.Material} t{p.Triangles}");
			}

			if (pieces.Count > limit)
			{
				sb.AppendLine($"  ... {pieces.Count - limit} more");
			}

			System.IO.File.WriteAllText("Temp/model-pieces.txt", sb.ToString());
			return sb.ToString();
		}
	}
}
