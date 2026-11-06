using UnityEditor;
using UnityEngine;
using static Heliopause.GeometryNodes.Editor.CityGraphs;

namespace Heliopause.GeometryNodes.Editor
{
	/// The rail kit's three own materials, made on first use: the tinted glass (the vertex colour is the tint and its
	/// alpha how much it holds back, seen from both sides) and two emissive strips, warm for lamps and cyan for transit
	public static partial class RailGraphs
	{
		public static Material GlassMaterial()
		{
			string path = global::GeometryNodes.GraphFolders.Resolve($"{Folder}/Rail Glass.mat");
			Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
			if (material == null)
			{
				EnsureFolder(Folder);
				material = new Material(Shader.Find("Heliopause/Vertex Glass")) { name = "Rail Glass" };
				AssetDatabase.CreateAsset(material, path);
			}
			return material;
		}

		/// The bore's lining: lit by the bore's own lamps and nothing else, the sun and the sky being on the far side of the
		/// hill (the planet's ground casts no shadow far off, and the sun is a point light with no shadows at all)
		public static Material BoreMaterial()
		{
			string path = global::GeometryNodes.GraphFolders.Resolve($"{Folder}/Rail Bore Lining.mat");
			Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
			if (material == null)
			{
				EnsureFolder(Folder);
				material = new Material(Shader.Find("Heliopause/Bore Lining")) { name = "Rail Bore Lining" };
				AssetDatabase.CreateAsset(material, path);
			}
			return material;
		}

		/// A plain emissive material of a colour: it only glows, it lights nothing (the lamps beside it are real lights)
		public static Material EmissiveMaterial(string name, Color colour, float strength)
		{
			string path = global::GeometryNodes.GraphFolders.Resolve($"{Folder}/{name}.mat");
			Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
			if (material == null)
			{
				EnsureFolder(Folder);
				material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name };
				material.color = colour * 0.3f;
				material.EnableKeyword("_EMISSION");
				material.SetColor("_EmissionColor", colour * strength);
				material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
				AssetDatabase.CreateAsset(material, path);
			}
			return material;
		}
	}
}
