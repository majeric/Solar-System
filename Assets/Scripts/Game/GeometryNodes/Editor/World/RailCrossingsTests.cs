using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using GeometryNodes;

namespace Heliopause.GeometryNodes.Editor
{
	/// The crossings are built to the way they carry: a level crossing's panels exactly its width with nothing standing
	/// proud of them, a bridge's deck its way and verges with the parapets outside those
	public partial class HeliopauseNodesTests
	{
		[Test]
		public void LevelCrossingIsItsWaysWidthAndFlush()
		{
			GraphResult r = RailRun("Rail Level Crossing", RailStraight(8), new Dictionary<string, object> { ["Width"] = 5f });
			List<Vector3> vertices = RailVertices(r);
			Assert.AreEqual(2.5f, vertices.Max(v => Mathf.Abs(v.x)), 0.01f, "the panels are wider or narrower than the way");
			Assert.Less(vertices.Max(v => v.y), 0.32f, "something stands proud of the panels");
		}

		[Test]
		public void LaneBridgeCarriesItsWayAndVergesBetweenItsParapets()
		{
			GraphResult r = RailRun("Lane Bridge", RailStraight(20), new Dictionary<string, object> { ["Width"] = 3f, ["Verge"] = 1f });
			List<Vector3> vertices = RailVertices(r);
			Assert.AreEqual(2.75f, vertices.Max(v => Mathf.Abs(v.x)), 0.01f, "the parapets' outer faces");
			Assert.IsTrue(vertices.Exists(v => Mathf.Abs(Mathf.Abs(v.x) - 2.5f) < 0.01f), "the parapets' inner faces stand at the verges' edge");
			Assert.IsTrue(vertices.Exists(v => Mathf.Abs(Mathf.Abs(v.x) - 1.5f) < 0.01f), "the planted strips start at the way's edge");
		}
	}
}
