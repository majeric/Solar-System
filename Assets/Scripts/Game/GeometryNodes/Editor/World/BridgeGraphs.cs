using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using GeometryNodes;
using static Heliopause.GeometryNodes.Editor.CityGraphs;

namespace Heliopause.GeometryNodes.Editor
{
	/// The bridge kit's graphs (BridgeKit; docs/world-plan.md, "Paths and where they meet"): the whole bridge, which the world lays over
	/// every crossing of water in the style its way and span choose, and its parts on their own for the trains session to fit to the
	/// line (a girder span, a pair of piers, an abutment). Saved to Assets/GeometryNodes/World/Bridges
	public static class BridgeGraphs
	{
		public const string Folder = "Assets/GeometryNodes/World/Bridges";

		[MenuItem("Tools/Geometry Nodes/Create Bridge Graphs")]
		private static void Menu() => Debug.Log($"Made {Create().Count} bridge graphs in {Folder}");

		public static List<GeometryGraph> Create(bool save = true)
		{
			if (save)
			{
				EnsureFolder(Folder);
			}
			List<GeometryGraph> made = new List<GeometryGraph>();
			foreach ((string name, BridgeKit.Part part) in new[]
			{
				("Bridge", BridgeKit.Part.Bridge), ("Bridge Girder Span", BridgeKit.Part.GirderSpan), ("Bridge Pier", BridgeKit.Part.Pier), ("Bridge Abutment", BridgeKit.Part.Abutment),
			})
			{
				made.Add(Make(Folder, name, b => Graph(b, part), save));
			}
			if (save)
			{
				AssetDatabase.SaveAssets();
			}
			return made;
		}

		private static void Graph(GraphBuilder b, BridgeKit.Part part)
		{
			Param(b, "Curve", ValueKind.Geometry, null, "The way over the bridge, end to end: the bridge follows it on plan, its length the span; a girder's deck takes its heights, an arch's its ends'");
			Param(b, "Style", ValueKind.Int, 0, "0 stone arches, 1 white girder, 2 white tied arch (docs/world-plan.md: by what crosses and how far)", 0, 2, true);
			Param(b, "Width", ValueKind.Float, 4f, "The way's width (m)", 1, 12, true);
			Param(b, "Verge", ValueKind.Float, 1f, "Its verge or kerb each side (m)", 0, 3, true);
			Param(b, "Water", ValueKind.Float, 1.6f, "How far under the deck the water lies (m)", 0.3f, 20, true);
			Param(b, "Bed", ValueKind.Float, 2.6f, "How far under the deck the bed lies (m)", 0.6f, 40, true);
			Param(b, "Surface", ValueKind.Color, new Color(0.62f, 0.55f, 0.42f), "The way's surface (PathStyle.Surface)");
			Param(b, "Edge", ValueKind.Color, PathStyle.Verge, "Its verge or kerb (PathStyle.Edge)");
			Param(b, "Stone", ValueKind.Color, PathStyle.Stone(null), "The province's stone, for abutments, arches and copings (PathStyle.Stone)");
			Param(b, "Colliders", ValueKind.Bool, true, "Boxes to walk on and against");
			Param(b, "Longest", ValueKind.Float, BridgeKit.LongestGirder, "The most a girder spans before a pair of piers between (m): the railway sets its whole span and stands its own", 4, 200, true);
			Param(b, "Channel From", ValueKind.Float, 0f, "Where the river's channel begins along the deck from its middle (m): piers keep off it; To no more: not known", -200, 200, true);
			Param(b, "Channel To", ValueKind.Float, 0f, "Where the river's channel ends along the deck (m)", -200, 200, true);
			GraphBuilder.NodeRef bridge = b.Node("World/Bridge").Setting("Part", part.ToString());
			foreach (string input in new[] { "Curve", "Style", "Width", "Verge", "Water", "Bed", "Surface", "Edge", "Stone", "Colliders", "Longest", "Channel From", "Channel To" })
			{
				bridge = bridge.FromInput(input, input);
			}
			b.Output(bridge.Label(part == BridgeKit.Part.Bridge ? "The bridge" : part.ToString()), "Mesh");
		}
	}
}
