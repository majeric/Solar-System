using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using GeometryNodes;
using static GeometryNodes.Editor.GeometryNodesTests;

namespace Heliopause.GeometryNodes.Editor
{
	/// The landscape's biome borders are soft (Majeric: not one splat layer per cell, plants not stopping at one line):
	/// the terrain's painting blends over about 10 m and plants of the two biomes mingle across the border
	public partial class HeliopauseNodesTests
	{
		/// A border along a row of the map with a clean 15 m of one biome on its west and another on its east: x where
		/// the biome changes, z of the row, and the two biomes
		private static (float X, float Z, LandscapeMap.Biome West, LandscapeMap.Biome East) CleanBorder(float z0 = 300)
		{
			for (float z = z0; z < 800; z += 37)
			{
				for (float x = 20f; x < 980; x += 0.5f)
			{
				LandscapeMap.Biome a = LandscapeMap.At(x, z);
				LandscapeMap.Biome b = LandscapeMap.At(x + 0.5f, z);
				if (a == b)
				{
					continue;
				}
				bool clean = true;
				for (float d = 0.5f; d <= 15 && clean; d += 0.5f)
				{
					clean = LandscapeMap.At(x - d + 0.5f, z) == a && LandscapeMap.At(x + 0.5f + d, z) == b;
				}
				if (clean)
				{
					return (x + 0.25f, z, a, b);
				}
			}
			}

			Assert.Fail("no clean border on the map");
			return default;
		}

		[Test]
		public void BiomeSplatBlendsOverAboutTenMetresAtABorder()
		{
			(float bx, float bz, LandscapeMap.Biome west, LandscapeMap.Biome east) = CleanBorder();
			// A square of the builder's texels (250 m over 128) centred on the border, its middle row through it
			const int res = 32;
			const float step = 250f / 128;
			float x0 = bx - res / 2f * step;
			float[,,] w = LandscapeMap.SplatWeights(x0, bz - (res / 2f + 0.5f) * step, res * step, res);
			int row = res / 2;
			List<(float D, float West, float East)> profile = new List<(float D, float West, float East)>();
			for (int i = 0; i < res; i++)
			{
				profile.Add((x0 + (i + 0.5f) * step - bx, w[row, i, (int)west], w[row, i, (int)east]));
			}
			string text = string.Join(" ", profile.Select(p => $"{p.D:0.0}:{p.West:0.00}"));
			for (int i = 0; i < res; i++)
			{
				(float d, float a, float b) = profile[i];
				float sum = 0f;
				for (int k = 0; k < LandscapeMap.BiomeCount; k++)
				{
					sum += w[row, i, k];
				}
				Assert.AreEqual(1, sum, 1e-4f, "the weights add up to one");
				Assert.AreEqual(1, a + b, 1e-4f, "only the two biomes near this border");
				if (d < -6)
				{
					Assert.AreEqual(1, a, 1e-4f, $"all {west} more than 6 m in: {text}");
				}
				if (d > 6)
				{
					Assert.AreEqual(0, a, 1e-4f, $"no {west} more than 6 m into {east}: {text}");
				}
			}

			// Falling steadily across the border, from most to least within 4 m either side
			for (int i = 1; i < res; i++)
			{
				Assert.LessOrEqual(profile[i].West, profile[i - 1].West + 1e-4f, text);
			}
			float[] near = profile.Where(p => Mathf.Abs(p.D) < 1.5f).Select(p => p.West).ToArray();
			Assert.IsTrue(near.All(v => v > 0.25f && v < 0.75f), $"half and half at the border: {text}");
			Assert.Greater(profile.First(p => p.D > -4.5f).West, 0.75f, text);
			Assert.Less(profile.Last(p => p.D < 4.5f).West, 0.25f, text);
			float blending = profile.Count(p => p.West > 0.01f && p.West < 0.99f) * step;
			Assert.That(blending, Is.InRange(7f, 13f), $"the blend about 10 m wide: {text}");

			// Two neighbouring squares agree at their seam (the biomes are read past each square's edge)
			float[,,] left = LandscapeMap.SplatWeights(bx - 16 * step, bz, 16 * step, 16);
			float[,,] right = LandscapeMap.SplatWeights(bx, bz, 16 * step, 16);
			float[,,] whole = LandscapeMap.SplatWeights(bx - 16 * step, bz, 32 * step, 32);
			for (int k = 0; k < LandscapeMap.BiomeCount; k++)
			{
				Assert.AreEqual(whole[3, 15, k], left[3, 15, k], 1e-5f);
				Assert.AreEqual(whole[3, 16, k], right[3, 0, k], 1e-5f);
			}
		}

