using System.Collections.Generic;
using System.IO;
using GeometryNodes.Editor;
using HumbleAbode;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace FairWeather.Generation
{
	/// What the two grounds the generator builds into have to keep true (see FairWeather.GroundSpace): the ring's
	/// chart, a planet patch's chart, and the one thing Majeric asked be preserved through the unification - the
	/// canal down the middle of the ring and the monorail that runs with it (2026-10-22: "The only thing I care about
	/// preserving on fair weather is the river down the middle with the train").
	/// These stand in place of the old rule that a refactor had to regenerate byte for byte. Run them with
	/// tools/geonodes-tests.sh "Chart|Canal|Monorail|Patch|Plots" (they are added to that runner's suites).
	public class GroundSpaceTests
	{
		[InitializeOnLoadMethod]
		private static void AddToRunAll() => GeometryNodesTests.AddSuite(typeof(GroundSpaceTests));

		// ---- the ring's chart

		[Test]
		public void RingChartRoundTripsAPoint()
		{
			GroundSpace ring = GroundSpace.Ring;
			foreach ((float s, float a, float h) in new[] { (0f, 0f, 0f), (1234f, -175f, 12f), (9000f, 90f, -0.5f) })
			{
				Vector3 back = ring.FromLocal(ring.ToLocal(s, a, h));
				Assert.AreEqual(s, back.x, 0.01f, "s");
				Assert.AreEqual(a, back.y, 0.01f, "a");
				Assert.AreEqual(h, back.z, 0.01f, "h");
			}
		}

		[Test]
		public void RingChartFrameIsRightHandedEverywhere()
		{
			GroundSpace ring = GroundSpace.Ring;
			for (float s = 0; s < ring.Length; s += 613)
			{
				Vector3 up = ring.Up(s, 40);
				Vector3 along = ring.Along(s, 40);
				Vector3 across = ring.Across(s, 40);
				Assert.AreEqual(0, Vector3.Dot(up, along), 1e-4f, "up and along are square");
				Assert.That((across - Vector3.Cross(up, along)).magnitude, Is.LessThan(1e-4f), "across is up x along");
			}
		}

		[Test]
		public void RingChartWrapsRoundAndAPatchDoesNot()
		{
			Assert.IsTrue(GroundSpace.Ring.IsClosed, "the ring wraps");
			Assert.AreEqual(0, GroundSpace.Ring.Delta(0, GroundSpace.Ring.Length), 0.01f, "all the way round is nowhere");
			PlanetPatch patch = TestPatch();
			Assert.IsFalse(patch.IsClosed, "a patch stops at its ends");
			Assert.AreEqual(patch.Length, patch.Delta(0, patch.Length), 0.01f, "across a patch is its length");
		}

		// ---- a planet patch's chart

		/// A patch 600 m by 400 m on a planet the size of Humble Abode, its centre on the equator
		private static PlanetPatch TestPatch()
		{
			const float radius = 6000;
			PatchFrame frame = new PatchFrame(Vector3.forward, Vector3.right, radius);
			return PlanetPatch.Over(frame, new Rect(-300, -200, 600, 400), radius, radius - 5);
		}

		[Test]
		public void PlanetPatchChartRoundTripsAPoint()
		{
			PlanetPatch patch = TestPatch();
			foreach ((float s, float a, float h) in new[] { (300f, 0f, 0f), (10f, -190f, 7f), (590f, 150f, -2f) })
			{
				Vector3 back = patch.FromLocal(patch.ToLocal(s, a, h));
				Assert.AreEqual(s, back.x, 0.05f, "s");
				Assert.AreEqual(a, back.y, 0.05f, "a");
				Assert.AreEqual(h, back.z, 0.05f, "h");
			}
		}

		[Test]
		public void PlanetPatchLeansWithThePlanetWhereTheRingDoesNot()
		{
			PlanetPatch patch = TestPatch();
			float lean = Vector3.Angle(patch.Up(0, 0), patch.Up(patch.Length, 0));
			float expected = patch.Length / patch.Radius * Mathf.Rad2Deg;
			Assert.AreEqual(expected, lean, 0.2f, "up turns by the arc the patch covers");
			Assert.AreEqual(0, Vector3.Angle(GroundSpace.Ring.Up(0, -200), GroundSpace.Ring.Up(0, 200)), 1e-3f,
				"across the ring's floor, up does not turn");
		}

		[Test]
		public void PlanetPatchFrameMatchesTheOneSettlementsBuiltByHand()
		{
			// What SettlementBuild.Frame did before the chart took over: up on the radial, the front projected flat,
			// the third axis their cross product, all turned into the patch's own local space
			PlanetPatch patch = TestPatch();
			PatchFrame frame = patch.Frame;
			Vector3 origin = frame.Centre * frame.Radius;
			Quaternion rotation = Quaternion.LookRotation(frame.North, frame.Centre);
			PlanetPatch local = PlanetPatch.Over(frame, new Rect(-300, -200, 600, 400), frame.Radius,
				frame.Radius - 5, 60, origin, rotation);

			Vector2 at = new Vector2(-120, 65);
			Vector2 front = new Vector2(0.6f, -0.8f);
			float level = frame.Radius + 18;

			Quaternion toLocal = Quaternion.Inverse(rotation);
			Vector3 up = frame.Direction(at.x, at.y);
			Vector3 forward = Vector3.ProjectOnPlane(frame.East * front.x + frame.North * front.y, up).normalized;
			Vector3 wasZ = toLocal * up;
			Vector3 wasY = toLocal * forward;
			Vector3 wasX = Vector3.Cross(wasY, wasZ);
			Vector3 wasOrigin = toLocal * (up * level - origin);

			Vector2 chart = local.Chart(at);
			float yaw = PlanetPatch.Yaw(front) * Mathf.Deg2Rad;
			Vector3 isUp = local.Up(chart.x, chart.y);
			Vector3 isAlong = local.Along(chart.x, chart.y);
			Vector3 isAcross = local.Across(chart.x, chart.y);
			Vector3 isX = isAlong * Mathf.Cos(yaw) + isAcross * Mathf.Sin(yaw);
			Vector3 isY = isAlong * -Mathf.Sin(yaw) + isAcross * Mathf.Cos(yaw);
			Vector3 isOrigin = local.ToLocal(chart.x, chart.y, level - local.DatumRadius);

			Assert.That((isX - wasX).magnitude, Is.LessThan(1e-3f), "x");
			Assert.That((isY - wasY).magnitude, Is.LessThan(1e-3f), "y (the front)");
			Assert.That((isUp - wasZ).magnitude, Is.LessThan(1e-3f), "z (up)");
			Assert.That((isOrigin - wasOrigin).magnitude, Is.LessThan(0.01f), "the origin on the graded ground");
		}

		// ---- what must survive on Fair Weather

		[Test]
		public void TheMonorailStillRunsRoundTheRingOverTheCanal()
		{
			Networks networks = Load();
			List<Networks.Route> monorails = networks.routes.FindAll(r => r.kind == Networks.Kind.Monorail);
			Assert.AreEqual(1, monorails.Count, "one monorail");
			Networks.Route line = monorails[0];
			Assert.IsTrue(line.loop, "it closes round the ring");
			Assert.AreEqual(GroundSpace.Ring.Length, NetworkNode.Length(GroundSpace.Ring, line),
				GroundSpace.Ring.Length * 0.02f, "it goes all the way round");
			foreach (Vector3 point in line.points)
			{
				Assert.That(Mathf.Abs(point.y), Is.LessThanOrEqualTo(GroundSpace.Ring.CanalHalfWidth),
					"it stays over the canal");
			}
		}

		[Test]
		public void TheCanalIsStillCutDownTheMiddleAndFullOfWater()
		{
			GroundSpace ring = GroundSpace.Ring;
			Assert.That(ring.CanalHalfWidth, Is.GreaterThan(10), "the ring has a canal");
			RingGrid height = RingGrid.Load(ring, GenStore.Root + "/height.bytes");
			Assert.IsNotNull(height, "the height grid is generated");
			int dry = 0;
			for (float s = 0; s < ring.Length; s += 37)
			{
				if (height.Sample(s, 0) >= ring.WaterLevel)
				{
					dry++;
				}
			}

			Assert.AreEqual(0, dry, "the canal bed is under the water line the whole way round");
		}

		[Test]
		public void FairWeatherPlotsDoNotOverlap()
		{
			GroundSpace ring = GroundSpace.Ring;
			Parcels parcels = Parcels.FromJson(File.ReadAllText(GenStore.Root + "/parcels.json"));
			Assert.IsNotNull(parcels, "the plots are generated");
			parcels.parcels.Sort((x, y) => x.s.CompareTo(y.s));
			List<string> clashes = new List<string>();
			for (int i = 0; i < parcels.parcels.Count && clashes.Count < 5; i++)
			{
				Parcels.Parcel a = parcels.parcels[i];
				for (int j = i + 1; j < parcels.parcels.Count; j++)
				{
					Parcels.Parcel b = parcels.parcels[j];
					if (ring.Delta(a.s, b.s) > 90)
					{
						break;
					}
					// Each plot's own corners, tested against the other: enough to catch a real overlap
					if (Corner(ring, a, b) || Corner(ring, b, a))
					{
						clashes.Add($"{a.name} and {b.name}");
						break;
					}
				}
			}

			Assert.IsEmpty(clashes, "plots overlapping: " + string.Join(", ", clashes));
		}

		/// Whether any of one plot's corners lies inside another (a margin in, so plots that just touch are fine)
		private static bool Corner(GroundSpace space, Parcels.Parcel a, Parcels.Parcel b)
		{
			foreach ((float x, float y) in new[] { (-1f, -1f), (1f, -1f), (1f, 1f), (-1f, 1f) })
			{
				Vector2 at = a.Point(space, x * (a.halfLength - 0.3f), y * (a.halfDepth - 0.3f));
				if (b.Contains(space, at.x, at.y, -0.3f))
				{
					return true;
				}
			}

			return false;
		}

		private static Networks Load()
		{
			Networks networks = NetworkNode.Load();
			Assert.IsNotNull(networks, "the networks are generated (Fair Weather > Networks.Routes)");
			return networks;
		}
	}
}
