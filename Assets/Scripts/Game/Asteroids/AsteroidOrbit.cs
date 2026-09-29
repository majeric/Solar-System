using System;
using System.Runtime.InteropServices;
using UnityEngine;

namespace Asteroids
{
	/// One rock's orbit round the sun: a fixed Kepler ellipse, a function of time, so a rock costs no physics at all.
	/// The rocks don't feel the planets (see the README for why that's the right call here). Positions are relative to
	/// the sun, in world axes, so they never depend on the floating origin: a rock's world position is always the sun's
	/// current position plus this. Kept in double precision for the rocks near the ship, which become real colliders
	/// and must line up to the millimetre with where the GPU draws the rest.
	public struct AsteroidOrbit
	{
		public double a;              // semi-major axis (m)
		public double e;              // eccentricity
		public double n;              // mean motion (rad/s)
		public double meanAnomaly0;   // mean anomaly at time 0
		public double lambda0;        // mean longitude at time 0, measured in the belt's plane (for the quick scan)
		public double sinI;           // sine of the inclination to the belt's plane (for the quick scan)
		public Vector3d p, q;         // the ellipse's axes in world space: towards periapsis, and 90 degrees on

		public Vector3 spinAxis;
		public double spinRate;       // rad/s
		public double spin0;          // spin angle at time 0
		public Quaternion baseRotation;
		public Vector3 stretch;       // the rock's proportions (the largest is 1)
		public float radius;          // m, its largest extent from its centre
		public int variant;           // which of the rock meshes it uses
		public Color tint;

		public const double TwoPi = Math.PI * 2;

		public static double Wrap(double angle)
		{
			return angle - TwoPi * Math.Floor(angle / TwoPi);
		}

		/// Kepler's equation, M = E - e sin E, for the eccentric anomaly E, by Newton's method. The belt's orbits are
		/// nearly circular (e below 0.05), so starting from M it converges in two or three steps.
		public static double SolveKepler(double meanAnomaly, double e)
		{
			var m = Wrap(meanAnomaly);
			var ea = e < 0.8 ? m : Math.PI;
			for (var k = 0; k < 8; k++)
			{
				var f = ea - e * Math.Sin(ea) - m;
				ea -= f / (1 - e * Math.Cos(ea));
				if (Math.Abs(f) < 1e-13) break;
			}

			return ea;
		}

		/// Position and velocity relative to the sun at time t (seconds on the belt's clock)
		public void State(double t, out Vector3d position, out Vector3d velocity)
		{
			var ea = SolveKepler(meanAnomaly0 + n * t, e);
			var cosE = Math.Cos(ea);
			var sinE = Math.Sin(ea);
			var b = Math.Sqrt(1 - e * e);
			position = p * (a * (cosE - e)) + q * (a * b * sinE);
			var eDot = n / (1 - e * cosE);
			velocity = p * (-a * sinE * eDot) + q * (a * b * cosE * eDot);
		}

		public Vector3d Position(double t)
		{
			State(t, out var position, out _);
			return position;
		}

		/// The rock's orientation at time t: its own random pose, turned about its spin axis
		public Quaternion Rotation(double t)
		{
			var angle = Wrap(spin0 + spinRate * t);
			return Quaternion.AngleAxis((float)(angle * (180 / Math.PI)), spinAxis) * baseRotation;
		}

		public Vector3 AngularVelocity => spinAxis * (float)spinRate;

		/// Mean radius, for its pull and for keeping clear of it
		public float MeanRadius => radius * (stretch.x + stretch.y + stretch.z) / 3;

		/// A sanity check of the orbit maths, for the physics tests: along a few orbits, the energy and angular
		/// momentum stay what they should be, and the velocity matches the change in position. Returns null if all is well.
		public static string SelfTest()
		{
			const double mu = Universe.gravitationalConstant * 1.51875e15;   // the sun
			var orbit = new AsteroidOrbit
			{
				a = 1_300_000, e = 0.03, meanAnomaly0 = 1.1,
				p = new Vector3d(1, 0, 0), q = new Vector3d(0, 0.9998, 0.02),
			};
			var qLength = Math.Sqrt(orbit.q.SqrMagnitude);
			orbit.q /= qLength;
			orbit.n = Math.Sqrt(mu / (orbit.a * orbit.a * orbit.a));
			var energy = -mu / (2 * orbit.a);
			var h = Math.Sqrt(mu * orbit.a * (1 - orbit.e * orbit.e));
			for (var k = 0; k < 50; k++)
			{
				var t = k * 3_000.0 + 0.37;
				orbit.State(t, out var r, out var v);
				var rLength = Math.Sqrt(r.SqrMagnitude);
				var e = v.SqrMagnitude / 2 - mu / rLength;
				if (Math.Abs(e - energy) > Math.Abs(energy) * 1e-9) return $"energy off at t={t}: {e} vs {energy}";
				var hx = r.y * v.z - r.z * v.y;
				var hy = r.z * v.x - r.x * v.z;
				var hz = r.x * v.y - r.y * v.x;
				if (Math.Abs(Math.Sqrt(hx * hx + hy * hy + hz * hz) - h) > h * 1e-9) return $"angular momentum off at t={t}";
				const double dt = 0.01;
				var ahead = orbit.Position(t + dt);
				var behind = orbit.Position(t - dt);
				var fd = (ahead - behind) / (2 * dt);
				if (Math.Sqrt((fd - v).SqrMagnitude) > 1e-4) return $"velocity doesn't match the motion at t={t}";
			}

			return null;
		}
	}

	/// What the GPU keeps for each rock (seven float4s, matching struct Orbit in AsteroidBelt.compute). Float precision is
	/// fine here: the angles that grow with time are rebased on the CPU in double precision (see AsteroidBelt.UpdateEpoch)
	[StructLayout(LayoutKind.Sequential)]
	public struct GpuOrbit
	{
		public Vector4 pA;        // p.xyz, a
		public Vector4 qE;        // q.xyz, e
		public Vector4 spin;      // axis.xyz, rate
		public Vector4 shape;     // stretch.xyz, radius
		public Vector4 baseRot;   // quaternion xyzw
		public Vector4 tint;      // rgb, unused
		public Vector4 misc;      // mean motion, variant, unused, unused

		public const int Stride = 7 * 16;
	}

	/// One drawn rock, written by the compute shader (struct Rock in AsteroidBelt.compute and AsteroidCommon.cginc)
	public static class GpuRock
	{
		public const int Stride = 4 * 16;
	}

	/// The same, for reading back (AsteroidBelt.DebugDump)
	[StructLayout(LayoutKind.Sequential)]
	public struct GpuRockData
	{
		public Vector4 positionRadius;
		public Vector4 rotation;
		public Vector4 stretch;   // w: the distance from the camera when placed
		public Vector4 colour;
	}
}
