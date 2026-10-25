using System.Collections.Generic;
using GeometryNodes;
using Heliopause.GeometryNodes.Editor;
using UnityEditor;

namespace World
{
	/// Hands the world streamer the graphs that exist only as builder code so far (the province forms, the building
	/// envelopes, the rail kit), made in memory the first time a piece asks; a saved asset wins where there is one.
	[InitializeOnLoad]
	public static class WorldGraphsEditor
	{
		private static Dictionary<string, GeometryGraph> _formsA, _formsB, _envelopes, _rail;

		static WorldGraphsEditor()
		{
			WorldGraphs.EditorProvider = Make;
		}

		private static GeometryGraph Make(string piece)
		{
			foreach ((string province, string form, ProvinceFormsA.Block[] _) in ProvinceFormsA.Forms)
			{
				if (form == piece)
				{
					GeometryGraph saved = AssetDatabase.LoadAssetAtPath<GeometryGraph>($"{ProvinceFormsA.Root}/{province}/{form}.asset");
					if (saved)
					{
						return saved;
					}

					_formsA ??= ProvinceFormsA.CreateAll(false);
					return _formsA.TryGetValue(piece, out GeometryGraph g) ? g : null;
				}
			}

			foreach (ProvinceFormsB.FormDef def in ProvinceFormsB.Forms)
			{
				if (def.Name == piece)
				{
					GeometryGraph saved = ProvinceFormsB.Load(def);
					if (saved)
					{
						return saved;
					}

					_formsB ??= ProvinceFormsB.CreateAll(false);
					return _formsB.TryGetValue(piece, out GeometryGraph g) ? g : null;
				}
			}

			if (piece.StartsWith("Envelope "))
			{
				string envelope = piece.Substring("Envelope ".Length);
				GeometryGraph saved = AssetDatabase.LoadAssetAtPath<GeometryGraph>($"{BuildingGraphs.Folder}/{envelope}.asset");
				if (saved)
				{
					return saved;
				}

				_envelopes ??= BuildingGraphs.CreateAll(false);
				return _envelopes.TryGetValue(envelope, out GeometryGraph g) ? g : null;
			}

			if (piece.StartsWith("Rail "))
			{
				GeometryGraph saved = RailGraphs.Load(piece);
				if (saved)
				{
					return saved;
				}

				_rail ??= RailGraphs.CreateAll(false);
				return _rail.TryGetValue(piece, out GeometryGraph g) ? g : null;
			}

			return null;
		}
	}
}
