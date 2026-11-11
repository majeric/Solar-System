using System;
using System.Collections.Generic;
using System.Diagnostics;
using UnityEngine;

/// The predictor's maths. The scene is copied once (Capture, main thread), then the flight is worked out from the copy
/// alone (Solve, any thread): first the bodies' own paths over the whole time (an n-body run with a step of seconds,
/// kept for cubic lookups), then the ship through them with a step that shrinks near bodies. Both use fourth-order
/// steps: the game's own 0.01 s steps are far too many to repeat for half an hour ahead several times a second, and
/// with the bigger steps the prediction follows the game's flight to centimetres a minute
public static partial class TrajectoryPredictor
{
	/// The ship's step: this fraction of the time it would take to fall into, or fly past, the nearest body (a low
	/// orbit is then about 200 steps round), within MinStep and MaxStep seconds
	public static double StepFraction = 0.03, MinStep = 0.01, MaxStep = 30;
	/// A point is kept each time the flight has turned this far round its dominant body (degrees), and at least every
	/// MaxPointGap seconds, so the hologram's line is smooth without thousands of points
	public static double PointAngle = 3, MaxPointGap = 20;

	/// Everything a prediction needs, copied from the scene so the maths needs nothing of Unity's
	public sealed class Snapshot
	{
		public CelestialBody[] Bodies;
		public int Count, Sun;
		/// G·M, radius, impact radius (0: can't be hit)
		public double[] Mu, Radius, Surface;
		/// The bodies' state now in NBodySimulation's frame (SimPosition), velocities brought to the same moment
		public Vector3d[] Position, Velocity;
		/// The angular velocity the body's air turns with (rad/s)
		public Vector3d[] Spin;
		/// Air pressure (atm) by distance from the centre, AirFrom + k * AirStep (null: no air)
		public float[][] Air;
		public double[] AirFrom, AirStep;
		public Vector3d ShipPosition, ShipVelocity;
		/// The ship is flying free (not parked, anchored or following), so it moves as physics steps it
		public bool ShipFree;
		public double AirDamping, MaxAirDamping, PhysicsStep;
		public double Seconds, StartTime;
		public Burn[] Burns;

		/// The same scene with other burns (sorted by time), for trying many plans from one copy (any thread: Solve
		/// only reads a snapshot)
		public Snapshot With(Burn[] burns)
		{
			Snapshot s = (Snapshot)MemberwiseClone();
			s.Burns = burns ?? Array.Empty<Burn>();
			return s;
		}
	}

	// Air pressure tables, worked out once per body from Surroundings (they don't change)
	private static readonly Dictionary<CelestialBody, (float[] table, double from, double step)> AirTables = new();

