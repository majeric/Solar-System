using Heliopause.GeometryNodes;
using UnityEngine;

namespace HumbleAbode
{
	/// The wild over the whole of Humble Abode, baked once in the editor (WildMapBaker, Heliopause > Humble Abode > Bake
	/// wild map) and read at runtime round the player instead of grown there (Majeric, 2026-10-07: "a texture map of the
	/// layout ... mapped to the surface", each cell's bits saying what's in it and the cell itself the seed for how it's
	/// laid out). A cube-sphere grid (CubeSphereGrid) of cells about CellSize metres across, 16 bits each:
	///   bits 0-4    the tree's age: 0 none, 1 the last to sprout .. 31 the first (Kerr's seeding)
	///   bits 5-7    which of the band's trees (its WildCatalogue plants of the Tree kind, in order)
	///   bits 8-9    the ground plants' share: 0 bare .. 3 (twice the band's own density)
	///   bit 10      a bush stands here, one to three (Kerr's thickets, grown out from the woods' edges)
	///   bits 11, 15 the rocks' role from the ground's geology (RockGeology; bit 15 the high bit): 0 none, 1 a small
	///               stone, 2 a member of a group, 3 a parent boulder (tors, outcrops, scree, stream beds, erratics)
	///   bits 12-14  the climate band (ClimateBand)
	/// Where in the cell a thing stands, how big and which way it's turned come from hashing the cell's number. Stored in
	/// Assets/Resources/HumbleAbode/WildMap.bytes ("WLD1", the resolution, then the cells), so a build carries it.
	public class WildMap
	{
		public const string ResourcePath = "HumbleAbode/WildMap";
		public const float CellSize = 7;
		public const int MaxAge = 31, MaxGround = 3;
		private static readonly byte[] Magic = { (byte)'W', (byte)'L', (byte)'D', (byte)'1' };

		/// Cells across each face
		public readonly int Resolution;

		/// Every cell's bits, numbered as CubeSphereGrid numbers them
		public readonly ushort[] Cells;

		public WildMap(int resolution, ushort[] cells)
		{
			Resolution = resolution;
			Cells = cells;
		}

		public static ushort Pack(int age, int treePlant, int ground, bool bush, int rockRole, int band) =>
			(ushort)(Mathf.Clamp(age, 0, MaxAge) | (Mathf.Clamp(treePlant, 0, 7) << 5) | (Mathf.Clamp(ground, 0, MaxGround) << 8) | (bush ? 1 << 10 : 0) |
			         ((rockRole & 1) << 11) | (Mathf.Clamp(band, 0, 7) << 12) | (((rockRole >> 1) & 1) << 15));

		public static int Age(ushort cell) => cell & 31;
		public static int TreePlant(ushort cell) => (cell >> 5) & 7;
		public static int Ground(ushort cell) => (cell >> 8) & 3;
		public static bool Bush(ushort cell) => (cell & (1 << 10)) != 0;
		public static int RockRole(ushort cell) => ((cell >> 11) & 1) | (((cell >> 15) & 1) << 1);
		public static bool Rock(ushort cell) => RockRole(cell) > 0;
		public static int Band(ushort cell) => (cell >> 12) & 7;

		/// The ground plants' share of the band's own density (0 .. 2)
		public static float GroundShare(ushort cell) => Ground(cell) * 2f / MaxGround;

		/// The cell a direction in the planet's own frame falls in
		public int CellAt(Vector3 direction) => CubeSphereGrid.Cell(direction, Resolution, out _, out _, out _);

		public byte[] ToBytes()
		{
			byte[] bytes = new byte[8 + Cells.Length * 2];
			System.Array.Copy(Magic, bytes, 4);
			System.BitConverter.GetBytes(Resolution).CopyTo(bytes, 4);
			System.Buffer.BlockCopy(Cells, 0, bytes, 8, Cells.Length * 2);
			return bytes;
		}

		/// A map from its bytes, or null if they aren't one
		public static WildMap FromBytes(byte[] bytes)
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
			ushort[] cells = new ushort[count];
			System.Buffer.BlockCopy(bytes, 8, cells, 0, count * 2);
			return new WildMap(resolution, cells);
		}

		private static WildMap _loaded;
		private static bool _tried;

		/// Humble Abode's baked map, read once and shared (null if it hasn't been baked)
		public static WildMap Load()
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

		/// Statics outlive play mode with domain reload off: read the map afresh (a new bake) each time; and after a bake
		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		public static void Reload()
		{
			_loaded = null;
			_tried = false;
		}
	}
}
