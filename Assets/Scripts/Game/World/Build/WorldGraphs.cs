using System;
using System.Collections.Generic;
using GeometryNodes;
using UnityEngine;

namespace World
{
	/// Finds the graph for a plan's kit piece by name, and the inputs a plot hands it. Saved graph assets come from the
	/// kit catalogue's paths (the editor's asset database for now: a player build will need them in Resources); the
	/// province forms that exist only as builder code are made in memory by the editor's provider
	/// (WorldGraphsEditor). A piece with no graph comes back null and is built as a labelled stand-in.
	public static class WorldGraphs
	{
		/// Set by the editor: makes a graph by piece name in memory (forms not yet saved as assets), or null
		public static Func<string, GeometryGraph> EditorProvider;

		/// Pieces never built by the streamer: the plan's hero is the elevator itself, which stands already
		public static readonly HashSet<string> Skipped = new() { "Space Elevator" };

		private static readonly Dictionary<string, GeometryGraph> Cache = new();

		/// The piece's graph (main thread), or null for a stand-in
		public static GeometryGraph Find(string piece)
		{
			if (Cache.TryGetValue(piece, out GeometryGraph cached))
			{
				return cached;
			}

			GeometryGraph graph = null;
			KitItem item = KitCatalogue.Find(piece);
#if UNITY_EDITOR
			if (item != null && item.Source == KitSource.GraphAsset)
			{
				graph = UnityEditor.AssetDatabase.LoadAssetAtPath<GeometryGraph>(item.Path);
			}
#endif
			if (!graph && EditorProvider != null)
			{
				try
				{
					graph = EditorProvider(piece);
				}
				catch (Exception e)
				{
					Debug.LogWarning($"World graphs: making {piece} failed: {e.Message}");
				}
			}

			Cache[piece] = graph;
			return graph;
		}

		/// What a plot hands its piece's graph: the block inputs (Width, Depth, Storeys, Seed) for the province forms,
		/// the brief for an envelope, a plot region for the town and civic graphs
		public static Dictionary<string, object> Parameters(string piece, float width, float depth, int storeys, int seed)
		{
			Dictionary<string, object> p = new Dictionary<string, object> { ["Seed"] = seed };
			switch (piece)
			{
				case "Envelope Hall":
					p["Frontage"] = width;
					p["Depth"] = depth;
					p["Floors"] = Mathf.Max(1, storeys);
					p["Height"] = Mathf.Max(6f, storeys * 3.6f + 2);
					p["Span"] = Mathf.Min(width, depth) * 0.8f;
					p["Glazed"] = 0.4f;
					return p;
				case "Rail Station":
				case "Landing Pad":
					return p;
				case "Pavilion":
				case "Shop House":
				case "Market Stall":
					p["Region"] = Plot(width, depth);
					return p;
				default:
					p["Width"] = width;
					p["Depth"] = depth;
					p["Storeys"] = Mathf.Max(1, storeys);
					return p;
			}
		}

		/// A plot as For Each Region hands it over: a face facing up, width along x, depth along z, and its outline
		public static Geometry Plot(float width, float depth)
		{
			List<Vector3> corners = new List<Vector3>
			{
				new Vector3(-width / 2, 0, -depth / 2), new Vector3(width / 2, 0, -depth / 2),
				new Vector3(width / 2, 0, depth / 2), new Vector3(-width / 2, 0, depth / 2),
			};
			MeshData mesh = new MeshData();
			int[] ids = new int[4];
			for (int k = 0; k < 4; k++)
			{
				ids[k] = mesh.AddPoint(corners[k]);
			}

			mesh.AddFace(ids[3], ids[2], ids[1], ids[0]);
			CurveData curves = new CurveData();
			curves.AddSpline(corners, true);
			return new Geometry { Mesh = mesh, Curves = curves };
		}
	}
}
