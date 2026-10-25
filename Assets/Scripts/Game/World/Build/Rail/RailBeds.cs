using System.Collections.Generic;
using System.Diagnostics;
using HumbleAbode;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace World
{
	/// The railway's beds as the planet's permanent ground edits, planned from the world plan's rails and installed on
	/// Humble Abode's shape before the planet makes its meshes (Majeric, 2026-10-24: "ultimately we need to ensure that
	/// the train doesn't intersect other geometry"). So the coarse ground and its collider carry every cutting too, not
	/// only the fine ground near the camera. Open track gets a bed with cuttings and embankments; a viaduct and a glass
	/// tube get cuttings only, so a hill or the sea bed over them is cut away and nothing is heaped under them. A bore
	/// gets a cover: the hill kept at least a little over its crown, never cut, and the cuttings either side stop square
	/// at its portals in fine ground, so the hill stands over the bore from the portal's face on (the cutting's rounded
	/// end used to run on into the hill and the ground showed inside the bore's first 15 m).
	public static class RailBeds
	{
		private const string PlanResource = "World/HumbleAbodePlan";
		/// Samples per edit (5 m apart), so each edit's flat map stays well within a kilometre
		private const int Piece = 48;
		/// The bed under the top of the ballast (m): track, a viaduct's deck, and a glass tube's invert
		private const float Ballast = 0.3f, Deck = 2f, Invert = 2.6f;
		/// The hill over a bore at least this far over the top of the ballast (m): the lining's crown and a metre, its
		/// half width (the lining's and a metre) and how steeply it falls away either side
		private const float CoverTop = RailClearance.BoreCrown + 1f, CoverHalf = 4.3f, CoverSlope = 0.35f, CoverReach = 40f;
		/// The flat bed's half width (m) on open track and under a tube, the cuttings' side slope (rise over run) and how
		/// far past the bed they may reach (m)
		private const float TrackHalf = 4.2f, TubeHalf = 4.4f, SideSlope = 0.45f, Reach = 40f;

		/// The beds installed, and what was installed
		public static GroundEdits Edits { get; private set; }
		public static string Report { get; private set; } = "Not installed";

		/// The plan's rails alone, parsed without the rest of it
		[System.Serializable]
		private class RailsOnly
		{
			public PlanRail[] rails;
		}

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
		private static void Install()
		{
			if (!RailNetwork.Enabled)
			{
				return;
			}

			foreach (CelestialBody body in Object.FindObjectsByType<CelestialBody>(FindObjectsSortMode.None))
			{
				if (body.bodyName != "Humble Abode" || !body.GetComponent<PlanetRotation>())
				{
					continue;
				}

				CelestialBodyGenerator generator = body.GetComponentInChildren<CelestialBodyGenerator>();
				if (!generator || !generator.body || !generator.body.shape)
				{
					continue;
				}

				Stopwatch timer = Stopwatch.StartNew();
				TextAsset text = Resources.Load<TextAsset>(PlanResource);
				if (!text)
				{
					return;
				}

				RailsOnly plan = JsonUtility.FromJson<RailsOnly>(text.text);
				Resources.UnloadAsset(text);
				long parseMs = timer.ElapsedMilliseconds;
				Edits = Build(plan.rails ?? new PlanRail[0], body.radius, out float metres);
				GroundEdits.InstallPermanent(generator.body.shape, body.radius, Edits);
				Report = $"Rail beds: {Edits.edits.Count} permanent edits over {metres / 1000:F1} km, read in {parseMs} ms, planned in {timer.ElapsedMilliseconds - parseMs} ms";
				Debug.Log(Report);
				return;
			}
		}

		/// Every rail's beds: its open, viaduct and tube runs in pieces (tunnels are left to the hill over them)
		public static GroundEdits Build(PlanRail[] rails, float radius, out float metres)
		{
			GroundEdits set = new GroundEdits();
			metres = 0;
			foreach (PlanRail rail in rails)
			{
				RailLine line = RailLine.Sampled(rail, radius);
				if (line == null)
				{
					continue;
				}

				List<(char Kind, int From, int To)> runs = line.Runs();
				for (int r = 0; r < runs.Count; r++)
				{
					(char kind, int from, int to) = runs[r];
					// Square at a portal: the run before or after is a bore (and this one isn't)
					bool boreBefore = r > 0 && runs[r - 1].Kind == 'T', boreAfter = r + 1 < runs.Count && runs[r + 1].Kind == 'T';
					int pieces = Mathf.Max(1, Mathf.CeilToInt((to - from) / (float)Piece));
					for (int p = 0; p < pieces; p++)
					{
						int a = from + (to - from) * p / pieces, b = from + (to - from) * (p + 1) / pieces;
						if (b <= a)
						{
							continue;
						}

						GroundEdit edit = Bed(line, kind, a, b, radius);
						if (kind != 'T')
						{
							edit.squareStart = p == 0 && boreBefore;
							edit.squareEnd = p == pieces - 1 && boreAfter;
							metres += (b - a) * RailLine.Spacing;
						}
						else
						{
							// A cover's square ends are the bore's own (its portals), where its cutting meets the face
							edit.squareStart = p == 0;
							edit.squareEnd = p == pieces - 1;
						}

						set.edits.Add(edit);
					}
				}
			}

			return set;
		}

		/// One piece's bed (a bore's cover) in its own flat map about its middle
		private static GroundEdit Bed(RailLine line, char kind, int a, int b, float radius)
		{
			Vector3 centre = line.Up[(a + b) / 2];
			Vector3 east = Vector3.Cross(centre, line.Tangent((a + b) / 2, radius)).normalized;
			PatchFrame frame = new PatchFrame(centre, east, radius);
			float level = kind == 'T' ? CoverTop : kind == 'U' ? -Invert : kind == 'B' ? -Deck : -Ballast;
			float half = kind == 'T' ? CoverHalf : kind == 'U' ? TubeHalf : TrackHalf;
			List<Vector4> points = new List<Vector4>();
			for (int i = a; i <= b; i++)
			{
				Vector2 map = frame.ToMap(line.Up[i]);
				points.Add(new Vector4(map.x, map.y, line.Level[i] + level, half));
			}

			if (kind == 'T')
			{
				return GroundEdits.Cover($"{line.Name} Bore Cover {a * RailLine.Spacing:F0} m", centre, east, points, CoverSlope, CoverReach);
			}

			string what = kind == 'U' ? "Tube" : kind == 'B' ? "Viaduct" : "Track";
			return GroundEdits.Bed($"{line.Name} {what} Bed {a * RailLine.Spacing:F0} m", centre, east, points, SideSlope, Reach, kind != 'S');
		}
	}
}
