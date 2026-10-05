using System;
using System.Threading.Tasks;
using UnityEngine;

/// The planner's transfer helper: the burn from the orbit the ship is in that brings it past another body at a chosen
/// distance from its centre, found by trying plans on one copy of the scene against the predictor itself. Two kinds:
/// - to a moon of the body the ship orbits (Humble Abode to Constant Companion): a prograde or retrograde burn,
///   tried over one orbit's moments and round the Hohmann estimate; only passes that would leave the ship going
///   retrograde round the moon count, since prograde orbits that close to a small moon are pulled apart by the planet
///   (in the tests they hit the moon or were thrown out within minutes);
/// - to a planet going round the same star (Humble Abode to Cyclops): an escape burn timed in the parking orbit to set
///   the direction the ship leaves in, from the Hohmann escape speed up to four times it (faster transfers make up
///   for a planet in the wrong place for Hohmann's), with a little normal burn for the planes.
/// The grid is searched in parallel, then a finer search round the best, a step at a time, halving the steps. Any
/// thread: it only solves snapshots. A capture is then this burn and a circularising one at the periapsis round the
/// body (NavPlanOutcome.CircularisingBurn)
public static class NavPlanSearch
{
	public struct Result
	{
		public bool Found;
		public string Why;
		/// Seconds from the snapshot's start, and the burn (radial, normal, prograde)
		public double Time;
		public Vector3 DeltaV;
		/// The closest the planned flight comes to the body's centre (m), and when (seconds from the snapshot's start)
		public double Closest, Arrival;
		/// The horizon the search predicted to (s), and how many plans it tried
		public double Horizon;
		public int Tries;
		public bool Interplanetary;
	}

	/// Searches from the snapshot (any horizon: it's set here to one orbit and the flight out) for a burn no sooner
	/// than soonest seconds that passes the target body at the given distance from its centre
	public static Result Transfer(TrajectoryPredictor.Snapshot snapshot, CelestialBody target, double distance, double soonest)
	{
		Result result = new Result { Why = "" };
		Trajectory coast = TrajectoryPredictor.Solve(snapshot.With(null));
		int body = Array.IndexOf(coast.Bodies, target);
		if (body < 0 || coast.Points.Count == 0)
		{
			result.Why = "no such body";
			return result;
		}

		int parent = coast.Points[0].Dominant;
		int star = coast.Primary[parent];
		bool moon = coast.Primary[body] == parent;
		bool sibling = !moon && star >= 0 && coast.Primary[body] == star;
		if (!moon && !sibling)
		{
			result.Why = $"{target.bodyName} is neither a moon of the body the ship is round nor its neighbour";
			return result;
		}

		// The ship's orbit round its body
		double r1 = Math.Sqrt((coast.Points[0].Position - coast.BodyAt(0, parent)).SqrMagnitude);
		double mu = coast.Mu[parent];
		double period = 2 * Math.PI * Math.Sqrt(r1 * r1 * r1 / mu);
		double estimate, flight;
		int sizes;
		Func<int, double> size;
		if (moon)
		{
			// Hohmann round the planet, from the ship's height to the moon's
			double r2 = Math.Sqrt((coast.BodyAt(0, body) - coast.BodyAt(0, parent)).SqrMagnitude);
			estimate = Math.Sqrt(mu / r1) * (Math.Sqrt(2 * r2 / (r1 + r2)) - 1);
			flight = HalfOrbit((r1 + r2) / 2, mu);
			sizes = 11;
			double e = estimate;
			size = k => e * (0.8 + 0.05 * k);
		}
		else
		{
			// Hohmann round the star, and the burn in the parking orbit that leaves with its speed to spare
			double d1 = Math.Sqrt((coast.BodyAt(0, parent) - coast.BodyAt(0, star)).SqrMagnitude);
			double d2 = Math.Sqrt((coast.BodyAt(0, body) - coast.BodyAt(0, star)).SqrMagnitude);
			double excess = Math.Sqrt(coast.Mu[star] / d1) * Math.Abs(Math.Sqrt(2 * d2 / (d1 + d2)) - 1);
			estimate = Math.Sqrt(excess * excess + 2 * mu / r1) - Math.Sqrt(mu / r1);
			flight = HalfOrbit((d1 + d2) / 2, coast.Mu[star]);
			sizes = 13;
			double e = estimate;
			size = k => e * Math.Pow(1.12, k);
		}

		TrajectoryPredictor.Snapshot scene = snapshot.With(null);
		scene.Seconds = soonest + period + flight * (moon ? 1.5 : 1.15);
		result.Horizon = scene.Seconds;
		result.Interplanetary = sibling;

		double Miss(double time, double prograde, double normal)
		{
			Trajectory t = TrajectoryPredictor.Solve(scene.With(new[] { new Burn { Time = time, DeltaV = new Vector3(0, (float)normal, (float)prograde) } }));
			double closest = Closest(t, body, out int at);
			// Into the body itself, the closest is its surface whatever the aim: the two-body periapsis from the
			// last point says how far inside the aim was, so the search can climb back out
			if (t.ImpactIndex >= 0 && t.ImpactBody == body && at >= 0)
			{
				NavPlanOutcome.RelativeState(t, at, body, out Vector3d r, out Vector3d v);
				TrajectoryPredictor.Apsides(r, v, t.Mu[body], out double periapsis, out _);
				closest = Math.Min(closest, periapsis);
			}

			// Round a moon, a prograde pass counts as on the far side of it (a negative distance), so the search
			// slides across from one to the other instead of stopping at the nearest prograde pass
			if (moon && at >= 0 && !Retrograde(t, at, body))
			{
				closest = -closest;
			}
			double miss = Math.Abs(closest - distance);
			// Hitting anything else is no good, however close
			if (t.ImpactIndex >= 0 && t.ImpactBody != body)
			{
				miss += 1e9;
			}
			return miss;
		}

		// The grid, in parallel
		const int times = 24;
		double[] scores = new double[times * sizes];
		Parallel.For(0, times * sizes, k => scores[k] = Miss(soonest + period * (k / sizes) / times, size(k % sizes), 0));
		int best = 0;
		for (int k = 1; k < scores.Length; k++)
		{
			if (scores[k] < scores[best])
			{
				best = k;
			}
		}

		double[] x = new[] { soonest + period * (best / sizes) / times, size(best % sizes), 0.0 };
		double bestMiss = scores[best];
		result.Tries = scores.Length;

		// Then finer, the moves from the best tried side by side, halving the steps when none is better
		double[] steps = new[] { period / times / 2, Math.Abs(estimate) * (moon ? 0.025 : 0.06), sibling ? Math.Abs(estimate) * 0.03 : 0 };
		double[] smallest = new[] { 0.05, 0.003, 0.003 };
		double[][] moves = new double[6][];
		double[] missed = new double[6];
		while (result.Tries < scores.Length + 400)
		{
			int n = 0;
			for (int c = 0; c < 3; c++)
			{
				if (steps[c] < smallest[c])
				{
					continue;
				}
				foreach (double sign in new[] { 1.0, -1.0 })
				{
					double[] m = (double[])x.Clone();
					m[c] += sign * steps[c];
					if (c == 0 && m[0] < soonest)
					{
						continue;
					}
					moves[n++] = m;
				}
			}

			if (n == 0)
			{
				break;
			}
			int count = n;
			Parallel.For(0, count, i => missed[i] = Miss(moves[i][0], moves[i][1], moves[i][2]));
			result.Tries += count;
			int improved = -1;
			for (int i = 0; i < count; i++)
			{
				if (missed[i] >= bestMiss)
				{
					continue;
				}
				bestMiss = missed[i];
				improved = i;
			}

			if (improved >= 0)
			{
				x = moves[improved];
				continue;
			}

			for (int c = 0; c < 3; c++)
			{
				steps[c] *= 0.5;
			}
		}

		Trajectory final = TrajectoryPredictor.Solve(scene.With(new[] { new Burn { Time = x[0], DeltaV = new Vector3(0, (float)x[2], (float)x[1]) } }));
		result.Closest = Closest(final, body, out int arrival);
		result.Arrival = arrival >= 0 ? final.Points[arrival].Time : scene.Seconds;
		result.Found = bestMiss < Math.Max(200, distance * (moon ? 0.1 : 0.25));
		result.Why = result.Found ? "" : bestMiss >= 1e9 ? "every burn tried hits something" :  $"the nearest a burn from this orbit comes is {bestMiss:F0} m off";
		result.Time = x[0];
		result.DeltaV = new Vector3(0, (float)x[2], (float)x[1]);
		return result;
	}

