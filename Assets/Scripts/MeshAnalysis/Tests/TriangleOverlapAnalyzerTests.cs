using NUnit.Framework;

namespace Heliopause.MeshAnalysis.Tests
{
	/// The analyser on hand-made triangles: each case one pair, or a few, with a known answer
	public class TriangleOverlapAnalyzerTests
	{
		private static readonly Double3 A = new Double3(0, 0, 0), B = new Double3(1, 0, 0), C = new Double3(0, 1, 0);

		private static ZFightingReport Run(TriangleSet set, ZFightingSettings settings = null) =>
			TriangleOverlapAnalyzer.Analyze(set, settings ?? new ZFightingSettings());

		private static Double3 Up(Double3 p, double z) => new Double3(p.X, p.Y, p.Z + z);

		[Test]
		public void DuplicateFoundWhateverTheCornerOrder()
		{
			TriangleSet set = new TriangleSet();
			int s = set.AddSource("Wall", "Wall", false);
			set.Add(s, 0, 0, A, B, C);
			set.Add(s, 0, 1, B, C, A);
			ZFightingReport report = Run(set);
			Assert.AreEqual(1, report.Conflicts.Count);
			Assert.AreEqual(ConflictKind.Duplicate, report.Conflicts[0].Kind);
			Assert.AreEqual(0.5, report.Conflicts[0].Area, 1e-9);
		}

		[Test]
		public void PartialCoplanarOverlapMeasuresItsArea()
		{
			TriangleSet set = new TriangleSet();
			int s = set.AddSource("Floor", "Floor", false);
			set.Add(s, 0, 0, A, B, C);
			Double3 shift = new Double3(0.5, 0, 0);
			set.Add(s, 0, 1, A + shift, B + shift, C + shift);
			ZFightingReport report = Run(set);
			Assert.AreEqual(1, report.Conflicts.Count);
			Assert.AreEqual(ConflictKind.CoplanarOverlap, report.Conflicts[0].Kind);
			Assert.AreEqual(ConflictEvidence.ConfirmedOverlap, report.Conflicts[0].Evidence);
			// The overlap is the triangle (0.5,0) (1,0) (0.5,0.5): an eighth of a square metre
			Assert.AreEqual(0.125, report.Conflicts[0].Area, 1e-9);
		}

		[Test]
		public void AdjacentTrianglesSharingAnEdgeAreIgnored()
		{
			TriangleSet set = new TriangleSet();
			int s = set.AddSource("Quad", "Quad", false);
			set.Add(s, 0, 0, A, B, C);
			set.Add(s, 0, 1, B, new Double3(1, 1, 0), C);
			Assert.AreEqual(0, Run(set).Conflicts.Count);
		}

		[Test]
		public void AdjacentTrianglesSharingACornerAreIgnored()
		{
			TriangleSet set = new TriangleSet();
			int s = set.AddSource("Fan", "Fan", false);
			set.Add(s, 0, 0, A, B, C);
			set.Add(s, 0, 1, A, new Double3(-1, 0, 0), new Double3(0, -1, 0));
			Assert.AreEqual(0, Run(set).Conflicts.Count);
		}

		[Test]
		public void SeparatedTrianglesAreIgnored()
		{
			TriangleSet set = new TriangleSet();
			int s = set.AddSource("Shelves", "Shelves", false);
			set.Add(s, 0, 0, A, B, C);
			set.Add(s, 0, 1, Up(A, 1), Up(B, 1), Up(C, 1));
			Assert.AreEqual(0, Run(set).Conflicts.Count);
		}

		[Test]
		public void NearlyCoplanarWithinTheToleranceIsAPotentialArtifact()
		{
			TriangleSet set = new TriangleSet();
			int s = set.AddSource("Decal", "Decal", false);
			set.Add(s, 0, 0, A, B, C);
			set.Add(s, 0, 1, Up(A, 0.002), Up(B, 0.002), Up(C, 0.002));
			ZFightingReport report = Run(set, new ZFightingSettings { DistanceTolerance = 0.01 });
			Assert.AreEqual(1, report.Conflicts.Count);
			Assert.AreEqual(ConflictKind.NearlyCoplanar, report.Conflicts[0].Kind);
			Assert.AreEqual(ConflictEvidence.PotentialArtifact, report.Conflicts[0].Evidence);
			Assert.AreEqual(0.002, report.Conflicts[0].Separation, 1e-9);
		}

		[Test]
		public void NearlyCoplanarBeyondTheToleranceIsIgnored()
		{
			TriangleSet set = new TriangleSet();
			int s = set.AddSource("Decal", "Decal", false);
			set.Add(s, 0, 0, A, B, C);
			set.Add(s, 0, 1, Up(A, 0.002), Up(B, 0.002), Up(C, 0.002));
			Assert.AreEqual(0, Run(set, new ZFightingSettings { DistanceTolerance = 0.001 }).Conflicts.Count);
		}

		[Test]
		public void CrossMeshOverlapFoundOnlyWhenCrossMeshIsOn()
		{
			TriangleSet set = new TriangleSet();
			set.Add(set.AddSource("Road", "Road", false), 0, 0, A, B, C);
			set.Add(set.AddSource("Verge", "Verge", false), 0, 0, A, B, C);
			Assert.AreEqual(1, Run(set).Conflicts.Count);
			Assert.AreEqual(0, Run(set, new ZFightingSettings { CrossMesh = false }).Conflicts.Count);
		}

