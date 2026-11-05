using UnityEditor;
using UnityEngine;

namespace Layout
{
	/// Counts the viaducts' piers standing on ways, rivers' channels or other railways (Majeric, 2026-11-05: "You need to
	/// check if tressel pilots intersect paths"), from the baked cell plans, before and after RailPierSpots moves them: the
	/// piers LayoutEdges builds, the same runs, spacing and deck ends, read without play. Also counts the lane bridges
	/// long enough for a pier in the river (theirs, the landscaping's). Read only. Heliopause > World > Check Viaduct Piers,
	/// or RailPierCheck.Run(body) from an eval
	public static class RailPierCheck
	{
		/// A lane bridge longer than this stands a pier in the middle (LayoutEdges.PierFrom)
		private const float LaneBridgePierFrom = 20;

		[MenuItem("Heliopause/World/Check Viaduct Piers")]
		private static void Menu() => Debug.Log(Run("Humble Abode") + "\n" + Run("Fair Weather"));

		public static string Run(string body)
		{
			LayoutSettings settings = LayoutSettingsAssets.For(body);
			WorldHeights heights = WorldHeightsBaker.Load(body);
			if (heights == null || !System.IO.File.Exists(CellPackBaker.PathFor(body)))
			{
				return $"{body}: not baked";
			}
			RailPierSpots.Tally tally = new RailPierSpots.Tally();
			int laneBridges = 0;
			using CellPack.Reader reader = new CellPack.Reader(CellPackBaker.PathFor(body), LayoutSurfaces.For(body));
			for (int c = 0; c < reader.Count; c++)
			{
				CellPlan plan = reader.Read(c);
				foreach (CellPiece piece in plan.pieces)
				{
					if (WorldCorridors.IsRailway(piece.kind) && piece.track != null && piece.editHeight != null)
					{
						Piece(plan, piece, k => plan.EditedHeight(piece.points[k], heights.HeightAt(plan.ToWorld(piece.points[k])), settings.groundEdits), tally);
					}
				}
				foreach (CellCrossing crossing in plan.crossings)
				{
					laneBridges += crossing.kind == LaneCrossing.LaneBridge && crossing.span > LaneBridgePierFrom ? 1 : 0;
				}
			}
			string examples = string.Join(", ", tally.Examples.ConvertAll(e => $"{e.cell} ({e.hit})"));
			string unresolved = tally.Unresolved.Count > 0 ? $"; left standing where leaving them out would span too far, in cells {string.Join(" ", tally.Unresolved)}" : "";
			return $"{body}: {tally.Wanted} viaduct piers; standing on a way {tally.Before[0]}, a river's channel {tally.Before[1]}, another railway {tally.Before[2]}, a plot {tally.Before[3]} (for example {examples}); " +
				$"by rule {tally.Moved} moved along the line and {tally.Dropped} left out for a longer span; still on a way {tally.After[0]}, a river {tally.After[1]}, a railway {tally.After[2]}, a plot {tally.After[3]}{unresolved}. " +
				$"Lane bridges long enough for a pier in the river: {laneBridges}";
		}

		/// One cell from above, a pixel every quarter metre, written to a picture: its ways (sand), rivers' channels (blue) and
		/// railways (grey), each pier where the spacing put it (red outline) and where the rule stands it (white). For showing
		/// a pier moved off a way without play
		public static string Sketch(string body, int cell, string path)
		{
			LayoutSettings settings = LayoutSettingsAssets.For(body);
			WorldHeights heights = WorldHeightsBaker.Load(body);
			using CellPack.Reader reader = new CellPack.Reader(CellPackBaker.PathFor(body), LayoutSurfaces.For(body));
			CellPlan plan = reader.Read(cell);
			Vector2 least = Vector2.positiveInfinity, most = Vector2.negativeInfinity;
			foreach (Vector2 corner in plan.corners)
			{
				least = Vector2.Min(least, corner);
				most = Vector2.Max(most, corner);
			}
			const int perMetre = 4;
			int w = Mathf.CeilToInt((most.x - least.x) * perMetre), h = Mathf.CeilToInt((most.y - least.y) * perMetre);
			Texture2D picture = new Texture2D(w, h, TextureFormat.RGB24, false);
			Color grass = new Color(0.45f, 0.6f, 0.35f), sand = new Color(0.86f, 0.78f, 0.6f), water = new Color(0.25f, 0.45f, 0.75f), rail = new Color(0.5f, 0.5f, 0.5f);
			for (int y = 0; y < h; y++)
			{
				for (int x = 0; x < w; x++)
				{
					Vector2 p = least + new Vector2(x + 0.5f, y + 0.5f) / perMetre;
					RailPierSpots.Hit under = RailPierSpots.Under(plan, p);
					bool onRail = plan.pieces.Exists(piece => WorldCorridors.IsRailway(piece.kind) && Near(piece, p));
					picture.SetPixel(x, y, (under & RailPierSpots.Hit.River) != 0 ? water : (under & RailPierSpots.Hit.Way) != 0 ? sand : onRail ? rail : grass);
				}
			}
			int shown = 0;
			foreach (CellPiece piece in plan.pieces)
			{
				if (!WorldCorridors.IsRailway(piece.kind) || piece.track == null || piece.editHeight == null)
				{
					continue;
				}
				Piece(plan, piece, k => plan.EditedHeight(piece.points[k], heights.HeightAt(plan.ToWorld(piece.points[k])), settings.groundEdits), null, (wanted, placed) =>
				{
					foreach ((int k, RailPier kind) in wanted)
					{
						Outline(picture, RailPierSpots.Footprint(piece, k, kind), least, perMetre, Color.red);
					}
					foreach ((float k, RailPier kind) in placed)
					{
						Fill(picture, RailPierSpots.Footprint(piece, k, kind), least, perMetre, Color.white);
						shown++;
					}
				});
			}
			picture.Apply();
			System.IO.File.WriteAllBytes(path, picture.EncodeToPNG());
			Object.DestroyImmediate(picture);
			return $"cell {cell}: {w / perMetre} by {h / perMetre} m, {shown} piers, saved to {path}";
		}