	/// Copies what the prediction needs from the scene (main thread only)
	public static Snapshot Capture(Ship ship, double seconds, IReadOnlyList<Burn> burns)
	{
		CelestialBody[] bodies = NBodySimulation.Bodies;
		int n = bodies.Length;
		Snapshot s = new Snapshot
		{
			Bodies = bodies,
			Count = n,
			Sun = 0,
			Mu = new double[n],
			Radius = new double[n],
			Surface = new double[n],
			Position = new Vector3d[n],
			Velocity = new Vector3d[n],
			Spin = new Vector3d[n],
			Air = new float[n][],
			AirFrom = new double[n],
			AirStep = new double[n],
			PhysicsStep = Time.fixedDeltaTime,
			Seconds = Math.Max(0, seconds),
			StartTime = GameClock.Now,
		};

		int heaviest = 0;
		for (int i = 0; i < n; i++)
		{
			CelestialBody b = bodies[i];
			// As NBodySimulation works it out, so the bodies' paths match its own
			s.Mu[i] = Gravity.Mu((double)b.Mass);
			s.Radius[i] = b.radius;
			s.Position[i] = b.SimPosition;
			s.Velocity[i] = b.SimVelocity;
			if (s.Mu[i] > s.Mu[heaviest])
			{
				heaviest = i;
			}
			if (b.bodyType == CelestialBody.BodyType.Sun)
			{
				s.Sun = i;
			}
			// A spinning habitat has no solid sphere to hit; a planet with a sea is hit at the sea
			SpinHabitat habitat = b.GetComponent<SpinHabitat>();
			CelestialBodyGenerator generator = b.GetComponentInChildren<CelestialBodyGenerator>();
			float ocean = generator ? generator.GetOceanRadius() : 0;
			s.Surface[i] = habitat || b.bodyType == CelestialBody.BodyType.Station ? 0 : ocean > 0 ? ocean : b.radius;
			IRotatingFrame frame = RotatingFrame.Of(b);
			s.Spin[i] = frame != null ? new Vector3d(frame.AngularVelocity) : default;
			if (!habitat && b.bodyType != CelestialBody.BodyType.Sun && b.bodyType != CelestialBody.BodyType.Star)
			{
				(float[] table, double from, double step) air = AirTable(b);
				s.Air[i] = air.table;
				s.AirFrom[i] = air.from;
				s.AirStep[i] = air.step;
			}
		}

		if (bodies[s.Sun].bodyType != CelestialBody.BodyType.Sun)
		{
			s.Sun = heaviest;
		}

		// The simulation's velocities trail its positions by half a step (semi-implicit Euler: velocity first, then
		// position), so each is brought forward to the positions' moment; without this a low orbit drifted metres
		double half = 0.5 * s.PhysicsStep;
		for (int i = 0; i < n; i++)
		{
			Vector3d a = new Vector3d();
			for (int j = 0; j < n; j++)
			{
				if (j == i)
				{
					continue;
				}
				a += Gravity.Pull(s.Position[j] - s.Position[i], s.Mu[j]);
			}

			s.Velocity[i] += a * half;
		}

		Rigidbody rb = ship.Rigidbody;
		s.ShipPosition = new Vector3d(rb.position);
		s.ShipVelocity = new Vector3d(ship.Velocity);
		s.ShipFree = !rb.isKinematic;
		s.AirDamping = ship.airDamping;
		s.MaxAirDamping = ship.maxAirDamping;

		List<Burn> list = new List<Burn>();
		if (burns != null)
		{
			list.AddRange(burns);
		}
		list.Sort((x, y) => x.Time.CompareTo(y.Time));
		s.Burns = list.ToArray();
		return s;
	}

	/// The body's air pressure by height, sampled from Surroundings.AirPressure (as the ship's own air drag reads it)
	/// out to where it ends
	private static (float[] table, double from, double step) AirTable(CelestialBody body)
	{
		if (AirTables.TryGetValue(body, out (float[] table, double from, double step) known))
		{
			return known;
		}
		const int samples = 400;
		double from = body.radius * 0.8;
		double step = body.radius * 4.0 / samples;
		float[] table = new float[samples];
		int last = -1;
		Vector3 centre = body.Position;
		Vector3 up = body.transform.up;
		for (int k = 0; k < samples; k++)
		{
			table[k] = Surroundings.AirPressure(centre + up * (float)(from + k * step), out _);
			if (table[k] > 0)
			{
				last = k;
			}
		}

		(float[] table, double from, double step) result = (null, 0, 0);
		if (last >= 0)
		{
			// Up to the first sample past the air's top, where the pressure is 0
			float[] kept = new float[Math.Min(samples, last + 2)];
			Array.Copy(table, kept, kept.Length);
			result = (kept, from, step);
		}

		AirTables[body] = result;
		return result;
	}

	/// Works out the flight from a snapshot (any thread)
	public static Trajectory Solve(Snapshot snapshot)
	{
		Stopwatch watch = Stopwatch.StartNew();
		Trajectory trajectory = new Solver(snapshot).Run();
		trajectory.Milliseconds = watch.Elapsed.TotalMilliseconds;
		return trajectory;
	}

