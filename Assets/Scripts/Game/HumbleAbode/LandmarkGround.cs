using System.Collections;
using UnityEngine;

namespace HumbleAbode
{
	/// A landmark's own flat frame on the planet and the ground under it: the frame stands at the chosen spot, y up
	/// the radial there, z turned by the landmark's yaw from the way to the planet's north; the ground is read by rays
	/// onto the planet's collider on a grid and interpolated, so every part finds its foot without a ray of its own.
	/// Heights are in the frame (the planet's curve, a third of a metre at 65 m, is in them).
	public class LandmarkGround
	{
		public readonly Vector3 Spot;
		public readonly Quaternion Rotation;
		public readonly float Half, Step;
		public readonly int N;

		private readonly float[] _y;
		private readonly bool[] _dry;

		public LandmarkGround(Vector3 spot, float yaw, float half, float step)
		{
			Spot = spot;
			var up = spot.normalized;
			var north = Vector3.ProjectOnPlane(Vector3.up, up);
			if (north.sqrMagnitude < 1e-6f)
			{
				north = Vector3.ProjectOnPlane(Vector3.forward, up);
			}
			Rotation = Quaternion.LookRotation(Quaternion.AngleAxis(yaw, up) * north.normalized, up);
			Half = half;
			Step = step;
			N = Mathf.CeilToInt(2 * half / step) + 1;
			_y = new float[N * N];
			_dry = new bool[N * N];
		}

		/// A point in the frame, in the planet's own space, and back
		public Vector3 ToBody(Vector3 local) => Spot + Rotation * local;

		public Vector3 ToLocal(Vector3 body) => Quaternion.Inverse(Rotation) * (body - Spot);

		/// Read the grid: a ray per point, pausing (yield) every few rays so the work spreads over frames
		public IEnumerator Sample(LandmarkBuilder builder)
		{
			for (var j = 0; j < N; j++)
			{
				for (var i = 0; i < N; i++)
				{
					var k = j * N + i;
					var x = -Half + i * Step;
					var z = -Half + j * Step;
					if (builder.Ground(ToBody(new Vector3(x, 0, z)), out var point, out _))
					{
						_y[k] = ToLocal(point).y;
						_dry[k] = point.magnitude > builder.Sea + 1;
					}
					else
					{
						_y[k] = float.NaN;
						_dry[k] = false;
					}

					if (k % 6 == 5)
					{
						yield return null;
					}
				}
			}
		}

		/// The ground's height at a point of the frame (NaN off the grid or where no ground was found)
		public float Height(float x, float z)
		{
			var u = (x + Half) / Step;
			var v = (z + Half) / Step;
			if (u < 0 || v < 0 || u > N - 1 || v > N - 1)
			{
				return float.NaN;
			}
			var i = Mathf.Min((int)u, N - 2);
			var j = Mathf.Min((int)v, N - 2);
			var fu = u - i;
			var fv = v - j;
			var a = _y[j * N + i];
			var b = _y[j * N + i + 1];
			var c = _y[(j + 1) * N + i];
			var d = _y[(j + 1) * N + i + 1];
			return Mathf.Lerp(Mathf.Lerp(a, b, fu), Mathf.Lerp(c, d, fu), fv);
		}

		public float Height(Vector2 p) => Height(p.x, p.y);

		/// Dry land (not sea) at the nearest grid point
		public bool Dry(float x, float z)
		{
			var i = Mathf.RoundToInt((x + Half) / Step);
			var j = Mathf.RoundToInt((z + Half) / Step);
			if (i < 0 || j < 0 || i >= N || j >= N)
			{
				return false;
			}
			return _dry[j * N + i];
		}

		/// The lowest and highest ground over a rectangle (its centre, corners and edge midpoints), false if any of it is
		/// off the grid, missing or under the sea
		public bool Span(Vector2 centre, Vector2 half, float yaw, out float low, out float high)
		{
			low = float.MaxValue;
			high = float.MinValue;
			var turn = Quaternion.AngleAxis(yaw, Vector3.up);
			for (var a = -1; a <= 1; a++)
			{
				for (var b = -1; b <= 1; b++)
				{
					var o = turn * new Vector3(a * half.x, 0, b * half.y);
					var x = centre.x + o.x;
					var z = centre.y + o.z;
					var h = Height(x, z);
					if (float.IsNaN(h) || !Dry(x, z))
					{
						return false;
					}
					low = Mathf.Min(low, h);
					high = Mathf.Max(high, h);
				}
			}

			return true;
		}
	}
}
