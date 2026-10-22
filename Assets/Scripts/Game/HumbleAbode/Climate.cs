using UnityEngine;

namespace HumbleAbode
{
	/// The five climate bands, equator to pole. Every node on the planet (the wild, corridor planting, farms, the
	/// building grammar) reads the same bands, so a place's plants, crops and houses agree.
	public enum ClimateBand
	{
		Tropical,
		Warm,
		Temperate,
		Boreal,
		Polar,
	}

	/// The climate at one place: the bands it belongs to (blended at their edges), how wet it is, and whether it's
	/// under the polar ice
	public struct ClimateSample
	{
		public const int Bands = 5;

		/// True latitude from the spin axis, degrees (0 at the equator, 90 at either pole)
		public float latitude;
		/// Latitude as the plants feel it: the true latitude, moved colder by height and wobbled by noise, degrees
		public float coldness;
		/// Band weights, summing to 1: nearly always one band, two across a blended edge
		public float tropical, warm, temperate, boreal, polar;
		/// 0 dry .. 1 wet: near the sea is wetter
		public float wetness;
		/// 0 .. 1: under the polar ice cap (nothing grows there)
		public float ice;

		public float this[ClimateBand band] => this[(int)band];

		public float this[int band] => band switch
		{
			0 => tropical,
			1 => warm,
			2 => temperate,
			3 => boreal,
			_ => polar,
		};

		/// The band with the most weight
		public ClimateBand Dominant
		{
			get
			{
				int best = 0;
				for (int b = 1; b < Bands; b++)
				{
					if (this[b] > this[best])
					{
						best = b;
					}
				}

				return (ClimateBand)best;
			}
		}

		/// One band, picked with the weights as odds: across a blended edge, neighbouring places pick differently,
		/// so the bands mingle instead of meeting at a line
		public ClimateBand Pick(float random01)
		{
			for (int b = 0; b < Bands - 1; b++)
			{
				random01 -= this[b];
				if (random01 < 0)
				{
					return (ClimateBand)b;
				}
			}

			return ClimateBand.Polar;
		}
	}

	/// The shared climate table: latitude from the planet's spin axis, made colder by height, wetter near the sea,
	/// with the band edges wandering by a smooth noise. Directions are in the planet's own frame, where PlanetRotation
	/// has turned the body so its local up is the spin axis (the polar ice shader reads latitude the same way).
	public static class Climate
	{
		/// Latitude in degrees (0..90, either hemisphere) of a direction in the planet's frame
		public static float Latitude(Vector3 localDirection)
		{
			Vector3 d = localDirection.normalized;
			return Mathf.Asin(Mathf.Clamp(Mathf.Abs(d.y), 0, 1)) * Mathf.Rad2Deg;
		}

		/// How much rain a latitude gets, 0 dry .. 1 wet. Air rises and rains at the equator and again at the polar
		/// front, and sinks dry between them and over the poles: that belt of sinking air near 30 degrees is where
		/// Earth keeps the Sahara, the Arabian, the Kalahari and the Australian deserts. Distance from the sea matters
		/// too, but it is the second effect, not this one.
		/// Kept in step with Rainfall() in Assets/Scripts/Celestial/Shaders/Surface/Earth.shader, which colours the
		/// ground the plants stand on; ClimateRainfallTests pins its shape so the two cannot drift apart silently
		public static float Rainfall(float latitude, ClimateSettings settings)
		{
			float equator = Mathf.Exp(-Sqr(latitude / Mathf.Max(1, settings.rainEquatorWidth)));
			float front = Mathf.Exp(-Sqr((latitude - settings.rainFrontLatitude) / Mathf.Max(1, settings.rainFrontWidth)));
			return Mathf.Clamp01(settings.rainFloor + (1 - settings.rainFloor) * Mathf.Max(equator, front));
		}

		private static float Sqr(float x)
		{
			return x * x;
		}

