using System.Diagnostics;
using System.IO;
using System.Text;
using HumbleAbode;
using UnityEditor;
using UnityEngine;

namespace World
{
	/// Reads Humble Abode's real ground once (heights from the shape's compute, the climate, the old provinces and
	/// place names) into a small equirectangular field the world planner works from, so the plan itself runs
	/// anywhere, even outside Unity (tools/world-plan). Rebake after the terrain, the climate or the provinces change.
	public static class GroundFieldBaker
	{
		public const string Output = "Assets/Resources/World/HumbleAbodeGround.bytes";
		public const int Width = 1536, Height = 768;
		private const string SettingsAsset = "Assets/Celestial Body/Solar System/Humble Abode/Humble Abode.asset";
		/// Humble Abode's radius (m), the sea's, when the planet isn't in the open scene to ask
		private const float Radius = 6000;

		/// Bakes the field and returns a line for the log
		public static string Bake()
		{
			if (!LandUseBaker.FindPlanet(out CelestialBodyShape shape, out CelestialBodyShading shading, out float radius))
			{
				// Not in the solar system scene: read the planet's settings asset instead
				CelestialBodySettings settings = AssetDatabase.LoadAssetAtPath<CelestialBodySettings>(SettingsAsset);
				if (!settings || !settings.shape)
				{
					return "Ground field: no Humble Abode with a shape";
				}

				shape = settings.shape;
				shading = settings.shading;
				radius = Radius;
			}

			Stopwatch watch = Stopwatch.StartNew();
			int count = Width * Height;
			Vector3[] directions = new Vector3[count];
			for (int j = 0; j < Height; j++)
			{
				for (int i = 0; i < Width; i++)
				{
					directions[j * Width + i] = Direction(i, j);
				}
			}

			float[] radii = LandUseBaker.ReadHeights(shape, directions, radius);
			long gpu = watch.ElapsedMilliseconds;

			ClimateSettings climate = new ClimateSettings
			{
				planetRadius = radius,
				iceLatitude = shading && shading.polarIce ? shading.iceLatitude : 91,
			};
			CoastMap coast = CoastMap.Load();
			LandUseMap map = LandUseMap.Load();

			float[] height = new float[count];
			byte[] band = new byte[count];
			byte[] wet = new byte[count];
			byte[] ice = new byte[count];
			byte[] province = new byte[count];
			for (int k = 0; k < count; k++)
			{
				height[k] = radii[k] - radius;
				float sea = coast != null ? coast.At(directions[k]) : -1;
				ClimateSample c = Climate.Sample(directions[k], height[k], sea, climate);
				band[k] = (byte)c.Dominant;
				wet[k] = (byte)Mathf.Clamp(Mathf.RoundToInt(c.wetness * 255), 0, 255);
				ice[k] = (byte)Mathf.Clamp(Mathf.RoundToInt(c.ice * 255), 0, 255);
				int p = map != null ? map.At(directions[k]).province : -1;
				province[k] = p < 0 ? (byte)255 : (byte)p;
			}

			Vector3 elevator = shape.sites && shape.sites.TryGet(SpaceElevator.SiteName, out PlanetSite site)
				? site.direction.normalized
				: Vector3.forward;

			using (MemoryStream stream = new MemoryStream())
			{
				using (BinaryWriter w = new BinaryWriter(stream, Encoding.UTF8))
				{
					w.Write(GroundField.Magic);
					w.Write(Width);
					w.Write(Height);
					w.Write(radius);
					w.Write(elevator.x);
					w.Write(elevator.y);
					w.Write(elevator.z);

					int provinces = map?.provinces?.Length ?? 0;
					w.Write(provinces);
					for (int p = 0; p < provinces; p++)
					{
						w.Write(map.provinces[p].name);
					}

					int places = map?.places?.Length ?? 0;
					w.Write(places);
					for (int p = 0; p < places; p++)
					{
						LandUsePlace place = map.places[p];
						Vector3 d = place.centre >= 0 ? map.regions[place.centre].site.normalized : Vector3.up;
						w.Write(place.name);
						w.Write(place.kind);
						w.Write(d.x);
						w.Write(d.y);
						w.Write(d.z);
					}

					for (int k = 0; k < count; k++)
					{
						w.Write(height[k]);
					}

					w.Write(band);
					w.Write(wet);
					w.Write(ice);
					w.Write(province);
				}

				Directory.CreateDirectory(Path.GetDirectoryName(Output));
				File.WriteAllBytes(Output, stream.ToArray());
			}

			return $"Ground field: {Width}x{Height} samples, heights {gpu} ms, all {watch.ElapsedMilliseconds} ms -> {Output}";
		}

		/// The direction of a sample, in the planet's frame (y the spin axis); the same formula as GroundField.Direction
		private static Vector3 Direction(int i, int j)
		{
			double lon = (i + 0.5) / Width * 2 * System.Math.PI - System.Math.PI;
			double lat = System.Math.PI / 2 - (j + 0.5) / Height * System.Math.PI;
			return new Vector3((float)(System.Math.Cos(lat) * System.Math.Cos(lon)), (float)System.Math.Sin(lat),
				(float)(System.Math.Cos(lat) * System.Math.Sin(lon)));
		}
	}
}
