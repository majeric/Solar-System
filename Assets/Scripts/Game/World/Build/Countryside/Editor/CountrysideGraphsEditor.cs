using System.Collections.Generic;
using GeometryNodes;
using Heliopause.GeometryNodes.Editor;
using UnityEditor;

namespace World
{
	/// Hands the countryside the boundary and crop graphs (Field Wall, Hedge Run, Tea Row...) where they exist only as builder
	/// code so far: a saved asset wins, else they are made in memory once
	[InitializeOnLoad]
	public static class CountrysideGraphsEditor
	{
		private static Dictionary<string, GeometryGraph> _boundaries, _crops;

		static CountrysideGraphsEditor()
		{
			CountrysideLibrary.EditorGraphs = Make;
		}

		private static GeometryGraph Make(string piece)
		{
			if (System.Array.IndexOf(CropGraphs.Names, piece) >= 0)
			{
				GeometryGraph crop = AssetDatabase.LoadAssetAtPath<GeometryGraph>($"{CropGraphs.Folder}/{piece}.asset");
				if (crop)
				{
					return crop;
				}

				_crops ??= CropGraphs.CreateAll(false);
				return _crops.TryGetValue(piece, out GeometryGraph made) ? made : null;
			}

			if (System.Array.IndexOf(BoundaryGraphs.Names, piece) < 0)
			{
				return null;
			}

			GeometryGraph saved = BoundaryGraphs.Load(piece);
			if (saved)
			{
				return saved;
			}

			_boundaries ??= BoundaryGraphs.CreateAll(false);
			return _boundaries.TryGetValue(piece, out GeometryGraph g) ? g : null;
		}
	}
}
