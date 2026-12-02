using System.Collections;
using System.Collections.Generic;
using GeometryNodes;
using UnityEngine;

namespace Layout
{
	public partial class LayoutEdges
	{
		/// A sky tower is sunk as every building is, so its foot never shows a line of light (m)
		internal const float TowerSink = Sink;

		/// A sky tower drawn by one set of tiles at every distance (Majeric, 2026-11-25, on towers that loaded in, popped out
		/// and loaded in again: one owner, not two systems guessing about each other). Each of its parts is one more of its kind
		/// in the tiles, in a group of its own that the edges never hide; a stretched part's kind carries a far level at the
		/// stand-ins' resolution past FarReach (LayoutTiles.SetFar), so the shaders dissolve its near model into its far one by
		/// distance alone. Each kind is made once, as the edges make a town part's (BuildEntry). The skyline places and takes
		/// these (CitySkyline), from as far as the tower stands two pixels tall to its foot; the edges build only its box to
		/// walk into. root is its foot, already sunk
		internal static IEnumerator PlaceTower(LayoutTiles tiles, Dictionary<string, int> kits, int group, CellFeature feature, Matrix4x4 root, List<LayoutTiles.Placed> placed)
		{
			List<Heliopause.GeometryNodes.TownPiece> pieces = new List<Heliopause.GeometryNodes.TownPiece>();
			Compose(feature, true, pieces);
			foreach (Heliopause.GeometryNodes.TownPiece piece in pieces)
			{
				string kit = PartKit(piece.Part, true, true);
				if (!kits.ContainsKey(kit))
				{
					string plain = PartGraph(piece.Part, true);
					// (a stretched part without its levels: the near model, then the far level; another part with its levels)
					GeometryGraph graph = kit != plain ? FeatureGraph(plain) : PartGraphWithLevels(piece.Part, true);
					GraphJob job = graph ? GraphJob.Start(graph, new Dictionary<string, object>(), Matrix4x4.identity, realise: true, context: LevelOfDetailNode.WithoutMiddle()) : null;
					while (job != null && !job.IsDone)
					{
						yield return FrameBudget.Wait;
					}
					// (made meanwhile for another tower or a town's building: that one stands)
					if (!kits.ContainsKey(kit))
					{
						GeometryOutput output = job != null && job.Result != null && job.Failure == null ? GeometryOutput.From(job.Result, middleLevel: false) : null;
						Ada3DBaked.Swap(output, plain);
						int made = output != null ? tiles.AddKit(kit, output, true, BuildingMaterials, true) : -1;
						if (made >= 0 && kit != plain)
						{
							tiles.SetFar(made, CitySkyline.LowPart(piece.Part), BuildingMaterials, LayoutTiles.FarReach);
						}
						kits[kit] = made;
					}
					yield return null;
				}
				if (kits[kit] >= 0)
				{
					placed.Add(tiles.Add(group, kits[kit], root * piece.Local));
				}
			}
		}
	}
}
