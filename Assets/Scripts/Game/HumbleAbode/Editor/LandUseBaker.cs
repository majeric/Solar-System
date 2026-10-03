using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace HumbleAbode
{
	/// Makes Humble Abode's land use from the planet's real heights (read on the GPU from its shape, in edit mode) and
	/// stores it in Assets/Resources/HumbleAbode/LandUse.json (Resources, so a build carries it); draws maps of it for review: an equirectangular map and
	/// orthographic views of the globe, coloured by label, with the region borders, the coast and hill shading
	/// (names and the legend are written on afterwards by a small script).
	public static class LandUseBaker
	{
		public const string BodyName = "Humble Abode";
		public const string Output = "Assets/Resources/" + LandUseMap.ResourcePath + ".json";

		[MenuItem("Heliopause/Humble Abode/Bake land use")]
		private static void BakeMenu()
		{
			if (EditorApplication.isPlaying)
			{
				Debug.LogWarning("Land use: not while playing");
				return;
			}

			Debug.Log(Bake(null));
		}

		/// Bake the land use (and, given a folder, draw its maps there); returns the log
		public static string Bake(string imageFolder, LandUseSettings settings = null)
		{
			settings ??= new LandUseSettings();
			var log = new StringBuilder();
			if (!FindPlanet(out var shape, out var shading, out var radius)) return "Land use: no " + BodyName + " with a shape";

			var sea = radius;
			float[] Heights(Vector3[] directions) => ReadHeights(shape, directions, radius);
			var climate = new ClimateSettings
			{
				planetRadius = sea,
				iceLatitude = shading && shading.polarIce ? shading.iceLatitude : 91,
			};

			var watch = System.Diagnostics.Stopwatch.StartNew();
			var elevator = PlanetLandUse.ElevatorSite(Heights, sea);
			var map = PlanetLandUse.Generate(settings, climate, sea, elevator, Heights, log);
			log.AppendLine($"generated in {watch.ElapsedMilliseconds} ms; elevator site {elevator}");

			Directory.CreateDirectory(Path.GetDirectoryName(Output));
			File.WriteAllText(Output, map.ToJson());
			if (!EditorApplication.isPlaying) AssetDatabase.ImportAsset(Output);

			if (!string.IsNullOrEmpty(imageFolder))
			{
				Directory.CreateDirectory(imageFolder);
				File.WriteAllBytes(Path.Combine(imageFolder, "map_raw.png"), Equirectangular(map, Heights, 2048, 1024));
				var views = new StringBuilder("{\"views\":[");
				// The elevator's side and the far side, each from 20° north of the equator, and the poles
				var front = elevator == Vector3.zero ? Vector3.forward : elevator;
				var centres = new (string name, Vector3 centre)[]
				{
					("elevator", (front + Vector3.up * 0.36f).normalized),
					("far", (-front + Vector3.up * 0.36f).normalized),
					("north", Vector3.up),
					("south", Vector3.down),
				};
				for (var v = 0; v < centres.Length; v++)
				{
					var png = Orthographic(map, Heights, centres[v].centre, 900, out var right, out var up);
					File.WriteAllBytes(Path.Combine(imageFolder, $"globe_{centres[v].name}_raw.png"), png);
					var c = centres[v].centre.normalized;
					views.Append(v > 0 ? "," : "").Append(
						$"{{\"name\":\"{centres[v].name}\",\"centre\":[{c.x:R},{c.y:R},{c.z:R}],\"right\":[{right.x:R},{right.y:R},{right.z:R}],\"up\":[{up.x:R},{up.y:R},{up.z:R}],\"size\":900}}");
				}

				views.Append("],\"colours\":{");
				for (var u = 0; u < Palette.Length; u++)
				{
					var col = Palette[u];
					views.Append(u > 0 ? "," : "").Append($"\"{(LandUse)u}\":[{col.r},{col.g},{col.b}]");
				}

				views.Append($"}},\"elevator\":[{elevator.x:R},{elevator.y:R},{elevator.z:R}]}}");
				File.WriteAllText(Path.Combine(imageFolder, "views.json"), views.ToString());
				File.WriteAllText(Path.Combine(imageFolder, "log.txt"), log.ToString());
				log.AppendLine($"maps drawn in {watch.ElapsedMilliseconds} ms");
			}

			return log.ToString();
		}

		private static bool FindPlanet(out CelestialBodyShape shape, out CelestialBodyShading shading, out float radius)
		{
			shape = null;
			shading = null;
			radius = 0;
			foreach (var body in Object.FindObjectsByType<CelestialBody>(FindObjectsInactive.Include, FindObjectsSortMode.None))
			{
				if (body.bodyName != BodyName) continue;
				radius = body.radius;
				var generator = body.GetComponentInChildren<CelestialBodyGenerator>(true);
				var settings = generator ? generator.body : null;
				if (!settings)
				{
					var placeholder = body.GetComponentInChildren<BodyPlaceholder>(true);
					settings = placeholder ? placeholder.bodySettings : null;
				}

				if (!settings || !settings.shape) return false;
				shape = settings.shape;
				shading = settings.shading;
				return true;
			}

			return false;
		}

		/// The planet's radius (m) in each direction: the shape's height compute, in batches, read back
		private static float[] ReadHeights(CelestialBodyShape shape, Vector3[] directions, float radius)
		{
			const int Batch = 1 << 20;
			var result = new float[directions.Length];
			ComputeBuffer buffer = null;
			try
			{
				// The generator's workaround: the first dispatch after a while can read back zeros, so run one first
				ComputeHelper.CreateStructuredBuffer(ref buffer, new[] { Vector3.up });
				shape.CalculateHeights(buffer);
				for (var start = 0; start < directions.Length; start += Batch)
				{
					var count = Mathf.Min(Batch, directions.Length - start);
					var slice = new Vector3[count];
					System.Array.Copy(directions, start, slice, 0, count);
					ComputeHelper.CreateStructuredBuffer(ref buffer, slice);
					var heights = shape.CalculateHeights(buffer);
					for (var k = 0; k < count; k++) result[start + k] = heights[k] * radius;
				}
			}
			finally
			{
				ComputeHelper.Release(buffer);
				shape.ReleaseBuffers();
			}

			return result;
		}

		// ---- Drawing

		/// Map colours by LandUse
		public static readonly Color32[] Palette =
		{
			new(38, 78, 132, 255),    // Sea
			new(72, 132, 192, 255),   // Lake
			new(232, 216, 160, 255),  // Beach
			new(104, 138, 112, 255),  // Marsh
			new(172, 200, 108, 255),  // Grassland
			new(186, 168, 112, 255),  // Scrub
			new(52, 112, 60, 255),    // Forest
			new(138, 122, 106, 255),  // Mountain
			new(164, 168, 148, 255),  // Tundra
			new(236, 241, 246, 255),  // Ice
			new(214, 222, 122, 255),  // Meadow
			new(146, 182, 64, 255),   // Orchard
			new(214, 64, 56, 255),    // TownCentre
			new(238, 150, 118, 255),  // Suburb
			new(196, 86, 164, 255),   // Village
			new(112, 84, 76, 255),    // Ruins
			new(36, 204, 214, 255),   // ElevatorBase
			new(250, 198, 36, 255),   // Stewardship
			new(120, 20, 60, 255),    // CityCore
			new(178, 40, 88, 255),    // CityDistrict
			new(96, 196, 120, 255),   // CityPark
		};

		private static Color32 Shade(Color32 c, float f) =>
			new((byte)Mathf.Clamp(c.r * f, 0, 255), (byte)Mathf.Clamp(c.g * f, 0, 255), (byte)Mathf.Clamp(c.b * f, 0, 255), 255);

		/// Colour one pixel: water by the pixel's own height (so the coast is the true coast), land by its region's
		/// label (land inside a water region as beach)
		private static Color32 Colour(LandUseMap map, int region, float height, float lit)
		{
			var use = map.regions[region].Use;
			if (height < 0)
			{
				var water = Palette[use == LandUse.Lake ? (int)LandUse.Lake : (int)LandUse.Sea];
				return Shade(water, Mathf.Lerp(1.15f, 0.7f, Mathf.Clamp01(-height / 300)));
			}

			if (use == LandUse.Sea || use == LandUse.Lake) use = LandUse.Beach;
			return Shade(Palette[(int)use], lit);
		}

		private static byte[] Equirectangular(LandUseMap map, PlanetLandUse.HeightReader heights, int w, int h)
		{
			var dirs = new Vector3[w * h];
			for (var j = 0; j < h; j++)
			{
				var lat = (0.5f - (j + 0.5f) / h) * Mathf.PI;
				for (var i = 0; i < w; i++)
				{
					var lon = ((i + 0.5f) / w - 0.5f) * 2 * Mathf.PI;
					dirs[j * w + i] = new Vector3(Mathf.Cos(lat) * Mathf.Sin(lon), Mathf.Sin(lat), Mathf.Cos(lat) * Mathf.Cos(lon));
				}
			}

			var radii = heights(dirs);
			var region = new int[w * h];
			for (var k = 0; k < dirs.Length; k++) region[k] = map.RegionAt(dirs[k]);
			var sea = map.seaRadius;
			var pixels = new Color32[w * h];
			var sun = new Vector3(-1, 1, 1.2f).normalized;   // from the north-west, above
			for (var j = 0; j < h; j++)
			{
				var lat = (0.5f - (j + 0.5f) / h) * Mathf.PI;
				var dx = Mathf.Max(1, 2 * Mathf.PI * sea * Mathf.Cos(lat) / w);
				var dy = Mathf.PI * sea / h;
				for (var i = 0; i < w; i++)
				{
					var k = j * w + i;
					var kr = j * w + (i + 1) % w;
					var kd = Mathf.Min(j + 1, h - 1) * w + i;
					var hk = radii[k] - sea;
					var gx = (radii[kr] - radii[k]) / dx;
					var gy = (radii[k] - radii[kd]) / dy;   // up the image is north
					var normal = new Vector3(-gx * 3, -gy * 3, 1).normalized;
					var lit = Mathf.Clamp(0.7f + 0.45f * Vector3.Dot(normal, sun) - 0.45f * sun.z, 0.45f, 1.25f);
					var c = Colour(map, region[k], hk, lit);
					if (region[k] != region[kr] || region[k] != region[kd]) c = Shade(c, 0.72f);
					if ((hk < 0) != (radii[kr] - sea < 0) || (hk < 0) != (radii[kd] - sea < 0)) c = new Color32(18, 28, 48, 255);
					pixels[(h - 1 - j) * w + i] = c;
				}
			}

			return Encode(pixels, w, h);
		}

		private static byte[] Orthographic(LandUseMap map, PlanetLandUse.HeightReader heights, Vector3 centre, int size,
			out Vector3 right, out Vector3 up)
		{
			centre.Normalize();
			// East to the right and north up, as on the flat map (at a pole, longitude 90° to the right)
			right = Vector3.Cross(Vector3.up, centre);
			right = right.sqrMagnitude < 1e-6f ? Vector3.right : right.normalized;
			up = Vector3.Cross(centre, right).normalized;

			var dirs = new Vector3[size * size];
			var inside = new bool[size * size];
			for (var j = 0; j < size; j++)
			{
				for (var i = 0; i < size; i++)
				{
					var x = 2 * (i + 0.5f) / size - 1;
					var y = 1 - 2 * (j + 0.5f) / size;
					var rr = x * x + y * y;
					var k = j * size + i;
					inside[k] = rr < 1;
					dirs[k] = inside[k] ? (right * x + up * y + centre * Mathf.Sqrt(1 - rr)).normalized : centre;
				}
			}

			var radii = heights(dirs);
			var sea = map.seaRadius;
			var metresPerPixel = 2 * sea / size;
			var sun = new Vector3(-1, 1, 1.2f).normalized;
			var pixels = new Color32[size * size];
			var region = new int[size * size];
			for (var k = 0; k < dirs.Length; k++) region[k] = inside[k] ? map.RegionAt(dirs[k]) : -1;
			for (var j = 0; j < size; j++)
			{
				for (var i = 0; i < size; i++)
				{
					var k = j * size + i;
					Color32 c;
					if (!inside[k])
					{
						c = new Color32(14, 16, 22, 255);
					}
					else
					{
						var kr = i + 1 < size && inside[k + 1] ? k + 1 : k;
						var kd = j + 1 < size && inside[k + size] ? k + size : k;
						var facing = Vector3.Dot(dirs[k], centre);
						var hk = radii[k] - sea;
						var gx = (radii[kr] - radii[k]) / metresPerPixel * facing;
						var gy = (radii[k] - radii[kd]) / metresPerPixel * facing;
						var normal = new Vector3(-gx * 3, -gy * 3, 1).normalized;
						var lit = Mathf.Clamp(0.7f + 0.45f * Vector3.Dot(normal, sun) - 0.45f * sun.z, 0.45f, 1.25f);
						lit *= Mathf.Lerp(0.55f, 1, Mathf.Sqrt(facing));
						c = Colour(map, region[k], hk, lit);
						if (region[k] != region[kr] || region[k] != region[kd]) c = Shade(c, 0.72f);
						if ((hk < 0) != (radii[kr] - sea < 0) || (hk < 0) != (radii[kd] - sea < 0)) c = new Color32(18, 28, 48, 255);
					}

					pixels[(size - 1 - j) * size + i] = c;
				}
			}

			return Encode(pixels, size, size);
		}

		private static byte[] Encode(Color32[] pixels, int w, int h)
		{
			var texture = new Texture2D(w, h, TextureFormat.RGBA32, false);
			try
			{
				texture.SetPixels32(pixels);
				texture.Apply();
				return texture.EncodeToPNG();
			}
			finally
			{
				Object.DestroyImmediate(texture);
			}
		}
	}
}