	private static double HalfOrbit(double semiMajor, double mu) => Math.PI * Math.Sqrt(semiMajor * semiMajor * semiMajor / mu);

	/// The closest the flight comes to a body's centre after its last burn (m), and the point (-1 none)
	public static double Closest(Trajectory t, int body, out int at)
	{
		int from = t.BurnIndices.Count > 0 ? t.BurnIndices[t.BurnIndices.Count - 1] : 0;
		double best = double.MaxValue;
		at = -1;
		for (int i = from; i < t.Points.Count; i++)
		{
			double d = (t.Points[i].Position - t.BodyAt(i, body)).SqrMagnitude;
			if (d >= best)
			{
				continue;
			}
			best = d;
			at = i;
		}

		return Math.Sqrt(best);
	}

	/// Going round the body the other way to the body's own orbit round its primary
	private static bool Retrograde(Trajectory t, int point, int body)
	{
		int primary = t.Primary[body];
		if (primary < 0)
		{
			return true;
		}
		NavPlanOutcome.RelativeState(t, point, body, out Vector3d r, out Vector3d v);
		Vector3d orbit = TrajectoryPredictor.Cross(t.BodyAt(point, body) - t.BodyAt(point, primary), NavPlanOutcome.BodyVelocity(t, point, body) - NavPlanOutcome.BodyVelocity(t, point, primary));
		return TrajectoryPredictor.Dot(TrajectoryPredictor.Cross(r, v), orbit) < 0;
	}

	/// The first periapsis after the last burn round a body that's neither the one the burn was round nor one it
	/// orbits (a moon or a neighbouring planet met on the way): where a capture's second burn goes (-1 none)
	public static int EncounterPeriapsis(Trajectory t)
	{
		if (t == null || t.Points.Count == 0)
		{
			return -1;
		}
		int from = t.BurnIndices.Count > 0 ? t.BurnIndices[t.BurnIndices.Count - 1] : 0;
		int around = t.Points[from].Dominant;
		foreach (int p in t.Periapses)
		{
			int body = t.Points[p].Dominant;
			if (p > from && body != around && !NavPlanOutcome.Orbits(t, around, body))
			{
				return p;
			}
		}

		return -1;
	}
}