	/// The burn's change of velocity in the solar system's frame, from the ship's position and velocity relative to the
	/// body it orbits. Radial is taken square to prograde in the orbit's plane (outwards), so the three are at right
	/// angles even on an eccentric orbit
	public static Vector3d BurnVector(Vector3d relativePosition, Vector3d relativeVelocity, Vector3 deltaV)
	{
		BurnAxes(relativePosition, relativeVelocity, out Vector3d radial, out Vector3d normal, out Vector3d prograde);
		return radial * deltaV.x + normal * deltaV.y + prograde * deltaV.z;
	}

	/// The other way: a change of velocity in the solar system's frame as a burn's radial, normal and prograde parts
	public static Vector3 BurnComponents(Vector3d relativePosition, Vector3d relativeVelocity, Vector3d deltaV)
	{
		BurnAxes(relativePosition, relativeVelocity, out Vector3d radial, out Vector3d normal, out Vector3d prograde);
		return new Vector3((float)Dot(deltaV, radial), (float)Dot(deltaV, normal), (float)Dot(deltaV, prograde));
	}

	public static void BurnAxes(Vector3d relativePosition, Vector3d relativeVelocity, out Vector3d radial, out Vector3d normal, out Vector3d prograde)
	{
		Vector3d up = Normalised(relativePosition, new Vector3d(0, 1, 0));
		prograde = Normalised(relativeVelocity, Perpendicular(up));
		normal = Cross(relativePosition, relativeVelocity);
		// Falling straight in or out (or at rest) there is no orbital plane: any square to prograde will do
		normal = normal.SqrMagnitude > 1e-12 * relativePosition.SqrMagnitude * relativeVelocity.SqrMagnitude
			? Normalised(normal, default)
			: Normalised(Cross(prograde, Perpendicular(prograde)), default);
		radial = Cross(prograde, normal);
	}

	/// The closest and farthest distances from the body's centre of the orbit through this state (Kepler, the body
	/// alone). False if the orbit is open (it escapes): apoapsis is then infinite
	public static bool Apsides(Vector3d relativePosition, Vector3d relativeVelocity, double mu, out double periapsis, out double apoapsis)
	{
		double r = Math.Sqrt(relativePosition.SqrMagnitude);
		Vector3d h = Cross(relativePosition, relativeVelocity);
		Vector3d e = Cross(relativeVelocity, h) / mu - relativePosition / r;
		double ecc = Math.Sqrt(e.SqrMagnitude);
		double p = h.SqrMagnitude / mu;
		periapsis = p / (1 + ecc);
		apoapsis = ecc < 1 ? p / (1 - ecc) : double.PositiveInfinity;
		return ecc < 1;
	}

	internal static double Dot(Vector3d a, Vector3d b) => a.x * b.x + a.y * b.y + a.z * b.z;
	internal static Vector3d Cross(Vector3d a, Vector3d b) => new(a.y * b.z - a.z * b.y, a.z * b.x - a.x * b.z, a.x * b.y - a.y * b.x);

	private static Vector3d Normalised(Vector3d v, Vector3d fallback)
	{
		double m = v.SqrMagnitude;
		return m > 0 ? v / Math.Sqrt(m) : fallback;
	}

	private static Vector3d Perpendicular(Vector3d v)
	{
		Vector3d other = Math.Abs(v.y) < 0.9 ? new Vector3d(0, 1, 0) : new Vector3d(1, 0, 0);
		return Normalised(Cross(v, other), new Vector3d(1, 0, 0));
	}

	/// One prediction's working state (a solver per prediction, so predictions can run side by side)
	private sealed class Solver
	{
		private readonly Snapshot _s;
		private readonly int _n;
		private readonly Trajectory _t;

		// The bodies' paths: position, velocity and acceleration at each node, BodyStep apart
		private double _bodyStep;
		private int _nodes;
		private Vector3d[] _p, _v, _a;

		// Which body orbits which, and where each one's gravity rules
		private readonly int[] _primary, _depth;
		private readonly double[] _sphere;

		private Vector3d[] _b0, _bh, _b1, _vb0, _vb1, _scratchA, _scratchB, _scratchV;
		private int _lastDominant = -1;
		private Vector3d _lastRelative;
		private double _lastTime;
		private int _stretchPeriapsis = -1, _stretchApoapsis = -1;
		private readonly double _pointCos;

