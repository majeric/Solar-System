using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using GeometryNodes;

namespace Heliopause.GeometryNodes.Editor
{
	/// The Dryfield, Thwaite and Wintermarch forms: each builds, fills no more than the block it is given, stands on
	/// the ground and stays within a triangle budget. Fit is checked on the geometry's bounds, which include the
	/// roof's eaves and every porch and stair.
	public partial class HeliopauseNodesTests
	{
		private static Dictionary<string, GeometryGraph> _formsA;

		private static GeometryGraph FormA(string name)
		{
			_formsA ??= ProvinceFormsA.CreateAll(save: false);
			return _formsA[name];
		}

		private static GraphResult BuildForm(string form, ProvinceFormsA.Block block, int seed, Dictionary<string, object> extra = null)
		{
			Dictionary<string, object> parameters = ProvinceFormsA.Parameters(form, block, seed);
			if (extra != null)
			{
				foreach (KeyValuePair<string, object> e in extra)
				{
					parameters[e.Key] = e.Value;
				}
			}

			GraphResult r = FormA(form).Evaluate(parameters);
			Assert.IsTrue(r.Ok, form + ": " + string.Join("; ", r.Errors));
			return r;
		}

		private static int TrianglesOf(GraphResult r) => r.Geometry.Mesh.FaceSize.Sum(n => n - 2);

		[Test]
		public void ProvinceFormsBuildAndFitTheirBlocks()
		{
			foreach ((string province, string form, ProvinceFormsA.Block[] blocks) in ProvinceFormsA.Forms)
			{
				foreach (ProvinceFormsA.Block block in blocks)
				{
					foreach (int seed in new[] { 1, 2, 7 })
					{
						GraphResult r = BuildForm(form, block, seed);
						Bounds box = r.Geometry.Bounds();
						string what = $"{province} {form} {block.Size} seed {seed}";
						float footprintX = form == "Wind Catcher" ? block.Width : block.Width;
						float footprintZ = form == "Wind Catcher" ? block.Width : block.Depth;
						Assert.LessOrEqual(box.size.x, footprintX + 0.02f, what + ": wider than its block");
						Assert.LessOrEqual(box.size.z, footprintZ + 0.02f, what + ": deeper than its block");
						Assert.GreaterOrEqual(box.min.y, -0.02f, what + ": below the ground");
						Assert.Greater(box.size.x, footprintX * (form == "Glasshouse" ? 0.6f : 0.8f), what + ": leaves much of the block's width unused");
						Assert.Greater(box.size.z, footprintZ * 0.7f, what + ": leaves much of the block's depth unused");
					}
				}
			}
		}

		[Test]
		public void ProvinceFormsStayWithinTheirTriangleBudget()
		{
			foreach ((string province, string form, ProvinceFormsA.Block[] blocks) in ProvinceFormsA.Forms)
			{
				foreach (ProvinceFormsA.Block block in blocks)
				{
					int triangles = TrianglesOf(BuildForm(form, block, 1));
					Assert.Less(triangles, form == "Wind Catcher" ? 600 : 4500, $"{province} {form} {block.Size}: {triangles} triangles");
				}
			}
		}

		[Test]
		public void TheCourtyardHouseTakesItsWindCatcherOffWhenAsked()
		{
			ProvinceFormsA.Block block = new ProvinceFormsA.Block("medium", 16, 14, 2);
			Bounds with = BuildForm("Courtyard House", block, 1, new Dictionary<string, object> { ["Wind Catcher"] = true }).Geometry.Bounds();
			Bounds without = BuildForm("Courtyard House", block, 1, new Dictionary<string, object> { ["Wind Catcher"] = false }).Geometry.Bounds();
			Assert.Greater(with.max.y, without.max.y + 1.5f, "the wind catcher stands above the roof");
			Assert.LessOrEqual(with.size.x, 16.02f, "and sits inside the block");
			Assert.LessOrEqual(with.size.z, 14.02f);
		}

		[Test]
		public void TheGlasshouseHasARealLampUnderEachDome()
		{
			GraphResult r = BuildForm("Glasshouse", new ProvinceFormsA.Block("large", 30, 14, 2), 1);
			int domes = GlasshouseNode.Layout(30, 14).Count;
			Assert.AreEqual(domes, r.Geometry.Lights.Count, "one lamp for each dome");
			Assert.Greater(domes, 1, "a wide block takes a row of domes");
		}

		[Test]
		public void ProvinceFormsDifferWithTheirSeed()
		{
			foreach ((string province, string form, ProvinceFormsA.Block[] blocks) in ProvinceFormsA.Forms)
			{
				ProvinceFormsA.Block block = blocks[1];
				Vector3[] a = BuildForm(form, block, 1).Geometry.Mesh.Positions.ToArray();
				Vector3[] b = BuildForm(form, block, 2).Geometry.Mesh.Positions.ToArray();
				bool same = a.Length == b.Length && a.Zip(b, (p, q) => (p - q).sqrMagnitude < 1e-8f).All(s => s);
				Assert.IsFalse(same, $"{province} {form}: seeds 1 and 2 build the same house");
			}
		}
	}
}
