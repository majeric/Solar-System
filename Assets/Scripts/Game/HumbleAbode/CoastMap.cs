using Heliopause.GeometryNodes;
using UnityEngine;

namespace HumbleAbode
{
	/// How far every place on Humble Abode lies from the sea, in metres, baked once in the editor (CoastMapBaker,
	/// Heliopause &gt; Humble Abode &gt; Bake coast map) and read by everything that wants the climate: the wild map's
	/// bake, the scatter at runtime and the ground shader. It is the second thing that decides how wet a place is, after
	/// what the circulation brings its latitude (Climate.Rainfall): the sea's damp reaches a little way inland, which is
	/// why the Mediterranean coast is green where the Sahara behind it is not.
	/// A cube-sphere grid (CubeSphereGrid) of cells about CellSize metres across, which over the whole planet costs
	/// under half a megabyte. Stored in Assets/Resources/HumbleAbode/CoastMap.bytes ("CST1", the resolution, then a
	/// cell's distance each as metres in sixteen bits), so a build carries it.
	public class CoastMap
	{
		public const string ResourcePath = "HumbleAbode/CoastMap";
		/// Far coarser than the wild map's 7 m, because the distance to the sea changes over hundreds of metres and
		/// not over metres; but not so coarse that the green strip along a shore is only a cell or two wide
		public const float CellSize = 50;

		/// How far out from the sea the distance is followed (m). Past it a place is simply inland: the sea's damp
		/// (ClimateSettings.coastReach, about 1,500 m) has long since run out, and the planet's far side is only
		/// 18.8 km away in any case
		public const float Cap = 20000;

		private static readonly byte[] Magic = { (byte)'C', (byte)'S', (byte)'T', (byte)'1' };

		/// Cells across each face
		public readonly int Resolution;

		/// Every cell's distance to the nearest sea (m), numbered as CubeSphereGrid numbers cells
		public readonly ushort[] Metres;

		public CoastMap(int resolution, ushort[] metres)
		{
			Resolution = resolution;
			Metres = metres;
		}

		/// The distance to the sea (m) under a direction in the planet's own frame, smoothed between the four cells
		/// about it so the plants and the ground do not step from cell to cell. At a face's border the border cell's
		/// own value is held, which costs at most half a cell; the bake itself crosses the seams properly
		/// (SphereDistance)
		public float At(Vector3 direction)
		{
			int face = CubeSphereGrid.Locate(direction, out float s, out float t);
			float u = (s + 1) / 2 * Resolution - 0.5f;
			float v = (t + 1) / 2 * Resolution - 0.5f;
			int i = Mathf.FloorToInt(u), j = Mathf.FloorToInt(v);
			float fx = u - i, fy = v - j;
			float Cell(int a, int b)
			{
				a = Mathf.Clamp(a, 0, Resolution - 1);
				b = Mathf.Clamp(b, 0, Resolution - 1);
				return Metres[(face * Resolution + b) * Resolution + a];
			}

			float low = Mathf.Lerp(Cell(i, j), Cell(i + 1, j), fx);
			float high = Mathf.Lerp(Cell(i, j + 1), Cell(i + 1, j + 1), fx);
			return Mathf.Lerp(low, high, fy);
		}

		public byte[] ToBytes()
		{
			byte[] bytes = new byte[8 + Metres.Length * 2];
			System.Array.Copy(Magic, bytes, 4);
			System.BitConverter.GetBytes(Resolution).CopyTo(bytes, 4);
			System.Buffer.BlockCopy(Metres, 0, bytes, 8, Metres.Length * 2);
			return bytes;
		}

		/// A map from its bytes, or null if they aren't one
		public static CoastMap FromBytes(byte[] bytes)
		{
			if (bytes == null || bytes.Length < 8 || bytes[0] != Magic[0] || bytes[1] != Magic[1] || bytes[2] != Magic[2] || bytes[3] != Magic[3])
			{
				return null;
			}
			int resolution = System.BitConverter.ToInt32(bytes, 4);
			int count = CubeSphereGrid.FaceCount * resolution * resolution;
			if (resolution <= 0 || bytes.Length != 8 + count * 2)
			{
				return null;
			}
			ushort[] metres = new ushort[count];
			System.Buffer.BlockCopy(bytes, 8, metres, 0, count * 2);
			return new CoastMap(resolution, metres);
		}

		private static CoastMap _loaded;
		private static bool _tried;

		/// Humble Abode's baked map, read once and shared (null if it hasn't been baked)
		public static CoastMap Load()
		{
			if (_tried)
			{
				return _loaded;
			}
			_tried = true;
			TextAsset asset = Resources.Load<TextAsset>(ResourcePath);
			_loaded = asset ? FromBytes(asset.bytes) : null;
			return _loaded;
		}

		/// Statics outlive play mode with domain reload off: read the map afresh (a new bake) each time, and after a bake
		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		public static void Reload()
		{
			_loaded = null;
			_tried = false;
		}
	}
}