		/// The climate at a direction in the planet's frame (need not be normalised), at a height above the sea (m),
		/// with an estimate of the distance to the sea (m; negative if not known)
		public static ClimateSample Sample(Vector3 localDirection, float heightAboveSea, float seaDistance, ClimateSettings settings)
		{
			Vector3 d = localDirection.normalized;
			ClimateSample sample = new ClimateSample { latitude = Latitude(d) };

			// Colder with height, and the edges wander by noise (in metres over the ground, so scale by the radius)
			Vector3 p = d * (settings.planetRadius / Mathf.Max(1, settings.edgeNoiseScale));
			float wobble = ClimateNoise.Fbm(p, settings.seed, 2) * settings.edgeNoise;
			float cold = sample.latitude + Mathf.Max(0, heightAboveSea) / 100f * settings.lapse + wobble;
			sample.coldness = cold;

			// Each band's weight: rising across its lower edge, falling across its upper one, the same smoothstep on
			// both sides of an edge so neighbours sum to 1
			Vector4 edges = settings.bandEdges;
			float blend = Mathf.Max(0.01f, settings.edgeBlend);
			float Rise(float edge) => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(edge - blend, edge + blend, cold));
			float e0 = Rise(edges.x);
			float e1 = Rise(edges.y);
			float e2 = Rise(edges.z);
			float e3 = Rise(edges.w);
			sample.tropical = 1 - e0;
			sample.warm = e0 * (1 - e1);
			sample.temperate = e1 * (1 - e2);
			sample.boreal = e2 * (1 - e3);
			sample.polar = e3;
			float sum = sample.tropical + sample.warm + sample.temperate + sample.boreal + sample.polar;
			if (sum > 0)
			{
				sample.tropical /= sum;
				sample.warm /= sum;
				sample.temperate /= sum;
				sample.boreal /= sum;
				sample.polar /= sum;
			}

			// What the circulation brings this latitude, then the sea's damp on top of it: at the shore a place is wet
			// whatever the latitude, and inland it gets only its own rain, so a coast stays green inside the dry belt
			// while the interior goes to sand. A noise so each band has damp and dry country both.
			// With no coast distance known (seaDistance below 0) a place gets its rain and nothing more
			float rain = Rainfall(sample.latitude, settings);
			float coast = seaDistance < 0 ? 0 : Mathf.Exp(-seaDistance / Mathf.Max(1, settings.coastReach));
			float damp = ClimateNoise.Fbm(p * 1.7f + new Vector3(31.7f, 0, 0), settings.seed + 7, 2) * settings.wetNoise;
			sample.wetness = Mathf.Clamp01(Mathf.Lerp(rain, 1, coast * settings.coastDamp) + damp);

			// The ice cap, where the polar ice shader lays it (true latitude, not height: snow on peaks is the shader's)
			float iceEdge = settings.iceLatitude + ClimateNoise.Value(p * 3, settings.seed + 13) * settings.iceNoise;
			sample.ice = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(iceEdge - settings.iceMargin, iceEdge, sample.latitude));
			return sample;
		}
	}

	/// A smooth, deterministic 3D value noise (quintic fade, hashed lattice), -0.5 .. 0.5. Used for the band edges,
	/// the wetness and the wild's patches of forest; cheap enough to sample per plant.
	public static class ClimateNoise
	{
		public static float Value(Vector3 p, int seed)
		{
			int ix = Mathf.FloorToInt(p.x);
			int iy = Mathf.FloorToInt(p.y);
			int iz = Mathf.FloorToInt(p.z);
			float fx = Fade(p.x - ix);
			float fy = Fade(p.y - iy);
			float fz = Fade(p.z - iz);
			float L(int x, int y, int z) => Hash01(x, y, z, seed);
			float x00 = Mathf.Lerp(L(ix, iy, iz), L(ix + 1, iy, iz), fx);
			float x10 = Mathf.Lerp(L(ix, iy + 1, iz), L(ix + 1, iy + 1, iz), fx);
			float x01 = Mathf.Lerp(L(ix, iy, iz + 1), L(ix + 1, iy, iz + 1), fx);
			float x11 = Mathf.Lerp(L(ix, iy + 1, iz + 1), L(ix + 1, iy + 1, iz + 1), fx);
			return Mathf.Lerp(Mathf.Lerp(x00, x10, fy), Mathf.Lerp(x01, x11, fy), fz) - 0.5f;
		}

		/// A few octaves, each twice as fine and half as strong, rescaled to about -0.5 .. 0.5
		public static float Fbm(Vector3 p, int seed, int octaves)
		{
			float sum = 0f;
			float amplitude = 1f;
			float norm = 0f;
			for (int o = 0; o < octaves; o++)
			{
				sum += Value(p, seed + o * 101) * amplitude;
				norm += amplitude;
				amplitude *= 0.5f;
				p = p * 2.03f + new Vector3(17.1f, 5.3f, 9.7f);
			}

			return sum / norm;
		}

		private static float Fade(float t) => t * t * t * (t * (t * 6 - 15) + 10);

		private static float Hash01(int x, int y, int z, int seed)
		{
			unchecked
			{
				uint h = (uint)seed * 0x9E3779B1u;
				h ^= (uint)x * 0x85EBCA77u;
				h = (h << 13) | (h >> 19);
				h ^= (uint)y * 0xC2B2AE3Du;
				h = (h << 13) | (h >> 19);
				h ^= (uint)z * 0x27D4EB2Fu;
				h ^= h >> 15;
				h *= 0x2C1B3C6Du;
				h ^= h >> 12;
				h *= 0x297A2D39u;
				h ^= h >> 15;
				return (h & 0xFFFFFF) / 16777216f;
			}
		}
	}
}
