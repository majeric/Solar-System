using System.Diagnostics;
using System.IO;
using System.Text;
using Heliopause.GeometryNodes;
using UnityEditor;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace HumbleAbode
{
	/// Bakes how far every place on Humble Abode lies from the sea into the CoastMap everything else reads, and into a
	/// texture of the same field for the ground shader. The sea is simply where the planet's own heights fall below the
	/// ocean's radius; the distance runs out from every shore at once over the cube-sphere grid, the face seams crossed
	/// properly (SphereDistance). Nothing here depends on the land use or the settlements, so it belongs early in the
	/// chain, straight after the sites; the wild map reads it, so bake that afterwards.
	public static class CoastMapBaker
	{
		public const string Output = "Assets/Resources/" + CoastMap.ResourcePath + ".bytes";

		/// The same field as a texture for Earth.shader: the six faces laid out in a row, a texel a cell, holding the
		/// distance in metres. The shader finds a face and a place on it exactly as CubeSphereGrid.Locate does, so the
		/// ground's dry belt and the plants standing on it agree
		public const string Field = "Assets/Resources/" + CoastMap.ResourcePath + " Field.asset";

		[MenuItem("Heliopause/Humble Abode/Bake coast map")]
		private static void BakeMenu()
		{
			if (EditorApplication.isPlaying)
			{
				Debug.LogWarning("Coast map: not while playing");
				return;
			}
			Debug.Log(Bake("Temp/CoastMap.png"));
		}

		/// Bakes the map (and, given a path, draws its picture there); returns the log
		public static string Bake(string picture)
		{
			StringBuilder log = new StringBuilder();
			if (!LandUseBaker.FindPlanet(out CelestialBodyShape shape, out CelestialBodyShading shading, out float radius))
			{
				return "Coast map: no " + LandUseBaker.BodyName + " with a shape";
			}

			Stopwatch watch = Stopwatch.StartNew();
			int n = CubeSphereGrid.ResolutionFor(radius + 200, CoastMap.CellSize);
			int perFace = n * n;
			int count = CubeSphereGrid.FaceCount * perFace;
			Vector3[] directions = new Vector3[count];
			for (int f = 0; f < CubeSphereGrid.FaceCount; f++)
			{
				for (int j = 0; j < n; j++)
				{
					for (int i = 0; i < n; i++)
					{
						directions[(f * n + j) * n + i] = CubeSphereGrid.CellDirection(f, i, j, n);
					}
				}
			}

			// The sea is where the ground lies below the ocean's radius, which on Humble Abode is the planet's own
			float[] ground = LandUseBaker.ReadHeights(shape, directions, radius);
			bool[] sea = new bool[count];
			int seaCells = 0;
			for (int c = 0; c < count; c++)
			{
				sea[c] = ground[c] < radius;
				seaCells += sea[c] ? 1 : 0;
			}
			long read = watch.ElapsedMilliseconds;
			if (seaCells == 0 || seaCells == count)
			{
				return "Coast map: the whole planet is " + (seaCells == 0 ? "land" : "sea") + ", so there is no coast to measure";
			}

			watch.Restart();
			float[] metres = SphereDistance.Metres(n, radius, sea, CoastMap.Cap);
			ushort[] cells = new ushort[count];
			double total = 0;
			float furthest = 0;
			long land = 0;
			for (int c = 0; c < count; c++)
			{
				cells[c] = (ushort)Mathf.Clamp(Mathf.RoundToInt(metres[c]), 0, ushort.MaxValue);
				if (sea[c])
				{
					continue;
				}
				land++;
				total += metres[c];
				furthest = Mathf.Max(furthest, metres[c]);
			}

			CoastMap map = new CoastMap(n, cells);
			Directory.CreateDirectory(Path.GetDirectoryName(Output));
			File.WriteAllBytes(Output, map.ToBytes());
			if (!EditorApplication.isPlaying)
			{
				AssetDatabase.ImportAsset(Output);
			}
			CoastMap.Reload();
			log.AppendLine($"Coast map: {CubeSphereGrid.FaceCount} faces of {n} x {n} cells ({CoastMap.CellSize} m), heights read in {read} ms, " +
			               $"measured in {watch.ElapsedMilliseconds} ms; {seaCells * 100f / count:F0}% sea; the land averages " +
			               $"{total / Mathf.Max(1, land):F0} m from the sea, the furthest {furthest:F0} m -> {Output} " +
			               $"({new FileInfo(Output).Length / 1e3:F0} kB)");
			log.AppendLine(WriteField(n, metres, shading));

			if (!string.IsNullOrEmpty(picture))
			{
				File.WriteAllBytes(picture, Picture(n, metres, sea));
				log.AppendLine($"picture {picture}");
			}
			return log.ToString();
		}

		/// Saves the field as a texture for the ground shader and hands it to the planet's shading, so the ground reads
		/// the same distances the plants do. Kept as one asset across bakes, so the shading's reference holds
		private static string WriteField(int n, float[] metres, CelestialBodyShading shading)
		{
			Texture2D texture = AssetDatabase.LoadAssetAtPath<Texture2D>(Field);
			bool made = !texture || texture.width != n * CubeSphereGrid.FaceCount || texture.height != n;
			if (made)
			{
				texture = new Texture2D(n * CubeSphereGrid.FaceCount, n, TextureFormat.RFloat, false, true);
			}
			texture.filterMode = FilterMode.Bilinear;
			texture.wrapMode = TextureWrapMode.Clamp;
			Color[] pixels = new Color[texture.width * texture.height];
			for (int f = 0; f < CubeSphereGrid.FaceCount; f++)
			{
				for (int j = 0; j < n; j++)
				{
					for (int i = 0; i < n; i++)
					{
						pixels[j * texture.width + f * n + i] = new Color(metres[(f * n + j) * n + i], 0, 0, 0);
					}
				}
			}
			texture.SetPixels(pixels);
			texture.Apply(false, false);
			if (made)
			{
				Directory.CreateDirectory(Path.GetDirectoryName(Field));
				AssetDatabase.DeleteAsset(Field);
				AssetDatabase.CreateAsset(texture, Field);
			}
			else
			{
				EditorUtility.SetDirty(texture);
			}

			string note = $"field {Field} ({texture.width} x {texture.height} RFloat)";
			if (shading is EarthShading earth)
			{
				earth.coastMap = texture;
				EditorUtility.SetDirty(earth);
				note += ", handed to " + earth.name;
			}
			else
			{
				note += ", but the planet's shading is not an EarthShading, so the ground cannot read it";
			}
			AssetDatabase.SaveAssets();
			return note;
		}

		/// The six faces unfolded as a cross, as the wild map's picture draws them: the sea blue, the land from green at
		/// the shore through straw to sand far inland, so the coastal strip shows at a glance
		private static byte[] Picture(int n, float[] metres, bool[] sea)
		{
			const int Block = 2;
			int side = n / Block;
			(int column, int row)[] places = { (2, 1), (0, 1), (1, 0), (1, 2), (1, 1), (3, 1) };
			Texture2D texture = new Texture2D(side * 4, side * 3, TextureFormat.RGB24, false);
			Color32[] pixels = new Color32[texture.width * texture.height];
			for (int f = 0; f < CubeSphereGrid.FaceCount; f++)
			{
				for (int by = 0; by < side; by++)
				{
					for (int bx = 0; bx < side; bx++)
					{
						int c = (f * n + by * Block) * n + bx * Block;
						float far = Mathf.InverseLerp(0, 4000, metres[c]);
						Color land = far < 0.5f
							? Color.Lerp(new Color(0.3f, 0.62f, 0.3f), new Color(0.82f, 0.76f, 0.44f), far * 2)
							: Color.Lerp(new Color(0.82f, 0.76f, 0.44f), new Color(0.76f, 0.56f, 0.34f), (far - 0.5f) * 2);
						Color colour = sea[c] ? new Color(0.15f, 0.3f, 0.52f) : land;
						int x = places[f].column * side + bx, y = (2 - places[f].row) * side + by;
						pixels[y * texture.width + x] = colour;
					}
				}
			}
			texture.SetPixels32(pixels);
			texture.Apply();
			byte[] png = texture.EncodeToPNG();
			Object.DestroyImmediate(texture);
			return png;
		}
	}
}
