using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace Layout
{
	/// The ground edits: railway beds at the track, their sides meeting the ground, terraces close to the hill, river
	/// beds never rising downstream, the railways' claims holding their earthworks, and a cell's own plan giving the same
	/// edited ground as the whole world's edits. Needs every layer up to the cell plans made
	public class WorldGroundEditsTests
	{
		private static WorldHeights heights;
		private static WorldCells cells;
		private static WorldGroundEdits edits;
		private static WorldLakes lakes;
		private static WorldStreets streets;
		private static List<Bench>[] benches;

		private static void Load()
		{
			heights ??= WorldHeightsBaker.Load("Humble Abode");
			cells ??= WorldCellsBaker.Load("Humble Abode");
			edits ??= WorldGroundEditsBaker.Load("Humble Abode");
			lakes ??= WorldLakesBaker.Load("Humble Abode");
			streets ??= WorldStreetsBaker.Load("Humble Abode");
			benches ??= streets.BenchesByCell(cells);
		}

		/// The terraces' tests have nothing to test while terracing is off (GroundEditSettings.Terraces; Majeric,
		/// 2026-10-26: "revert the terracing for now"): skipped, not failed
		private static void IfTerraced()
		{
			if (!edits.Settings.Terraces)
			{
				Assert.Ignore("terracing is off (GroundEditSettings.Terraces)");
			}
		}

		/// The edited ground from the whole world's edits: every line near the point, every pad, the bench it is on and the
		/// settlement's whole outline
		private static float EditedInWorld(Vector3 point, float ground, int cell, int settlement)
		{
			List<LineEdit> near = new List<LineEdit>();
			foreach (LineEdit line in edits.Lines)
			{
				for (int i = 0; i < line.points.Length; i += 4)
				{
					if ((line.points[i] - point).sqrMagnitude < 400 * 400)
					{
						near.Add(line);
						break;
					}
				}
			}
			float level = WorldStreets.LevelAt(cells.Seeds[cell], point, benches[cell], out float fromEdge);
			float weight = float.IsNaN(level) ? 0 : WorldGroundEdits.TerraceWeight(point, edits.Outlines[settlement], edits.Settings.EdgeBlend) *
			                                        WorldGroundEdits.Bank(fromEdge, edits.Settings.BankWidth);
			return WorldGroundEdits.Edited(point, ground, level, weight, near, edits.Pads, edits.Settings.PadFlat, edits.Settings.SideSlope);
		}

		/// On a railway's centreline, taken alone, the ground is the track (to a centimetre)
		[Test]
		public void BedIsTheTrack()
		{
			Load();
			int checkedPoints = 0;
			foreach (LineEdit line in edits.Lines)
			{
				if (!line.railway)
				{
					continue;
				}
				for (int i = 0; i < line.points.Length; i += 7)
				{
					if (float.IsNaN(line.height[i]))
					{
						continue;
					}
					float edited = WorldGroundEdits.Edited(line.points[i], heights.HeightAt(line.points[i]), float.NaN, 0, new[] { line }, new PadEdit[0], 0, edits.Settings.SideSlope);
					Assert.AreEqual(line.height[i], edited, 0.01f, $"railway point {i}");
					checkedPoints++;
				}
			}
			Assert.Greater(checkedPoints, 350);
		}

		/// Across a railway the edited ground has no cliff: from the centre out past its sides, each small step changes
		/// it no more than the natural ground's own change plus the side's slope (and the track's gradient) allows
		[Test]
		public void SidesMeetTheGround()
		{
			Load();
			int checkedPoints = 0;
			foreach (LineEdit line in edits.Lines)
			{
				if (!line.railway)
				{
					continue;
				}
				for (int i = 1; i < line.points.Length - 1; i += 17)
				{
					// A side at its furthest stands steeper, as a retaining wall
					if (float.IsNaN(line.height[i - 1] + line.height[i] + line.height[i + 1]) || line.sides[i] < 1 || Mathf.Max(line.sides[i - 1], line.sides[i], line.sides[i + 1]) >= edits.Settings.MaxSides - 0.01f)
					{
						continue;
					}
					Vector3 up = line.points[i].normalized;
					Vector3 side = Vector3.Cross(up, line.points[i + 1] - line.points[i - 1]).normalized;
					const float step = 0.25f;
					// On a curve the nearest point of the track slides along it as the point moves out, so its gradient
					// adds a little
					float grade = Mathf.Abs(line.height[i + 1] - line.height[i - 1]) / Mathf.Max(0.1f, Vector3.Distance(line.points[i + 1], line.points[i - 1]));
					float lastGround = 0;
					float lastEdited = 0;
					for (float d = 0; d < line.half[i] + line.sides[i] + 3; d += step)
					{
						Vector3 p = (line.points[i] + side * d).normalized * line.points[i].magnitude;
						float ground = heights.HeightAt(p);
						float edited = WorldGroundEdits.Edited(p, ground, float.NaN, 0, new[] { line }, new PadEdit[0], 0, edits.Settings.SideSlope);
						if (d > 0)
						{
							Assert.LessOrEqual(Mathf.Abs(edited - lastEdited), Mathf.Abs(ground - lastGround) + step * (1 / edits.Settings.SideSlope + 2 * grade) + 0.05f, $"railway point {i}, {d:F2} m out: edited {lastEdited:F3} to {edited:F3}, ground {lastGround:F3} to {ground:F3}, track {line.height[i]:F3}, half {line.half[i]:F2}, sides {line.sides[i]:F2}, line of {line.points.Length}");
						}
						lastGround = ground;
						lastEdited = edited;
					}
					Assert.AreEqual(lastGround, lastEdited, 1e-4f, $"railway point {i}: the ground past the sides is untouched");
					checkedPoints++;
				}
			}
			Assert.Greater(checkedPoints, 100);
		}

		/// Each bench is level within the ground it covers (between the lowest and highest of its corners and middle), and
		/// no settlement's step is more than the most allowed
		[Test]
		public void TerracesStayCloseToTheHill()
		{
			Load();
			IfTerraced();
			foreach (float step in edits.Steps)
			{
				Assert.LessOrEqual(step, edits.Settings.TerraceStep + 1e-4f);
			}
			Assert.Greater(streets.Benches.Length, 100);
			for (int i = 0; i < streets.Benches.Length; i += 3)
			{
				Bench bench = streets.Benches[i];
				Vector3 middle = Vector3.zero;
				foreach (Vector3 p in bench.corners)
				{
					middle += p / bench.corners.Length;
				}
				float low = heights.HeightAt(middle);
				float high = low;
				foreach (Vector3 p in bench.corners)
				{
					low = Mathf.Min(low, heights.HeightAt(p));
					high = Mathf.Max(high, heights.HeightAt(p));
				}
				Assert.GreaterOrEqual(bench.level, low - 1, $"bench {i}");
				Assert.LessOrEqual(bench.level, high + 1, $"bench {i}");
			}
		}

		/// No sheer step between benches: across a bench's edge the edited ground keeps to the natural ground's own change
		/// plus a bank's slope (the bench's offset from the ground over the bank's width)
		[Test]
		public void BenchesMeetInBanks()
		{
			Load();
			IfTerraced();
			float bank = edits.Settings.BankWidth;
			Assert.Greater(bank, 0);
			int checkedBenches = 0;
			for (int i = 0; i < streets.Benches.Length; i += 7)
			{
				Bench bench = streets.Benches[i];
				Vector3 seed = cells.Seeds[bench.cell];
				Vector3 a = bench.corners[0];
				Vector3 b = bench.corners[1];
				Vector3 middle = (a + b) / 2;
				Vector3 centre = Vector3.zero;
				foreach (Vector3 p in bench.corners)
				{
					centre += p / bench.corners.Length;
				}
				Vector3 inward = (centre - middle).normalized;
				float lastGround = 0;
				float lastEdited = 0;
				float steepest = 0;
				float offset = 0;
				for (float d = -1; d <= bank + 1; d += 0.25f)
				{
					Vector3 p = (middle + inward * d).normalized * seed.magnitude;
					float ground = heights.HeightAt(p);
					float level = WorldStreets.LevelAt(seed, p, benches[bench.cell], out float fromEdge);
					float edited = float.IsNaN(level) ? ground : Mathf.Lerp(ground, level, WorldGroundEdits.Bank(fromEdge, bank));
					offset = float.IsNaN(level) ? offset : Mathf.Max(offset, Mathf.Abs(level - ground));
					if (d > -1)
					{
						steepest = Mathf.Max(steepest, Mathf.Abs(edited - lastEdited) - Mathf.Abs(ground - lastGround));
					}
					lastGround = ground;
					lastEdited = edited;
				}
				// The smooth step's steepest is half again its mean: the bench's offset from the ground over the bank
				Assert.LessOrEqual(steepest, 0.25f * 1.5f * offset / bank + 0.05f, $"bench {i}");
				checkedBenches++;
			}
			Assert.Greater(checkedBenches, 100);
		}

		/// Every plot of a terraced settlement sits on one bench: its corners (drawn in a little) all on the same one
		[Test]
		public void PlotsSitOnOneBench()
		{
			Load();
			IfTerraced();
			int checkedPlots = 0;
			for (int i = 0; i < streets.Plots.Length; i += 5)
			{
				Plot plot = streets.Plots[i];
				if (edits.Steps[plot.settlement] <= 0)
				{
					continue;
				}
				Vector3 centre = Vector3.zero;
				foreach (Vector3 p in plot.corners)
				{
					centre += p / plot.corners.Length;
				}
				Vector3 seed = cells.Seeds[plot.cell];
				float level = WorldStreets.LevelAt(seed, centre, benches[plot.cell]);
				Assert.IsFalse(float.IsNaN(level), $"plot {i} on a bench");
				foreach (Vector3 p in plot.corners)
				{
					Assert.AreEqual(level, WorldStreets.LevelAt(seed, Vector3.Lerp(p, centre, 0.05f), benches[plot.cell]), 1e-4f, $"plot {i}");
				}
				checkedPlots++;
			}
			Assert.Greater(checkedPlots, 500);
		}

		/// Benches are about as deep as asked: a settlement's step is its slope times the bench depth (so gentle ground
		/// gets low steps, not wide plates), and a step too low to matter leaves the ground alone
		[Test]
		public void StepsFollowTheSlope()
		{
			Load();
			IfTerraced();
			int terraced = 0;
			int gentle = 0;
			for (int s = 0; s < edits.Steps.Length; s++)
			{
				float step = edits.Steps[s];
				Assert.IsTrue(step == 0 || step >= edits.Settings.LeastStep, $"settlement {s}'s step {step}");
				terraced += step > 0 ? 1 : 0;
				gentle += step > 0 && step < edits.Settings.TerraceStep / 2 ? 1 : 0;
			}
			Debug.Log($"ground edits: {terraced} of {edits.Steps.Length} settlements terraced, {gentle} with steps under half the most");
			Assert.Greater(terraced, 0);
			Assert.Greater(gentle, 0);
		}

		/// At a settlement's outline the terraces have faded to the natural ground: no cliff where the town meets the
		/// country
		[Test]
		public void TerracesFadeAtTheEdge()
		{
			Load();
			IfTerraced();
			int checkedPoints = 0;
			for (int s = 0; s < edits.Steps.Length; s++)
			{
				if (edits.Steps[s] <= 0)
				{
					continue;
				}
				Vector3[] outline = edits.Outlines[s];
				for (int i = 0; i + 1 < outline.Length; i += 2)
				{
					Vector3 p = (outline[i] + outline[i + 1]) / 2;
					float ground = heights.HeightAt(p);
					float weight = WorldGroundEdits.TerraceWeight(p, outline, edits.Settings.EdgeBlend);
					float edited = WorldGroundEdits.Edited(p, ground, ground + edits.Steps[s], weight, new LineEdit[0], new PadEdit[0], 0, edits.Settings.SideSlope);
					Assert.AreEqual(ground, edited, 1e-3f, $"settlement {s}, outline edge {i / 2}");
					checkedPoints++;
				}
			}
			Assert.Greater(checkedPoints, 100);
		}

		/// A river's bed only ever falls downstream, and lies below the ground at its line
		[Test]
		public void RiverBedsNeverRise()
		{
			Load();
			int rivers = 0;
			foreach (LineEdit line in edits.Lines)
			{
				if (line.railway)
				{
					continue;
				}
				for (int i = 1; i < line.height.Length; i++)
				{
					Assert.LessOrEqual(line.height[i], line.height[i - 1], $"river point {i}");
					// (unless held up to a lake it is reaching, where the ground dips to the water)
					bool byLake = !float.IsNaN(lakes.SurfaceAt(line.points[0], 22)) && i < 16 || !float.IsNaN(lakes.SurfaceAt(line.points[line.points.Length - 1], 22));
					if (!byLake)
					{
						Assert.Less(line.height[i], heights.HeightAt(line.points[i]), $"river point {i} below its ground");
					}
				}
				rivers++;
			}
			Assert.Greater(rivers, 10);
		}

		/// Every point a railway's earthworks change (bed and sides) is claimed
		[Test]
		public void ClaimsHoldTheEarthworks()
		{
			Load();
			WorldClaims claims = WorldClaimsBaker.Load("Humble Abode");
			claims.Candidates(cells, out List<int>[] lineCandidates, out List<int>[] spotCandidates);
			List<int> none = new List<int>();
			int checkedPoints = 0;
			foreach (LineEdit line in edits.Lines)
			{
				if (!line.railway)
				{
					continue;
				}
				for (int i = 1; i < line.points.Length - 1; i += 13)
				{
					if (float.IsNaN(line.height[i]) || line.sides[i] < 2)
					{
						continue;
					}
					Vector3 up = line.points[i].normalized;
					Vector3 side = Vector3.Cross(up, line.points[i + 1] - line.points[i - 1]).normalized;
					// Up to a quarter metre inside the claim's edge, where a side cut short stands as a wall
					for (float d = -line.half[i] - line.sides[i] + 0.25f; d <= line.half[i] + line.sides[i] - 0.25f; d += 1)
					{
						Vector3 p = (line.points[i] + side * d).normalized * line.points[i].magnitude;
						float ground = heights.HeightAt(p);
						if (Mathf.Abs(WorldGroundEdits.Edited(p, ground, float.NaN, 0, new[] { line }, new PadEdit[0], 0, edits.Settings.SideSlope) - ground) < 0.01f)
						{
							continue;
						}
						int c = cells.CellAt(p);
						Assert.AreNotEqual(ClaimKind.None, claims.ClaimAt(p, c, lineCandidates[c] ?? none, spotCandidates[c] ?? none), $"railway point {i}, {d:F0} m across");
						checkedPoints++;
					}
				}
			}
			Assert.Greater(checkedPoints, 1000);
		}

		/// A cell's plan alone gives the same edited ground as the whole world's edits (to a centimetre), at points all
		/// over the cells that have edits
		[Test]
		public void CellPlanGivesTheWorldsGround()
		{
			Load();
			using CellPack.Reader reader = new CellPack.Reader(CellPackBaker.PathFor("Humble Abode"));
			System.Random random = new System.Random(7);
			int samples = 0;
			int edited = 0;
			int disagree = 0;
			float most = 0;
			string worst = "";
			for (int c = 0; c < cells.Count; c += 7)
			{
				CellPlan plan = reader.Read(c);
				if (plan.pieces.Count == 0 && plan.terraceStep == 0)
				{
					continue;
				}
				for (int k = 0; k < 12; k++)
				{
					// A point anywhere inside the cell: part way from the seed to a corner, then towards the next
					int corner = random.Next(plan.corners.Length);
					Vector2 local = Vector2.Lerp(Vector2.Lerp(Vector2.zero, plan.corners[corner], (float)random.NextDouble()),
						plan.corners[(corner + 1) % plan.corners.Length], (float)random.NextDouble() * 0.5f);
					Vector3 p = plan.ToWorld(local);
					if (cells.CellAt(p) != c)
					{
						continue;
					}
					float ground = heights.HeightAt(p);
					float world = EditedInWorld(p, ground, c, plan.settlement);
					float fromPlan = plan.EditedHeight(local, ground, edits.Settings);
					samples++;
					edited += Mathf.Abs(world - ground) > 0.01f ? 1 : 0;
					disagree += Mathf.Abs(world - fromPlan) > 0.01f ? 1 : 0;
					if (Mathf.Abs(world - fromPlan) > most)
					{
						most = Mathf.Abs(world - fromPlan);
						worst = $"cell {c} at {p}: ground {ground:F2}, the world's {world:F2}, the plan's {fromPlan:F2}";
					}
				}
			}
			Debug.Log($"ground edits: {samples} points, {edited} edited, {disagree} where the plan disagrees, by {most:F2} m at most: {worst}");
			// (enough points to mean something: about 270 with the terraces off, 800 and more with them)
			Assert.Greater(edited, 200);
			// (the game asks the plans' way; where a railway's cutting meets a river the whole line can pick another nearest)
			Assert.LessOrEqual(disagree, samples / 200, $"{disagree} of {samples} points disagree");
		}

		[Test]
		public void EditsRoundTripThroughBytes()
		{
			Load();
			WorldGroundEdits back = WorldGroundEdits.FromBytes(edits.ToBytes());
			Assert.AreEqual(edits.Lines.Length, back.Lines.Length);
			Assert.AreEqual(edits.Pads.Length, back.Pads.Length);
			LineEdit a = edits.Lines[edits.Lines.Length / 2];
			LineEdit b = back.Lines[edits.Lines.Length / 2];
			Assert.AreEqual(a.points[1], b.points[1]);
			Assert.AreEqual(a.sides[1], b.sides[1]);
		}

		/// A deck's ground is only ever cut: a bank over the line comes down clear of it, and a river's channel under it stays
		[Test]
		public void GroundUnderADeckIsCutAndNeverFilled()
		{
			LineEdit line = new LineEdit
			{
				railway = true, points = new[] { Vector3.up * 6000, Vector3.up * 6000 + Vector3.forward * 20 }, half = new float[] { 4, 4 }, sides = new float[] { 8, 8 },
				height = new[] { float.NaN, float.NaN }, ceiling = new[] { 8.4f, 8.4f }, bore = new bool[2],
			};
			Vector3 point = Vector3.up * 6000 + Vector3.forward * 10;
			List<LineEdit> lines = new List<LineEdit> { line };
			Assert.AreEqual(8.4f, WorldGroundEdits.Edited(point, 14, float.NaN, 0, lines, new List<PadEdit>(), 0.8f, 1), 0.001f, "the bank comes down");
			Assert.AreEqual(3f, WorldGroundEdits.Edited(point, 3, float.NaN, 0, lines, new List<PadEdit>(), 0.8f, 1), 0.001f, "the channel stays");
		}
	}
}
