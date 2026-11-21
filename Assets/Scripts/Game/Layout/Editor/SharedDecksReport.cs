using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace Layout
{
	/// Where the railway's decks share a side, counted from the baked plans with nothing built or played (SharedDecks, the
	/// rule LayoutEdges.DeckSides lays a viaduct's deck by): every raised point of every cell's railway asked as the
	/// builder asks it, and each turnout looked at for whether the tracks leaving it lose their sides between them.
	/// Writes Temp/shared-decks.txt; a cell's number adds every raised point of that cell and its sides
	public static class SharedDecksReport
	{
		public const string Output = "Temp/shared-decks.txt";

		[MenuItem("Heliopause/World/Count Shared Decks")]
		private static void Menu()
		{
			Debug.Log(Write(EditorPrefs.GetString("Layout.Body", "Humble Abode")));
			EditorUtility.RevealInFinder(Output);
		}

		/// The report's summary; the whole of it in Temp/shared-decks.txt
		public static string Write(string body, int detail = -1)
		{
			string folder = WorldHeightsBaker.Folder;
			WorldCorridors corridors = WorldCorridors.FromBytes(File.ReadAllBytes($"{folder}/{body} Corridors.bytes"));
			SharedDecks shared = new SharedDecks(corridors);
			StringBuilder text = new StringBuilder();
			int raised = 0, leftOff = 0, rightOff = 0, turnouts = 0, onDecks = 0, kept = 0;
			List<(Vector3 at, int cell)> toes = new List<(Vector3, int)>();
			List<(Vector3 at, bool left, bool right)> decks = new List<(Vector3, bool, bool)>();
			List<float> asides = new List<float>();
			using (CellPack.Reader reader = new CellPack.Reader(CellPackBaker.PathFor(body), LayoutSurfaces.For(body)))
			{
				for (int c = 0; c < reader.Count; c++)
				{
					CellPlan plan = reader.Read(c);
					foreach (CellTurnout turnout in plan.turnouts)
					{
						toes.Add((plan.ToWorld(turnout.centre), c));
					}
					foreach (CellPiece piece in plan.pieces)
					{
						if (!WorldCorridors.IsRailway(piece.kind) || piece.track == null || piece.editHeight == null)
						{
							continue;
						}
						int n = piece.points.Length;
						for (int k = 0; k < n; k++)
						{
							bool deck = float.IsNaN(piece.editHeight[k]) && !(piece.bore != null && piece.bore[k]);
							if (!deck && c != detail)
							{
								continue;
							}
							Vector3 at = plan.ToWorld(piece.points[k]);
							Vector3 along = plan.ToWorld(piece.points[Mathf.Min(k + 1, n - 1)]) - plan.ToWorld(piece.points[Mathf.Max(k - 1, 0)]);
							bool left = true, right = true;
							asides.Clear();
							shared.Sides(at.normalized, piece.track[k], along, ref left, ref right, asides);
							if (c == detail)
							{
								text.AppendLine($"cell {c}, corridor point {piece.firstPoint + k}, {(deck ? "raised" : "on the ground or bored")}, track {piece.track[k]:F1} m: left {(left ? "kept" : "off")}, right {(right ? "kept" : "off")}; railways abreast at {string.Join(", ", asides.ConvertAll(a => a.ToString("F2")))} m");
							}
							if (!deck)
							{
								continue;
							}
							raised++;
							leftOff += left ? 0 : 1;
							rightOff += right ? 0 : 1;
							decks.Add((at, left, right));
						}
					}
				}
			}
			// A turnout on a deck: raised points within 25 m of its toe. Its tracks should lose a side within 60 m of it
			foreach ((Vector3 toe, int cell) in toes)
			{
				turnouts++;
				bool deck = false, off = false;
				int near = 0, nearOff = 0;
				foreach ((Vector3 at, bool left, bool right) in decks)
				{
					float away = (at - toe).magnitude;
					deck |= away < 25;
					if (away < 60)
					{
						near++;
						nearOff += left && right ? 0 : 1;
						off |= !left || !right;
					}
				}
				if (!deck)
				{
					continue;
				}
				onDecks++;
				kept += off ? 0 : 1;
				text.AppendLine($"turnout in cell {cell} on a deck: {nearOff} of {near} raised points within 60 m leave a side off{(off ? "" : "  <-- none: both sides kept")}");
			}
			string summary = $"{body}: {raised} raised railway points, {leftOff} leave their left side off and {rightOff} their right; {turnouts} turnouts, {onDecks} on a deck, {kept} of those with no side left off near them";
			text.Insert(0, summary + "\n");
			File.WriteAllText(Output, text.ToString());
			return summary;
		}
	}
}
