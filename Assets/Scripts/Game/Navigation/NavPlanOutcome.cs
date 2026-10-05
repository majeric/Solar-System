using System;
using UnityEngine;

/// Where a predicted flight ends up after its last burn, for the planner's readout and the tests: an impact, an orbit
/// round the body it started round, a capture by another (a moon, say), or an escape. The orbit's lowest and highest
/// points are the two-body (Kepler) ones round the body it ends round, from the first point under that body after
/// the last burn
public struct NavPlanOutcome
{
	public enum Kind { None, Impact, Orbit, Captured, Escapes, FliesPast }

	public Kind What;
	/// The body it ends round, hits or escapes (an index into the trajectory's Bodies; -1 none)
	public int Body;
	/// The body it was round at the first burn (or the start)
	public int From;
	/// The first body met after the last burn that it wasn't round (a moon, a neighbouring planet; -1 none), the
	/// closest it comes (height above the surface, m) and when (seconds from the prediction's start)
	public int Encounter;
	public double EncounterHeight, EncounterTime;
	/// Heights above the body's surface (m): periapsis, and apoapsis (infinite on an open path)
	public double Periapsis, Apoapsis;
	/// Seconds from the prediction's start: of the impact, or of the point the orbit was read at
	public double Time;
	/// The point the orbit was read at (-1 none)
	public int Point;

	public bool Closed => What is Kind.Orbit or Kind.Captured;

	/// Works it out from a prediction
	public static NavPlanOutcome Of(Trajectory t)
	{
		NavPlanOutcome o = new NavPlanOutcome { What = Kind.None, Body = -1, From = -1, Point = -1, Encounter = -1, Periapsis = double.NaN, Apoapsis = double.NaN };
		if (t == null || t.Points.Count < 2 || t.Bodies == null || t.BodyPositions.Count < t.Points.Count * t.Bodies.Length)
		{
			return o;
		}
		int last = t.Points.Count - 1;
		int afterBurn = t.BurnIndices.Count > 0 ? t.BurnIndices[t.BurnIndices.Count - 1] : 0;
		o.From = t.Points[t.BurnIndices.Count > 0 ? t.BurnIndices[0] : 0].Dominant;
		FindEncounter(t, afterBurn, ref o);
		if (t.ImpactIndex >= 0 && t.ImpactBody >= 0)
		{
			o.What = Kind.Impact;
			o.Body = t.ImpactBody;
			o.Time = t.Points[Math.Min(t.ImpactIndex, last)].Time;
			return o;
		}

		// The final stretch under one body, from the last burn on
		int end = t.Points[last].Dominant;
		int first = last;
		while (first > afterBurn && t.Points[first - 1].Dominant == end)
		{
			first--;
		}
		o.Body = end;
		o.Point = first;
		o.Time = t.Points[first].Time;
		RelativeState(t, first, end, out Vector3d r, out Vector3d v);
		bool closed = TrajectoryPredictor.Apsides(r, v, t.Mu[end], out double peri, out double apo);
		float radius = t.Bodies[end] ? t.Bodies[end].radius : 0;
		o.Periapsis = peri - radius;
		o.Apoapsis = apo - radius;
		// The prediction's own, where it found them: a moon pulls an orbit off its two-body shape (Constant Companion
		// lifts a high apoapsis round Humble Abode by hundreds of metres), and these are the ones the display marks
		if (t.PeriapsisIndex >= first && t.Points[t.PeriapsisIndex].Dominant == end)
		{
			o.Periapsis = Height(t, t.PeriapsisIndex, end);
		}
		if (closed && t.ApoapsisIndex >= first && t.Points[t.ApoapsisIndex].Dominant == end)
		{
			o.Apoapsis = Height(t, t.ApoapsisIndex, end);
		}
		// Closed, and inside the body's sphere of influence all the way round
		closed &= apo < t.SphereOfInfluence[end];
		if (end == o.From)
		{
			o.What = closed ? Kind.Orbit : Kind.Escapes;
		}
		else if (t.Primary[o.From] == end)
		{
			o.What = Kind.Escapes;
		}
		else
		{
			o.What = closed ? Kind.Captured : Kind.FliesPast;
		}
		if (o.What == Kind.Escapes && end != o.From)
		{
			o.Body = o.From;
		}
		return o;
	}