		public Solver(Snapshot s)
		{
			_s = s;
			_n = s.Count;
			_primary = new int[_n];
			_depth = new int[_n];
			_sphere = new double[_n];
			_pointCos = Math.Cos(PointAngle * Math.PI / 180);
			_t = new Trajectory
			{
				Bodies = s.Bodies,
				StartTime = s.StartTime,
				Seconds = s.Seconds,
				Mu = CraftMu(s.Mu),
				SurfaceRadius = s.Surface,
				SphereOfInfluence = _sphere,
				Primary = _primary,
			};
		}

		public Trajectory Run()
		{
			if (_n == 0)
			{
				return _t;
			}
			Hierarchy();
			BodyPaths();

			_b0 = new Vector3d[_n];
			_bh = new Vector3d[_n];
			_b1 = new Vector3d[_n];
			_vb0 = new Vector3d[_n];
			_vb1 = new Vector3d[_n];
			_scratchA = new Vector3d[_n];
			_scratchB = new Vector3d[_n];
			_scratchV = new Vector3d[_n];

			double end = _s.Seconds;
			double t = 0.0;
			Vector3d x = _s.ShipPosition;
			Vector3d v = _s.ShipVelocity;
			BodiesAt(0, _b0);
			VelocitiesAt(0, _vb0);
			// The rigidbody's velocity trails its position by half a step, as the bodies' do
			if (_s.ShipFree)
			{
				v += Acceleration(0, _b0, x, v) * (0.5 * _s.PhysicsStep);
			}

			int dominant = DominantAt(x, _b0);
			Record(t, x, v, dominant);
			int burn = 0;
			int steps = 0;
			while (t < end - 1e-9 && steps < 200_000 && _t.Points.Count < 20_000)
			{
				// Burns due now (any already overdue are flown at once)
				while (burn < _s.Burns.Length && _s.Burns[burn].Time <= t + 1e-9)
				{
					Record(t, x, v, dominant);
					Vector3d rel = x - _b0[dominant];
					Vector3d relV = v - _vb0[dominant];
					v += BurnVector(rel, relV, _s.Burns[burn].DeltaV);
					Record(t, x, v, dominant);
					_t.BurnIndices.Add(_t.Points.Count - 1);
					_stretchPeriapsis = _stretchApoapsis = -1;
					burn++;
				}

				double h = StepSize(x, v);
				h = Math.Min(h, end - t);
				if (burn < _s.Burns.Length)
				{
					h = Math.Min(h, _s.Burns[burn].Time - t);
				}
				h = Math.Max(h, 1e-6);

				BodiesAt(t + 0.5 * h, _bh);
				BodiesAt(t + h, _b1);
				Step(t, h, x, v, _b0, _bh, _b1, out Vector3d x1, out Vector3d v1);
				VelocitiesAt(t + h, _vb1);
				steps++;

				// Into a body: find the moment it reaches the surface, and stop there
				int hit = Inside(x1, _b1);
				if (hit >= 0)
				{
					double lo = 0, hi = h;
					Vector3d xi = x1;
					Vector3d vi = v1;
					for (int k = 0; k < 14; k++)
					{
						double mid = 0.5 * (lo + hi);
						SubStep(t, mid, x, v, out Vector3d xm, out Vector3d vm);
						int inside = Inside(xm, _scratchB);
						if (inside >= 0)
						{
							hi = mid;
							xi = xm;
							vi = vm;
							hit = inside;
						}
						else
						{
							lo = mid;
						}
					}

					BodiesAt(t + hi, _scratchA);
					Record(t + hi, xi, vi, DominantAt(xi, _scratchA));
					_t.ImpactIndex = _t.Points.Count - 1;
					_t.ImpactBody = hit;
					break;
				}

				int dominant1 = DominantAt(x1, _b1);
				if (dominant1 == dominant)
				{
					Apsis(t, h, x, v, x1, v1, dominant);
				}
				else
				{
					_stretchPeriapsis = _stretchApoapsis = -1;
				}

				t += h;
				x = x1;
				v = v1;
				(_b0, _b1) = (_b1, _b0);
				(_vb0, _vb1) = (_vb1, _vb0);
				dominant = dominant1;

				Vector3d relative = x - _b0[dominant];
				bool turned = Dot(relative, _lastRelative) < _pointCos * Math.Sqrt(relative.SqrMagnitude * _lastRelative.SqrMagnitude);
				if (dominant != _lastDominant || turned || t - _lastTime >= MaxPointGap || t >= end - 1e-9)
				{
					Record(t, x, v, dominant);
				}
			}

			_t.Steps = steps;
			_t.PeriapsisIndex = _stretchPeriapsis;
			_t.ApoapsisIndex = _stretchApoapsis;
			return _t;
		}

