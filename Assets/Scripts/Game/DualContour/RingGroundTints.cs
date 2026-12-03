using System.Threading.Tasks;
using Layout;
using UnityEngine;

namespace DualContour
{
	/// Each of the ring's cells its own ground tint, for Celestial/Ring Contoured (Majeric, 2026-12-03: a patchwork where people
	/// live and work): a texel every Spacing metres of the floor, holding its cell's tint as a multiplier halved, so 0.5 leaves
	/// the ground's colour as it is. The tint comes from what the cell is used for, and a little of its own on top, stronger
	/// where people farm and build and all but even in the woods and the wild. Read from the land use, never from the old
	/// floor's painted grids
	public sealed class RingGroundTints
	{
		/// The floor's metres a texel
		public const float Spacing = 2;

		public readonly int Along, Across;
		public readonly float Length, HalfWidth;
		public readonly Color32[] Texels;

		/// The texel at i along and j across stands for the cell under its middle, ((i + 0.5) and (j + 0.5) texels in)
		public RingGroundTints(FairWeather.RingStrip space, WorldCells cells, WorldLandUse landUse)
		{
			Length = space.Length;
			HalfWidth = space.HalfWidth;
			Along = Mathf.CeilToInt(Length / Spacing);
			Across = Mathf.CeilToInt(2 * HalfWidth / Spacing);
			Texels = new Color32[Along * Across];
			Color32[] byCell = new Color32[cells.Count];
			for (int cell = 0; cell < cells.Count; cell++)
			{
				byCell[cell] = Packed(Tint(landUse != null && cell < landUse.Uses.Length ? landUse.Uses[cell] : LandUse.Wild, cell));
			}
			float stepAlong = Length / Along, stepAcross = 2 * HalfWidth / Across;
			Parallel.For(0, Across, j =>
			{
				float a = -HalfWidth + (j + 0.5f) * stepAcross;
				for (int i = 0; i < Along; i++)
				{
					int cell = cells.CellAt(space.ToLocal((i + 0.5f) * stepAlong, a, 0));
					Texels[j * Along + i] = cell >= 0 && cell < byCell.Length ? byCell[cell] : new Color32(128, 128, 128, 255);
				}
			});
		}

		/// The texture, filtered so a cell's edge softens over a texel, repeating round the ring
		public Texture2D Texture()
		{
			Texture2D texture = new Texture2D(Along, Across, TextureFormat.RGBA32, false, true)
			{
				name = "Ring Ground Cell Tints", filterMode = FilterMode.Bilinear, wrapModeU = TextureWrapMode.Repeat, wrapModeV = TextureWrapMode.Clamp,
				hideFlags = HideFlags.DontSave,
			};
			texture.SetPixels32(Texels);
			texture.Apply(false, true);
			return texture;
		}

		/// A cell's tint: its use's colour and how strongly it shows, varied a little by the cell itself
		public static Vector3 Tint(LandUse use, int cell)
		{
			Vector3 colour;
			float strength;
			float pick = Hash(cell, 1);
			switch (use)
			{
				case LandUse.Settlement:
					colour = new Vector3(1.07f, 1.04f, 0.9f);
					strength = 0.8f;
					break;
				case LandUse.Gardens:
					colour = pick < 0.5f ? new Vector3(0.93f, 1.07f, 0.88f) : new Vector3(1.05f, 1.03f, 0.86f);
					strength = 0.9f;
					break;
				case LandUse.Fields:
					// (the patchwork: ripe gold, fresh green and turned brown-green, one to a cell)
					colour = pick < 0.34f ? new Vector3(1.16f, 1.06f, 0.74f) : pick < 0.67f ? new Vector3(0.9f, 1.1f, 0.86f) : new Vector3(1.04f, 0.94f, 0.82f);
					strength = 1;
					break;
				case LandUse.Orchards:
					colour = new Vector3(0.94f, 1.04f, 0.9f);
					strength = 0.7f;
					break;
				case LandUse.Terraces:
					colour = new Vector3(1.04f, 1.03f, 0.88f);
					strength = 0.7f;
					break;
				case LandUse.Pasture:
					colour = pick < 0.5f ? new Vector3(0.96f, 1.06f, 0.94f) : new Vector3(1.02f, 1.05f, 0.9f);
					strength = 0.7f;
					break;
				case LandUse.Meadow:
					colour = new Vector3(1.06f, 1.05f, 0.88f);
					strength = 0.6f;
					break;
				case LandUse.EnergyGardens:
					colour = new Vector3(0.98f, 1.03f, 0.96f);
					strength = 0.6f;
					break;
				case LandUse.RoughPasture:
					colour = new Vector3(1.02f, 1, 0.92f);
					strength = 0.4f;
					break;
				case LandUse.Woodland:
					colour = new Vector3(0.92f, 0.98f, 0.92f);
					strength = 0.25f;
					break;
				default:
					colour = Vector3.one;
					strength = 0.15f;
					break;
			}
			// (each cell a shade of its own: lighter or darker, and a touch warmer or cooler)
			float shade = 1 + (Hash(cell, 2) - 0.5f) * 0.12f;
			float warm = (Hash(cell, 3) - 0.5f) * 0.06f;
			colour = new Vector3(colour.x * shade * (1 + warm), colour.y * shade, colour.z * shade * (1 - warm));
			return Vector3.Lerp(Vector3.one, colour, strength);
		}

		/// A multiplier halved into a texel
		private static Color32 Packed(Vector3 tint)
		{
			return new Color32((byte)Mathf.Clamp(Mathf.RoundToInt(tint.x * 127.5f), 0, 255), (byte)Mathf.Clamp(Mathf.RoundToInt(tint.y * 127.5f), 0, 255),
				(byte)Mathf.Clamp(Mathf.RoundToInt(tint.z * 127.5f), 0, 255), 255);
		}

		private static float Hash(int cell, int salt)
		{
			unchecked
			{
				uint h = (uint)cell * 747796405u + (uint)salt * 2891336453u;
				h ^= h >> 16;
				h *= 2246822519u;
				h ^= h >> 13;
				return (h & 0xffffff) / (float)0x1000000;
			}
		}
	}
}
