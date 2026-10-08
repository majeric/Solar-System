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
	/// Bakes the bush graphs (BushGraphs) into Fair Weather's instance library, where Humble Abode's wild draws its
	/// plants from: two seeds of each style as prototypes named WildBush_&lt;Style&gt;_&lt;seed&gt;, each a unit-high
	/// vertex-coloured mesh with a six-sided stand-in for far off, saved in Assets/Generated/Wild/Bushes. The library
	/// is append-only (Fair Weather's generator refers to its prototypes by index), so a first bake appends and a
	/// rebake replaces only its own entries, in place, by name, rewriting their meshes in their assets (same ids).
	public static class BushPrototypeBaker
	{
		public const string Folder = "Assets/Generated/Wild/Bushes";
		public const string Prefix = "WildBush_";
		public const int Seeds = 2;

		private static readonly int UseVertexColourId = Shader.PropertyToID("_UseVertexColour");

		/// A bush prototype's name: WildBush_ and the style without spaces, then the seed
		public static string PrototypeName(string style, int seed) => $"{Prefix}{style.Replace(" ", "")}_{seed}";

		/// Every bush prototype's name, in the order they're baked
		public static IEnumerable<string> Names() =>
			BushGraphs.Styles.SelectMany(style => Enumerable.Range(1, Seeds).Select(seed => PrototypeName(style, seed)));

		[MenuItem("Tools/Humble Abode/Bake Bush Prototypes")]
		public static void BakeMenu() => Debug.Log(Bake());

		/// Builds every bush and puts it in the library: appended when new, replaced in place when already there.
		/// Returns a one-line summary.
		public static string Bake()
		{
			InstancePrototypes library = AssetDatabase.LoadAssetAtPath<InstancePrototypes>(PrototypeBaker.LibraryPath);
			if (!library)
			{
				return "No instance library at " + PrototypeBaker.LibraryPath + " (generate Fair Weather first)";
			}
			Directory.CreateDirectory(Folder);
			Material material = LeafMaterial();
			Dictionary<string, GeometryGraph> graphs = BushGraphs.CreateAll(save: false);
			int appended = 0, replaced = 0, triangles = 0;
			try
			{
				foreach (string style in BushGraphs.Styles)
				{
					for (int seed = 1; seed <= Seeds; seed++)
					{
						string name = PrototypeName(style, seed);
						Mesh near = BushGraphs.BakeNear(graphs[style], seed, name);
						Mesh far = BushGraphs.BakeFar(near, name + " Far");
						(Mesh savedNear, Mesh savedFar) = Save(name, near, far);
						triangles += savedNear.triangles.Length / 3;
						InstancePrototypes.Prototype prototype = new InstancePrototypes.Prototype
						{
							name = name,
							model = Matrix4x4.identity,
							height = Mathf.Max(0.01f, savedNear.bounds.max.y),
							trunkRadius = 0,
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
			return $"Bush prototypes: {appended} appended, {replaced} replaced, {triangles} triangles in all; library now {library.prototypes.Count}";
		}

		/// The bush's meshes in their own asset (the near mesh, the far one inside it), rewriting the old ones in place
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

		/// The bushes' one material: Fair Weather's instanced shader coloured by the vertices
		private static Material LeafMaterial()
		{
			string path = $"{Folder}/Bush Leaves.mat";
			Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
			if (material)
			{
				LeafDapple.Apply(material);
				return material;
			}
			material = new Material(Shader.Find("FairWeather/Instanced")) { name = "Bush Leaves", color = Color.white, enableInstancing = true };
			material.SetFloat(UseVertexColourId, 1);
			AssetDatabase.CreateAsset(material, path);
			LeafDapple.Apply(material);
			return material;
		}
	}
}