		/// Which body each orbits (the heavier body pulling hardest against tides, as OrbitHierarchy decides) and the
		/// sphere round each where its gravity rules (Laplace's, kept within half way to its primary so a twin's
		/// sphere doesn't swallow its partner)
		private void Hierarchy()
		{
			for (int i = 0; i < _n; i++)
			{
				_primary[i] = -1;
				double best = 0.0;
				for (int j = 0; j < _n; j++)
				{
					bool heavier = _s.Mu[j] > _s.Mu[i] || (_s.Mu[j] == _s.Mu[i] && j < i);
					if (j == i || !heavier)
					{
						continue;
					}
					double d = Math.Sqrt((_s.Position[j] - _s.Position[i]).SqrMagnitude);
					double dominance = _s.Mu[j] / (d * d * d);
					if (dominance > best)
					{
						best = dominance;
						_primary[i] = j;
					}
				}
			}

			for (int i = 0; i < _n; i++)
			{
				int depth = 0;
				for (int p = _primary[i]; p >= 0 && depth < _n; p = _primary[p])
				{
					depth++;
				}
				_depth[i] = depth;
				int primary = _primary[i];
				if (primary < 0)
				{
					_sphere[i] = double.PositiveInfinity;
					continue;
				}

				double distance = Math.Sqrt((_s.Position[primary] - _s.Position[i]).SqrMagnitude);
				_sphere[i] = distance * Math.Min(Math.Pow(_s.Mu[i] / _s.Mu[primary], 0.4), 0.5);
			}
		}

		/// The deepest sphere of influence the point is in (a moon's before its planet's, a planet's before the sun's)
		private int DominantAt(Vector3d x, Vector3d[] bodies)
		{
			int best = _s.Sun, bestDepth = -1;
			double bestRatio = double.PositiveInfinity;
			for (int i = 0; i < _n; i++)
			{
				double r = Math.Sqrt((x - bodies[i]).SqrMagnitude);
				if (!(r < _sphere[i]))
				{
					continue;
				}
				double ratio = double.IsPositiveInfinity(_sphere[i]) ? 0 : r / _sphere[i];
				if (_depth[i] > bestDepth || (_depth[i] == bestDepth && ratio < bestRatio))
				{
					best = i;
					bestDepth = _depth[i];
					bestRatio = ratio;
				}
			}

			return best;
		}

