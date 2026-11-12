using UnityEditor;
using UnityEngine;
using GeometryNodes;
using static Heliopause.GeometryNodes.Editor.CityGraphs;

namespace Heliopause.GeometryNodes.Editor
{
	/// The Bank Face's graph (BankFace; docs/intersections-kit.md, pieces 10 to 12): a railway bank's stone faces over a stream, the
	/// stream's segmental arch and up to two Passages for riverside walks in them, which Layout.LayoutEdges lays at every crossing of a
	/// stream on a bank. Saved beside the rail kit's graphs as Rail Bank Face
	public static class BankFaceGraphs
	{
		public const string Name = "Rail Bank Face";

		[MenuItem("Tools/Geometry Nodes/Create Bank Face Graph")]
		private static void Menu() => Debug.Log($"Made {(Create() ? 1 : 0)} bank face graph in {RailGraphs.Folder}");

		public static GeometryGraph Create(bool save = true)
		{
			if (save)
			{
				EnsureFolder(RailGraphs.Folder);
			}
			GeometryGraph made = Make(RailGraphs.Folder, Name, Graph, save);
			if (save)
			{
				AssetDatabase.SaveAssets();
			}
			return made;
		}

		private static void Graph(GraphBuilder b)
		{
			Param(b, "Span", ValueKind.Float, 4.2f, "The stream's arch, square to it: its width and a 0.6 m ledge each side in the country, its width in a town (m)", 1, 20, true);
			Param(b, "Springing", ValueKind.Float, BankFace.Lip, "The stream arch's springing over the bed: the stream's ground, or the water and 0.3 for the Low Arch (m)", 0.3f, 6, true);
			Param(b, "Inner", ValueKind.Float, 8f, "From the line's middle to each headwall's inner face, square to the line: where the ground stops the bank (m)", 1, 40, true);
			Param(b, "Left End", ValueKind.Float, 6f, "The face's end on the left of the stream from its middle, square to it (m)", 1, 40, true);
			Param(b, "Right End", ValueKind.Float, 6f, "The face's end on the right (m)", 1, 40, true);
			Param(b, "Skew", ValueKind.Float, 0f, "The stream's angle off square to the line (degrees, the kit's 0, 15, 30, 45)", -45, 45, true);
			Param(b, "Least Coping", ValueKind.Float, 0f, "The ground's coping line over the bed (BankFace.CopingLine): the face's top is this or the tallest crown's (m)", 0, 12, true);
			Param(b, "Left Passage", ValueKind.Float, 0f, "A Passage left of the stream: its middle from the stream's, square to it; 0 none (m)", 0, 30, true);
			Param(b, "Left Floor", ValueKind.Float, BankFace.Lip, "Its floor over the stream's bed (m)", -1, 8, true);
			Param(b, "Left Headroom", ValueKind.Float, BankFace.PathHeadroom, "Its headroom at the crown (m)", 1.8f, 5, true);
			Param(b, "Right Passage", ValueKind.Float, 0f, "A Passage right of the stream; 0 none (m)", 0, 30, true);
			Param(b, "Right Floor", ValueKind.Float, BankFace.Lip, "Its floor over the stream's bed (m)", -1, 8, true);
			Param(b, "Right Headroom", ValueKind.Float, BankFace.PathHeadroom, "Its headroom at the crown (m)", 1.8f, 5, true);
			Param(b, "Passage Width", ValueKind.Float, 3.5f, "A Passage's clear width: the walk and 0.5 m each side (m)", 1.5f, 8, true);
			Param(b, "Stone", ValueKind.Color, PathStyle.Stone(null), "The province's stone (PathStyle.Stone)");
			Param(b, "Surface", ValueKind.Color, new Color(0.62f, 0.55f, 0.42f), "A Passage's floor: the walk's surface (PathStyle)");
			Param(b, "Lamps", ValueKind.Bool, false, "Wall lamps in the Passages (always in a town)");
			Param(b, "Colliders", ValueKind.Bool, true, "Boxes to walk on and against");
			GraphBuilder.NodeRef face = b.Node("World/Bank Face");
			foreach (string input in new[]
			{
				"Span", "Springing", "Inner", "Left End", "Right End", "Skew", "Least Coping", "Left Passage", "Left Floor", "Left Headroom", "Right Passage", "Right Floor", "Right Headroom",
				"Passage Width", "Stone", "Surface", "Lamps", "Colliders",
			})
			{
				face = face.FromInput(input, input);
			}
			b.Output(face.Label("The Bank Face"), "Mesh");
		}
	}
}