	/// The first stretch after the last burn under a body the burn wasn't round (nor one that body orbits), and the
	/// closest point to it there
	private static void FindEncounter(Trajectory t, int from, ref NavPlanOutcome o)
	{
		int around = t.Points[from].Dominant;
		for (int i = from; i < t.Points.Count; i++)
		{
			int body = t.Points[i].Dominant;
			if (body == around || Orbits(t, around, body))
			{
				continue;
			}
			o.Encounter = body;
			o.EncounterHeight = double.MaxValue;
			for (int j = i; j < t.Points.Count && t.Points[j].Dominant == body; j++)
			{
				double h = Height(t, j, body);
				if (h >= o.EncounterHeight)
				{
					continue;
				}
				o.EncounterHeight = h;
				o.EncounterTime = t.Points[j].Time;
			}

			return;
		}
	}

	/// Whether body a orbits b, directly or through others (a moon orbits its planet's star too)
	public static bool Orbits(Trajectory t, int a, int b)
	{
		for (int p = t.Primary[a]; p >= 0; p = t.Primary[p])
		{
			if (p == b)
			{
				return true;
			}
		}

		return false;
	}

	/// The encounter in words: "Passes Cyclops 9.0 km up in 3 h 05 min" ("" for none)
	public string DescribeEncounter(Trajectory t)
	{
		if (Encounter < 0 || !t.Bodies[Encounter])
		{
			return "";
		}
		return $"Passes {t.Bodies[Encounter].bodyName} {Hud.FormatDistance((float)EncounterHeight)} up in {NavHologram.FormatTime(EncounterTime)}";
	}

	/// Height above a body's surface radius at a point (m)
	public static double Height(Trajectory t, int point, int body) =>
		Math.Sqrt((t.Points[point].Position - t.BodyAt(point, body)).SqrMagnitude) - (t.Bodies[body] ? t.Bodies[body].radius : 0);

	/// The ship's position and velocity relative to a body at a point (the body's velocity told by its positions
	/// either side)
	public static void RelativeState(Trajectory t, int point, int body, out Vector3d position, out Vector3d velocity)
	{
		TrajectoryPoint p = t.Points[point];
		position = p.Position - t.BodyAt(point, body);
		velocity = p.Velocity - BodyVelocity(t, point, body);
	}

	public static Vector3d BodyVelocity(Trajectory t, int point, int body)
	{
		int n = t.Points.Count;
		int a = point;
		int b = point;
		// Neighbours a moment apart (a burn's two points share one)
		while (a > 0 && t.Points[point].Time - t.Points[a].Time < 1e-6)
		{
			a--;
		}
		while (b < n - 1 && t.Points[b].Time - t.Points[point].Time < 1e-6)
		{
			b++;
		}
		double dt = t.Points[b].Time - t.Points[a].Time;
		return dt > 0 ? (t.BodyAt(b, body) - t.BodyAt(a, body)) / dt : new Vector3d();
	}

	/// The burn at a point of the prediction that makes the orbit there circular round that point's body, in the
	/// plane it's flying in: circular speed square to the body (at a periapsis or apoapsis, prograde or retrograde
	/// alone; elsewhere it cancels the climb or fall too)
	public static Vector3 CircularisingBurn(Trajectory t, int point)
	{
		int body = t.Points[point].Dominant;
		RelativeState(t, point, body, out Vector3d r, out Vector3d v);
		double distance = Math.Sqrt(r.SqrMagnitude);
		Vector3d h = TrajectoryPredictor.Cross(r, v);
		double hLength = Math.Sqrt(h.SqrMagnitude);
		if (hLength < 1e-9 || distance < 1e-9)
		{
			return Vector3.zero;
		}
		Vector3d along = TrajectoryPredictor.Cross(h / hLength, r / distance);
		Vector3d wanted = along * Math.Sqrt(t.Mu[body] / distance);
		return TrajectoryPredictor.BurnComponents(r, v, wanted - v);
	}

	/// In words, for the planner: "Captured by Constant Companion", "IMPACT Humble Abode in 4:12"
	public string Describe(Trajectory t)
	{
		string Name(int i) => i >= 0 && i < t.Bodies.Length && t.Bodies[i] ? t.Bodies[i].bodyName : "?";
		return What switch
		{
			Kind.Impact => $"IMPACT  {Name(Body)} in {NavHologram.FormatTime(Time)}",
			Kind.Orbit => $"Orbit round {Name(Body)}",
			Kind.Captured => $"Captured by {Name(Body)}",
			Kind.Escapes => $"Escapes {Name(Body)}",
			Kind.FliesPast => $"Flies past {Name(Body)}",
			_ => "",
		};
	}
}