		/// The bodies' paths over the whole prediction: n-body steps of a twentieth of the quickest orbit's
		/// "radian time" (a moon round its planet), about 125 steps an orbit
		private void BodyPaths()
		{
			double quickest = double.PositiveInfinity;
			for (int i = 0; i < _n; i++)
			{
				int p = _primary[i];
				if (p < 0)
				{
					continue;
				}
				double d = Math.Sqrt((_s.Position[p] - _s.Position[i]).SqrMagnitude);
				quickest = Math.Min(quickest, Math.Sqrt(d * d * d / (_s.Mu[i] + _s.Mu[p])));
			}

			_bodyStep = double.IsPositiveInfinity(quickest) ? 10 : Math.Clamp(quickest * 0.05, 0.1, 10);
			_nodes = Math.Max(2, (int)Math.Ceiling(_s.Seconds / _bodyStep) + 2);
			_p = new Vector3d[_nodes * _n];
			_v = new Vector3d[_nodes * _n];
			_a = new Vector3d[_nodes * _n];

			Vector3d[] p0 = (Vector3d[])_s.Position.Clone();
			Vector3d[] v0 = (Vector3d[])_s.Velocity.Clone();
			Vector3d[] a1 = new Vector3d[_n];
			Vector3d[] a2 = new Vector3d[_n];
			Vector3d[] a3 = new Vector3d[_n];
			Vector3d[] a4 = new Vector3d[_n];
			Vector3d[] pt = new Vector3d[_n];
			Vector3d[] v2 = new Vector3d[_n];
			Vector3d[] v3 = new Vector3d[_n];
			Vector3d[] v4 = new Vector3d[_n];
			double h = _bodyStep;
			for (int k = 0; k < _nodes; k++)
			{
				BodyAccelerations(p0, a1);
				Array.Copy(p0, 0, _p, k * _n, _n);
				Array.Copy(v0, 0, _v, k * _n, _n);
				Array.Copy(a1, 0, _a, k * _n, _n);
				if (k == _nodes - 1)
				{
					break;
				}

				for (int i = 0; i < _n; i++)
				{
					pt[i] = p0[i] + v0[i] * (0.5 * h);
					v2[i] = v0[i] + a1[i] * (0.5 * h);
				}

				BodyAccelerations(pt, a2);
				for (int i = 0; i < _n; i++)
				{
					pt[i] = p0[i] + v2[i] * (0.5 * h);
					v3[i] = v0[i] + a2[i] * (0.5 * h);
				}

				BodyAccelerations(pt, a3);
				for (int i = 0; i < _n; i++)
				{
					pt[i] = p0[i] + v3[i] * h;
					v4[i] = v0[i] + a3[i] * h;
				}

				BodyAccelerations(pt, a4);
				for (int i = 0; i < _n; i++)
				{
					p0[i] += (v0[i] + v2[i] * 2 + v3[i] * 2 + v4[i]) * (h / 6);
					v0[i] += (a1[i] + a2[i] * 2 + a3[i] * 2 + a4[i]) * (h / 6);
				}
			}
		}

		/// Body on body gravity, as NBodySimulation works it out (point masses)
		private void BodyAccelerations(Vector3d[] p, Vector3d[] a)
		{
			for (int i = 0; i < _n; i++)
			{
				a[i] = default;
			}
			for (int i = 0; i < _n; i++)
			{
				for (int j = i + 1; j < _n; j++)
				{
					Vector3d d = p[j] - p[i];
					double r2 = d.SqrMagnitude;
					double inv = 1 / (r2 * Math.Sqrt(r2));
					a[i] += d * (_s.Mu[j] * inv);
					a[j] -= d * (_s.Mu[i] * inv);
				}
			}
		}

		private void Node(double t, out int k, out double u)
		{
			double f = t / _bodyStep;
			k = Math.Clamp((int)Math.Floor(f), 0, _nodes - 2);
			u = f - k;
		}

		/// Every body's position at a moment (cubic between the nodes, from positions and velocities)
		private void BodiesAt(double t, Vector3d[] into)
		{
			Node(t, out int k, out double u);
			double u2 = u * u;
			double u3 = u2 * u;
			double h00 = 2 * u3 - 3 * u2 + 1;
			double h10 = (u3 - 2 * u2 + u) * _bodyStep;
			double h01 = 3 * u2 - 2 * u3;
			double h11 = (u3 - u2) * _bodyStep;
			int i0 = k * _n;
			int i1 = i0 + _n;
			for (int i = 0; i < _n; i++)
			{
				into[i] = _p[i0 + i] * h00 + _v[i0 + i] * h10 + _p[i1 + i] * h01 + _v[i1 + i] * h11;
			}
		}

		/// Every body's velocity at a moment (cubic from velocities and accelerations)
		private void VelocitiesAt(double t, Vector3d[] into)
		{
			for (int i = 0; i < _n; i++)
			{
				into[i] = VelocityAt(t, i);
			}
		}

