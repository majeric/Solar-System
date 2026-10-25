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
			string path = $"{Folder}/Rail Glass.mat";
			Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
			if (material == null)
			{
				EnsureFolder(Folder);
				material = new Material(Shader.Find("Heliopause/Vertex Glass")) { name = "Rail Glass" };
				AssetDatabase.CreateAsset(material, path);
			}
			return material;
		}

		/// A plain emissive material of a colour: it only glows, it lights nothing (the lamps beside it are real lights)
		public static Material EmissiveMaterial(string name, Color colour, float strength)
		{
			string path = $"{Folder}/{name}.mat";
			Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
			if (material == null)
			{
				EnsureFolder(Folder);
				material = new Material(Shader.Find("Standard")) { name = name };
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
