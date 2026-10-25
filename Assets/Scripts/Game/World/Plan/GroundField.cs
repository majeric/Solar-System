using System;
using System.IO;
using System.Text;

namespace World
{
	/// A direction or point in double precision, with no engine behind it, so the planner runs outside Unity too
	public readonly struct Vec3
	{
		public readonly double X, Y, Z;

		public Vec3(double x, double y, double z)
		{
			X = x;
			Y = y;
			Z = z;
		}

		public static Vec3 operator +(Vec3 a, Vec3 b) => new Vec3(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
		public static Vec3 operator -(Vec3 a, Vec3 b) => new Vec3(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
		public static Vec3 operator *(Vec3 a, double s) => new Vec3(a.X * s, a.Y * s, a.Z * s);

		public double Dot(Vec3 b) => X * b.X + Y * b.Y + Z * b.Z;
		public double Length => Math.Sqrt(X * X + Y * Y + Z * Z);

		public Vec3 Normalised
		{
			get
			{
				double l = Length;
				return l > 0 ? new Vec3(X / l, Y / l, Z / l) : new Vec3(0, 1, 0);
			}
		}

		/// The angle between two unit directions (radians)
		public double Angle(Vec3 b) => Math.Acos(Math.Max(-1, Math.Min(1, Dot(b))));

		/// Latitude in degrees, signed (north positive), with y the spin axis
		public double Latitude => Math.Asin(Math.Max(-1, Math.Min(1, Y))) * 180 / Math.PI;

		public double Longitude => Math.Atan2(Z, X) * 180 / Math.PI;
	}

	/// An old place name from the land-use map, kept so the new places can reuse it
	public struct OldPlace
	{
		public string Name, Kind;
		public Vec3 Direction;
	}

	/// Humble Abode's ground as the planner sees it: an equirectangular field of heights above the sea (m), the
	/// climate's band, wetness and ice, and the old province index, baked once in the editor (GroundFieldBaker)
	public class GroundField
	{
		public const string Magic = "WGF1";

		public int Width, Height;
		public float Radius;
		public Vec3 Elevator;
		public string[] Provinces;
		public OldPlace[] Places;
		public float[] Heights;
		public byte[] Band, Wet, Ice, Province;

		public int Count => Width * Height;

		public static GroundField Read(byte[] bytes)
		{
			using (BinaryReader r = new BinaryReader(new MemoryStream(bytes), Encoding.UTF8))
			{
				if (r.ReadString() != Magic)
				{
					throw new InvalidDataException("Not a ground field");
				}

				GroundField g = new GroundField { Width = r.ReadInt32(), Height = r.ReadInt32(), Radius = r.ReadSingle() };
				g.Elevator = new Vec3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()).Normalised;
				g.Provinces = new string[r.ReadInt32()];
				for (int p = 0; p < g.Provinces.Length; p++)
				{
					g.Provinces[p] = r.ReadString();
				}

				g.Places = new OldPlace[r.ReadInt32()];
				for (int p = 0; p < g.Places.Length; p++)
				{
					g.Places[p] = new OldPlace
					{
						Name = r.ReadString(),
						Kind = r.ReadString(),
						Direction = new Vec3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()).Normalised,
					};
				}

				int n = g.Count;
				g.Heights = new float[n];
				for (int k = 0; k < n; k++)
				{
					g.Heights[k] = r.ReadSingle();
				}

				g.Band = r.ReadBytes(n);
				g.Wet = r.ReadBytes(n);
				g.Ice = r.ReadBytes(n);
				g.Province = r.ReadBytes(n);
				return g;
			}
		}

		public double LatitudeOf(int j) => Math.PI / 2 - (j + 0.5) / Height * Math.PI;

		public double LongitudeOf(int i) => (i + 0.5) / Width * 2 * Math.PI - Math.PI;

		/// A sample's direction in the planet's frame (the same formula as the baker's)
		public Vec3 Direction(int i, int j)
		{
			double lon = LongitudeOf(i);
			double lat = LatitudeOf(j);
			return new Vec3(Math.Cos(lat) * Math.Cos(lon), Math.Sin(lat), Math.Cos(lat) * Math.Sin(lon));
		}

		public Vec3 Direction(int k) => Direction(k % Width, k / Width);

		/// The sample under a direction
		public int IndexOf(Vec3 d)
		{
			double lat = Math.Asin(Math.Max(-1, Math.Min(1, d.Y)));
			double lon = Math.Atan2(d.Z, d.X);
			int i = (int)Math.Floor((lon + Math.PI) / (2 * Math.PI) * Width);
			int j = (int)Math.Floor((Math.PI / 2 - lat) / Math.PI * Height);
			i = ((i % Width) + Width) % Width;
			j = Math.Max(0, Math.Min(Height - 1, j));
			return j * Width + i;
		}

		/// The ground area a sample stands for (m²)
		public double AreaOf(int j)
		{
			double dLat = Math.PI / Height;
			double dLon = 2 * Math.PI / Width;
			return Radius * Radius * Math.Cos(LatitudeOf(j)) * dLat * dLon;
		}

		/// Metres between a sample and its east-west neighbour, and between rows
		public double StepX(int j) => Radius * Math.Cos(LatitudeOf(j)) * 2 * Math.PI / Width;

		public double StepY => Radius * Math.PI / Height;
	}
}