		private Vector3d VelocityAt(double t, int i)
		{
			Node(t, out int k, out double u);
			double u2 = u * u;
			double u3 = u2 * u;
			int a = k * _n + i;
			int b = a + _n;
			return _v[a] * (2 * u3 - 3 * u2 + 1) + _a[a] * ((u3 - 2 * u2 + u) * _bodyStep) + _v[b] * (3 * u2 - 2 * u3) + _a[b] * ((u3 - u2) * _bodyStep);
		}

		/// The bodies' G M as the ship feels them (Gravity.CraftScale), for the navigation that reads a trajectory's Mu: the
		/// ship's apsides, circular speeds and transfer times. The bodies' own paths above use the plain ones
		private static double[] CraftMu(double[] mu)
		{
			double[] felt = new double[mu.Length];
			for (int i = 0; i < mu.Length; i++)
			{
				felt[i] = mu[i] * Gravity.CraftScale;
			}
			return felt;
		}

		/// The ship's acceleration: every body's gravity as the ship feels it (Ship, NBodySimulation.CalculateAcceleration:
		/// weakening inside a body), and the air's drag towards the ground's speed (Ship.AirDrag)
		private Vector3d Acceleration(double t, Vector3d[] bodies, Vector3d x, Vector3d v)
		{
			Vector3d a = new Vector3d();
			for (int i = 0; i < _n; i++)
			{
				Vector3d d = bodies[i] - x;
				a += Gravity.Pull(d, _s.Mu[i] * Gravity.CraftScale, _s.Radius[i]);

				float[] air = _s.Air[i];
				if (air == null || !_s.ShipFree || _s.AirDamping <= 0)
				{
					continue;
				}
				double pressure = Pressure(i, Math.Sqrt(d.SqrMagnitude));
				if (pressure <= 0)
				{
					continue;
				}
				Vector3d ground = VelocityAt(t, i) + Cross(_s.Spin[i], x - bodies[i]);
				a -= (v - ground) * Math.Min(_s.AirDamping * pressure, _s.MaxAirDamping);
			}

			return a;
		}

		private double Pressure(int body, double r)
		{
			float[] air = _s.Air[body];
			double f = (r - _s.AirFrom[body]) / _s.AirStep[body];
			if (f >= air.Length - 1)
			{
				return 0;
			}
			if (f <= 0)
			{
				return air[0];
			}
			int k = (int)f;
			return air[k] + (air[k + 1] - air[k]) * (f - k);
		}

		/// A fraction of the time to fall into or fly past the nearest body; shorter still in thick air
		private double StepSize(Vector3d x, Vector3d v)
		{
			double tau = MaxStep / StepFraction;
			double drag = 0.0;
			for (int i = 0; i < _n; i++)
			{
				Vector3d d = x - _b0[i];
				double r2 = d.SqrMagnitude;
				double r = Math.Sqrt(r2);
				tau = Math.Min(tau, Math.Sqrt(r2 * r / (_s.Mu[i] * Gravity.CraftScale)));
				double w = (v - _vb0[i]).SqrMagnitude;
				if (w > 0)
				{
					tau = Math.Min(tau, r / Math.Sqrt(w));
				}
				if (_s.Air[i] != null && _s.ShipFree)
				{
					drag = Math.Max(drag, Math.Min(_s.AirDamping * Pressure(i, r), _s.MaxAirDamping));
				}
			}

			double h = tau * StepFraction;
			if (drag > 0)
			{
				h = Math.Min(h, 0.5 / drag);
			}
			return Math.Clamp(h, MinStep, MaxStep);
		}

