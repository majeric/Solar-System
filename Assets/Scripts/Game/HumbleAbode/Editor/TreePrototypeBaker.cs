using System.Collections.Generic;
using System.IO;
using System.Linq;
using FairWeather;
using FairWeather.Generation;
using GeometryNodes;
using Heliopause.GeometryNodes.Editor;
using UnityEditor;
using UnityEngine;

namespace HumbleAbode
{
	/// Bakes the wild tree graphs (WildTreeGraphs) into Fair Weather's instance library, where Humble Abode's wild draws
	/// its plants from: two seeds of each species as prototypes named WildTree_&lt;Species&gt;_&lt;seed&gt;, each a
	/// unit-high vertex-coloured mesh with a trunk collider and a stand-in for far off that keeps its silhouette, saved
	/// in Assets/Generated/Wild/Trees. The library is append-only (Fair Weather's generator refers to its prototypes by
	/// index), so a first bake appends and a rebake replaces only its own entries, in place, by name, rewriting their
	/// meshes in their assets (same ids).
	public static class TreePrototypeBaker
	{
		public const string Folder = "Assets/Generated/Wild/Trees";
		public const int Seeds = 2;

		private static readonly int UseVertexColourId = Shader.PropertyToID("_UseVertexColour");

		/// Every tree prototype's name, in the order they're baked
		public static IEnumerable<string> Names() =>
			WildTreeGraphs.Styles.SelectMany(style => Enumerable.Range(1, Seeds).Select(seed => WildTreeGraphs.PrototypeName(style, seed)));

		[MenuItem("Tools/Humble Abode/Bake Tree Prototypes")]
		public static void BakeMenu() => Debug.Log(Bake());

		/// Builds every tree and puts it in the library: appended when new, replaced in place when already there.
		/// Returns a one-line summary, with any colours WildPalette's table would take for the CC0 pack's.
		public static string Bake()
		{
			InstancePrototypes library = AssetDatabase.LoadAssetAtPath<InstancePrototypes>(PrototypeBaker.LibraryPath);
			if (!library)
			{
				return "No instance library at " + PrototypeBaker.LibraryPath + " (generate Fair Weather first)";
			}
			Directory.CreateDirectory(Folder);
			Material material = LeafMaterial();
			Dictionary<string, GeometryGraph> graphs = WildTreeGraphs.CreateAll(save: false);
			int appended = 0, replaced = 0, nearTriangles = 0, farTriangles = 0;
			HashSet<string> remapped = new HashSet<string>();
			try
			{
				foreach (string style in WildTreeGraphs.Styles)
				{
					for (int seed = 1; seed <= Seeds; seed++)
					{
						string name = WildTreeGraphs.PrototypeName(style, seed);
						Mesh near = WildTreeGraphs.BakeNear(graphs[style], seed, name);
						Mesh far = WildTreeGraphs.BakeFar(near, name + " Far");
						if (PaletteRemaps(name, near))
						{
							remapped.Add(style);
						}
						(Mesh savedNear, Mesh savedFar) = Save(name, near, far);
						nearTriangles += savedNear.triangles.Length / 3;
						farTriangles += savedFar.triangles.Length / 3;
						InstancePrototypes.Prototype prototype = new InstancePrototypes.Prototype
						{
							name = name,
							model = Matrix4x4.identity,
							height = Mathf.Max(0.01f, savedNear.bounds.max.y),
							trunkRadius = WildTreeGraphs.TrunkRadius[style],
							castShadows = true,
						};
						prototype.near.Add(new InstancePrototypes.Part { mesh = savedNear, submesh = 0, material = material });
						prototype.far.Add(new InstancePrototypes.Part { mesh = savedFar, submesh = 0, material = material });
						int index = library.IndexOf(name);
						if (index >= 0)
						{
							library.prototypes[index] = prototype;
							replaced++;
						}
						else
						{
							library.prototypes.Add(prototype);
							appended++;
						}
					}
				}
			}
			finally
			{
				foreach (GeometryGraph graph in graphs.Values)
				{
					Object.DestroyImmediate(graph);
				}
			}

			EditorUtility.SetDirty(library);
			AssetDatabase.SaveAssets();
			int count = WildTreeGraphs.Styles.Length * Seeds;
			string palette = remapped.Count == 0 ? "no colours remapped by WildPalette" : "WildPalette's table remaps colours of " + string.Join(", ", remapped);
			return $"Tree prototypes: {appended} appended, {replaced} replaced, {nearTriangles / count} triangles near and {farTriangles / count} far each on average; " +
			       $"{palette}; library now {library.prototypes.Count}";
		}

		/// Whether WildPalette would take any of the mesh's colours for one of the CC0 pack's (and change it to that
		/// one's wild colour), rather than only making it a little richer as it does for colours it doesn't know
		private static bool PaletteRemaps(string prototype, Mesh mesh)
		{
			string family = WildPalette.Family(prototype);
			foreach (Color c in mesh.colors.Distinct())
			{
				float grey = (c.r + c.g + c.b) / 3;
				const float Richer = 1.15f;
				Color richer = new Color(Mathf.Clamp01(grey + (c.r - grey) * Richer), Mathf.Clamp01(grey + (c.g - grey) * Richer), Mathf.Clamp01(grey + (c.b - grey) * Richer), c.a);
				Color mapped = WildPalette.Map(family, c);
				if (Mathf.Abs(mapped.r - richer.r) + Mathf.Abs(mapped.g - richer.g) + Mathf.Abs(mapped.b - richer.b) > 0.003f)
				{
					return true;
				}
			}
			return false;
		}

		/// The tree's meshes in their own asset (the near mesh, the far one inside it), rewriting the old ones in place
		/// when the asset is there already so references to them hold
		private static (Mesh Near, Mesh Far) Save(string name, Mesh near, Mesh far)
		{
			string path = $"{Folder}/{name}.asset";
			Mesh savedNear = AssetDatabase.LoadAssetAtPath<Mesh>(path);
			if (!savedNear)
			{
				AssetDatabase.CreateAsset(near, path);
				AssetDatabase.AddObjectToAsset(far, near);
				return (near, far);
			}

			Mesh savedFar = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Mesh>().FirstOrDefault(m => m != savedNear);
			CopyInto(near, savedNear);
			if (savedFar)
			{
				CopyInto(far, savedFar);
			}
			else
			{
				savedFar = far;
				AssetDatabase.AddObjectToAsset(far, savedNear);
			}
			EditorUtility.SetDirty(savedNear);
			return (savedNear, savedFar);
		}

		private static void CopyInto(Mesh from, Mesh to)
		{
			string name = to.name;
			to.Clear();
			to.indexFormat = from.indexFormat;
			to.SetVertices(from.vertices);
			to.SetNormals(from.normals);
			to.SetColors(from.colors);
			to.SetTriangles(from.triangles, 0);
			to.RecalculateBounds();
			to.name = name;
			EditorUtility.SetDirty(to);
			Object.DestroyImmediate(from);
		}

		/// The trees' one material: Fair Weather's instanced shader coloured by the vertices
		private static Material LeafMaterial()
		{
			string path = $"{Folder}/Tree Leaves.mat";
			Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
			if (material)
			{
				LeafDapple.Apply(material);
				return material;
			}
			material = new Material(Shader.Find("FairWeather/Instanced")) { name = "Tree Leaves", color = Color.white, enableInstancing = true };
			material.SetFloat(UseVertexColourId, 1);
			AssetDatabase.CreateAsset(material, path);
			LeafDapple.Apply(material);
			return material;
		}
	}
}