		[Test]
		public void OppositeFacingOverlapIsBackToBack()
		{
			TriangleSet set = new TriangleSet();
			int s = set.AddSource("Sheet", "Sheet", false);
			set.Add(s, 0, 0, A, B, C);
			Double3 shift = new Double3(0.25, 0, 0);
			set.Add(s, 0, 1, A + shift, C + shift, B + shift);
			ZFightingReport report = Run(set);
			Assert.AreEqual(1, report.Conflicts.Count);
			Assert.AreEqual(ConflictKind.BackToBack, report.Conflicts[0].Kind);
		}

		[Test]
		public void MirroredSourceFacesTheOtherWay()
		{
			TriangleSet set = new TriangleSet();
			set.Add(set.AddSource("Left", "Panel", false), 0, 0, A, B, C);
			Double3 shift = new Double3(0.25, 0, 0);
			// Wound the other way but built mirrored, so the same side shows: an ordinary coplanar overlap
			set.Add(set.AddSource("Right", "Panel", true), 0, 0, A + shift, C + shift, B + shift);
			Assert.AreEqual(ConflictKind.CoplanarOverlap, Run(set).Conflicts[0].Kind);
		}

		[Test]
		public void ShallowCrossingIsARiskAndSteepCrossingIsOrdinary()
		{
			// A triangle tilted 3 degrees about the x axis, through the middle of the first
			double rise = System.Math.Tan(3 * System.Math.PI / 180);
			TriangleSet shallow = new TriangleSet();
			int s = shallow.AddSource("Ground", "Ground", false);
			shallow.Add(s, 0, 0, new Double3(-1, -1, 0), new Double3(2, -1, 0), new Double3(-1, 2, 0));
			shallow.Add(s, 0, 1, new Double3(0, 0, -0.25 * rise), new Double3(1, 0, -0.25 * rise), new Double3(0.5, 0.5, 0.25 * rise));
			ZFightingReport report = Run(shallow, new ZFightingSettings { AngleTolerance = 1, DistanceTolerance = 0.001 });
			Assert.AreEqual(1, report.Conflicts.Count);
			Assert.AreEqual(ConflictKind.ShallowIntersection, report.Conflicts[0].Kind);

			TriangleSet steep = new TriangleSet();
			int t = steep.AddSource("Post", "Post", false);
			steep.Add(t, 0, 0, new Double3(-1, -1, 0), new Double3(2, -1, 0), new Double3(-1, 2, 0));
			steep.Add(t, 0, 1, new Double3(0, 0.2, -1), new Double3(1, 0.2, -1), new Double3(0.5, 0.2, 1));
			Assert.AreEqual(0, Run(steep).Conflicts.Count);
			ZFightingReport ordinary = Run(steep, new ZFightingSettings { OrdinaryIntersections = true });
			Assert.AreEqual(1, ordinary.Conflicts.Count);
			Assert.AreEqual(ConflictKind.Intersection, ordinary.Conflicts[0].Kind);
			Assert.AreEqual(ConflictEvidence.Ordinary, ordinary.Conflicts[0].Evidence);
		}

		[Test]
		public void DegenerateTrianglesAreSkipped()
		{
			TriangleSet set = new TriangleSet();
			int s = set.AddSource("Sliver", "Sliver", false);
			set.Add(s, 0, 0, A, B, new Double3(2, 0, 0));
			set.Add(s, 0, 1, A, B, C);
			ZFightingReport report = Run(set);
			Assert.AreEqual(1, report.Degenerate);
			Assert.AreEqual(0, report.Conflicts.Count);
		}

		[Test]
		public void GridOfTouchingTrianglesHasNoConflictsAndFindsOneAddedDuplicate()
		{
			TriangleSet set = new TriangleSet();
			int s = set.AddSource("Grid", "Grid", false);
			int triangle = 0;
			for (int x = 0; x < 40; x++)
			{
				for (int y = 0; y < 40; y++)
				{
					Double3 p = new Double3(x, y, 0), px = new Double3(x + 1, y, 0), py = new Double3(x, y + 1, 0), pxy = new Double3(x + 1, y + 1, 0);
					set.Add(s, 0, triangle++, p, px, py);
					set.Add(s, 0, triangle++, px, pxy, py);
				}
			}

			Assert.AreEqual(0, Run(set).Conflicts.Count);
			set.Add(s, 1, 0, new Double3(10, 10, 0), new Double3(11, 10, 0), new Double3(10, 11, 0));
			ZFightingReport report = Run(set);
			Assert.AreEqual(1, report.Conflicts.Count);
			Assert.AreEqual(ConflictKind.Duplicate, report.Conflicts[0].Kind);
			Assert.Less(report.CandidatePairs, 40 * 40 * 2 * 20, "the spatial index should keep comparisons local");
		}

		[Test]
		public void ExportsNameEveryPair()
		{
			TriangleSet set = new TriangleSet();
			set.Add(set.AddSource("Road, north", "Road", false), 2, 7, A, B, C);
			set.Add(set.AddSource("Verge", "Verge \"A\"", false), 0, 3, A, B, C);
			ZFightingReport report = Run(set);
			string csv = ZFightingReportExporter.ToCsv(report, set);
			StringAssert.Contains("\"Road, north\",Road,2,7,Verge,\"Verge \"\"A\"\"\",0,3", csv);
			string json = ZFightingReportExporter.ToJson(report, set);
			StringAssert.Contains("\"mesh\": \"Verge \\\"A\\\"\"", json);
		}
	}
}