		/// One fourth-order step of the ship, given the bodies at its start, middle and end
		private void Step(double t, double h, Vector3d x, Vector3d v, Vector3d[] b0, Vector3d[] bh, Vector3d[] b1, out Vector3d x1, out Vector3d v1)
		{
			Vector3d a1 = Acceleration(t, b0, x, v);
			Vector3d x2 = x + v * (0.5 * h);
			Vector3d v2 = v + a1 * (0.5 * h);
			Vector3d a2 = Acceleration(t + 0.5 * h, bh, x2, v2);
			Vector3d x3 = x + v2 * (0.5 * h);
			Vector3d v3 = v + a2 * (0.5 * h);
			Vector3d a3 = Acceleration(t + 0.5 * h, bh, x3, v3);
			Vector3d x4 = x + v3 * h;
			Vector3d v4 = v + a3 * h;
			Vector3d a4 = Acceleration(t + h, b1, x4, v4);
			x1 = x + (v + v2 * 2 + v3 * 2 + v4) * (h / 6);
			v1 = v + (a1 + a2 * 2 + a3 * 2 + a4) * (h / 6);
		}

		/// A shorter step from the same start (finding the moment of an impact or apsis inside a step)
		private void SubStep(double t, double h, Vector3d x, Vector3d v, out Vector3d x1, out Vector3d v1)
		{
			BodiesAt(t + 0.5 * h, _scratchA);
			BodiesAt(t + h, _scratchB);
			Step(t, h, x, v, _b0, _scratchA, _scratchB, out x1, out v1);
		}

		private int Inside(Vector3d x, Vector3d[] bodies)
		{
			for (int i = 0; i < _n; i++)
			{
				double surface = _s.Surface[i];
				if (surface > 0 && (x - bodies[i]).SqrMagnitude < surface * surface)
				{
					return i;
				}
			}

			return -1;
		}

		/// The ship's speed away from the body (its distance's rate of change, times the distance)
		private double Radial(double t, Vector3d x, Vector3d v, int body, Vector3d[] bodies)
		{
			return Dot(x - bodies[body], v - VelocityAt(t, body));
		}

		/// A periapsis (falling turns to rising) or apoapsis (rising turns to falling) inside the step: found to a
		/// thousandth of the step and kept as a point
		private void Apsis(double t, double h, Vector3d x, Vector3d v, Vector3d x1, Vector3d v1, int body)
		{
			double r0 = Radial(t, x, v, body, _b0);
			double r1 = Radial(t + h, x1, v1, body, _b1);
			bool periapsis = r0 < 0 && r1 >= 0;
			bool apoapsis = r0 > 0 && r1 <= 0;
			if (!periapsis && !apoapsis)
			{
				return;
			}

			double lo = 0, hi = h;
			Vector3d xa = x1, va = v1;
			for (int k = 0; k < 10; k++)
			{
				double mid = 0.5 * (lo + hi);
				SubStep(t, mid, x, v, out Vector3d xm, out Vector3d vm);
				double rm = Radial(t + mid, xm, vm, body, _scratchB);
				if ((rm < 0) == periapsis)
				{
					lo = mid;
				}
				else
				{
					hi = mid;
					xa = xm;
					va = vm;
				}
			}

			Record(t + hi, xa, va, body);
			int index = _t.Points.Count - 1;
			if (periapsis)
			{
				_t.Periapses.Add(index);
				if (_stretchPeriapsis < 0)
				{
					_stretchPeriapsis = index;
				}
			}
			else
			{
				_t.Apoapses.Add(index);
				if (_stretchApoapsis < 0)
				{
					_stretchApoapsis = index;
				}
			}
		}

		/// Keeps a point, relative to the sun, with every body's position at the same moment
		private void Record(double t, Vector3d x, Vector3d v, int dominant)
		{
			BodiesAt(t, _scratchV);
			Vector3d sun = _scratchV[_s.Sun];
			Vector3d sunVelocity = VelocityAt(t, _s.Sun);
			_t.Points.Add(new TrajectoryPoint { Time = t, Position = x - sun, Velocity = v - sunVelocity, Dominant = dominant });
			for (int i = 0; i < _n; i++)
			{
				_t.BodyPositions.Add(_scratchV[i] - sun);
			}
			_lastDominant = dominant;
			_lastRelative = x - _scratchV[dominant];
			_lastTime = t;
		}
	}
}