		private static bool Near(CellPiece piece, Vector2 p)
		{
			for (int i = 0; i + 1 < piece.points.Length; i++)
			{
				if (ClaimRules.Distance(p, piece.points[i], piece.points[i + 1], out float along) <= Mathf.Lerp(piece.widths[i], piece.widths[i + 1], along) / 2)
				{
					return true;
				}
			}
			return false;
		}

		private static void Outline(Texture2D picture, Vector2[] corners, Vector2 least, int perMetre, Color colour)
		{
			for (int k = 0; k < 4; k++)
			{
				Vector2 a = corners[k], b = corners[(k + 1) % 4];
				int steps = Mathf.CeilToInt((b - a).magnitude * perMetre * 2);
				for (int s = 0; s <= steps; s++)
				{
					Vector2 p = (Vector2.Lerp(a, b, s / (float)steps) - least) * perMetre;
					if (p.x >= 0 && p.y >= 0 && p.x < picture.width && p.y < picture.height)
					{
						picture.SetPixel((int)p.x, (int)p.y, colour);
					}
				}
			}
		}

		private static void Fill(Texture2D picture, Vector2[] corners, Vector2 least, int perMetre, Color colour)
		{
			for (int i = 0; i <= 20; i++)
			{
				Vector2 a = Vector2.Lerp(corners[0], corners[3], i / 20f), b = Vector2.Lerp(corners[1], corners[2], i / 20f);
				Outline(picture, new[] { a, b, b, a }, least, perMetre, colour);
			}
		}

		/// One railway piece's viaduct runs, split as LayoutEdges splits them, and their piers placed by rule; each run's piers
		/// handed to seen, as wanted and as placed
		private static void Piece(CellPlan plan, CellPiece piece, System.Func<int, float> ground, RailPierSpots.Tally tally,
			System.Action<System.Collections.Generic.List<(int point, RailPier kind)>, System.Collections.Generic.List<(float point, RailPier kind)>> seen = null)
		{
			int n = piece.points.Length;
			bool Bored(int k) => piece.bore != null && piece.bore[k];
			bool Raised(int k) => float.IsNaN(piece.editHeight[k]) && !Bored(k);
			int start = 0;
			while (start < n - 1)
			{
				bool bored = Bored(start) && Bored(start + 1);
				bool structure = !bored && Raised(start);
				int longest = bored ? LayoutEdges.BoreRunPoints : LayoutEdges.TrackRunPoints;
				int end = start;
				while (end + 1 < n && end - start + 1 < longest && Bored(end + 1) == bored && (bored || Raised(end + 1) == structure))
				{
					end++;
				}
				if (!bored && end + 1 < n && (Bored(end + 1) || Raised(end + 1) != structure))
				{
					end++;
				}
				if (end > start && structure)
				{
					// The deck: from the first point the line stands DeckClear over the ground to the last (LayoutEdges.DeckEnds)
					int first = -1, last = -1;
					for (int k = start; k <= end; k++)
					{
						if (piece.track[k] - ground(k) >= LayoutEdges.DeckClear)
						{
							first = first < 0 ? k : first;
							last = k;
						}
					}
					if (first < 0)
					{
						first = start;
						last = end;
					}
					System.Collections.Generic.List<(int point, RailPier kind)> wanted = new System.Collections.Generic.List<(int, RailPier)>();
					for (int k = first; k <= last; k++)
					{
						if (Raised(k) && (piece.firstPoint + k) % RailPiers.ColumnEvery == 0 && (k < end || k == n - 1) && LayoutEdges.Stretch(piece.editHeight, k) > LayoutEdges.ShortSpan)
						{
							RailPier kind = RailPiers.At(piece.firstPoint + k, piece.track[k] - ground(k));
							if (kind != RailPier.None)
							{
								wanted.Add((k, kind));
							}
						}
					}
					System.Collections.Generic.List<(float point, RailPier kind)> placed = RailPierSpots.Placed(plan, piece, wanted, first, last, tally);
					seen?.Invoke(wanted, placed);
				}
				start = end > start ? end : end + 1;
			}
		}
	}
}