		[Test]
		public void BiomeCellsInterleaveNeighbouringBiomesAcrossABorder()
		{
			(float bx, float bz, LandscapeMap.Biome west, LandscapeMap.Biome east) = CleanBorder();
			GraphResult r = Run(b => b.Output(b.Node("Terrain/Biome Cells").Set("Biomes", west + ", " + east).Set("Spacing", 1f), "Points"));
			PointCloud cloud = r.Geometry.Points;
			int[] biome = cloud.Attrs.Get("biome").Ints();
			// Points within 15 m of the row, by how far east of the border (on their own row) they stand, in 3 m bands
			SortedDictionary<int, (int West, int East)> bands = new SortedDictionary<int, (int West, int East)>();
			for (int i = 0; i < cloud.Count; i++)
			{
				Vector3 p = cloud.Positions[i];
				if (Mathf.Abs(p.z - bz) > 15 || Mathf.Abs(p.x - bx) > 24)
				{
					continue;
				}
				float border = float.NaN;
				for (float x = bx - 20; x < bx + 20; x += 0.25f)
				{
					if (LandscapeMap.At(x, p.z) != west || LandscapeMap.At(x + 0.25f, p.z) != east)
					{
						continue;
					}
					border = x + 0.125f;
					break;
				}

				if (float.IsNaN(border))
				{
					continue;
				}
				int band = Mathf.FloorToInt((p.x - border) / 3);
				bands.TryGetValue(band, out (int West, int East) n);
				bands[band] = biome[i] == (int)west ? (n.West + 1, n.East) : (n.West, n.East + 1);
			}

			string text = string.Join(" ", bands.Select(kv => $"{kv.Key * 3}m:{kv.Value.West}/{kv.Value.East}"));
			float WestShare(int band) => bands.TryGetValue(band, out (int West, int East) n) && n.West + n.East > 0 ? n.West / (float)(n.West + n.East) : float.NaN;
			// Far from the border each side is its own biome; within the scatter both mingle, the share falling across
			// (BorderScatter 9 m: a point more than 9 m from the border is its own side's, but for strays from where the
			// border bends nearer on other rows)
			Assert.Greater(WestShare(-4), 0.95f, $"west of the band, {west}: {text}");
			Assert.Less(WestShare(3), 0.05f, $"east of the band, {east}: {text}");
			foreach (int band in new[] { -2, -1, 0, 1 })
			{
				(int West, int East) n = bands[band];
				Assert.Greater(n.West, 0, $"{west} reaches {band * 3} m: {text}");
				Assert.Greater(n.East, 0, $"{east} reaches {band * 3} m: {text}");
			}

			Assert.Greater(WestShare(-3), WestShare(-1), text);
			Assert.Greater(WestShare(-1), WestShare(1), text);
			Assert.Greater(WestShare(1), WestShare(3), text);
			// A straight border's shares (a disc of 9 m read round each point): 0.6 just west of it, 0.4 just east
			Assert.That(WestShare(-1), Is.InRange(0.45f, 0.85f), text);
			Assert.That(WestShare(0), Is.InRange(0.15f, 0.55f), text);
			// Mingling, not a gap or a pile: every band about as full as the others
			int[] totals = bands.Where(kv => kv.Key >= -3 && kv.Key <= 2).Select(kv => kv.Value.West + kv.Value.East).ToArray();
			Assert.Less(totals.Max(), totals.Min() * 1.8f, $"the same density across: {text}");
		}
	}
}
