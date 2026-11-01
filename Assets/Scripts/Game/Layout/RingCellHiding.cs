using System;
using System.Collections.Generic;
using FairWeather;
using UnityEngine;

namespace Layout
{
	/// The ring's ground as LayoutCellGround needs it, the ring's equal of PlanetRenderTiles.HideCells: the terrain's own
	/// triangles of the cells the fine ground covers clipped away (FairWeather/Terrain works out each pixel's triangle from
	/// its s and a, as StripGrid.Locate does, so every level of detail cuts alike), and a material for the fine meshes that
	/// paints them from the same 2 m grids as the terrain, so the two can't differ where they meet.
	///
	/// The terrain's material is replaced when the terrain is disabled or rebuilt whole, so make a new one then
	public sealed class RingCellHiding : IDisposable
	{
		private const string FineKeyword = "RING_FINE_GROUND";

		private static readonly int CellsId = Shader.PropertyToID("_RingCells");
		private static readonly int HiddenId = Shader.PropertyToID("_RingHidden");
		private static readonly int CellCountId = Shader.PropertyToID("_RingCellCount");
		private static readonly int HidingId = Shader.PropertyToID("_RingHiding");
		private static readonly int GridId = Shader.PropertyToID("_RingGrid");
		private static readonly int PaintId = Shader.PropertyToID("_RingPaint");
		private static readonly int KindId = Shader.PropertyToID("_RingKind");

		private readonly Material terrain;
		private readonly StripGrid grid;
		private Texture2D cellOf, hidden, paint, kind;
		private byte[] flags;

		/// For the fine meshes: vertices in the terrain's frame, TEXCOORD0 (s, a, h, 0), and the terrain's normals (made
		/// from the height grid, as FairWeatherTerrain does), or the steep-ground colouring will differ
		public Material FineMaterial { get; }

		/// host: the ring's terrain, with its grids. grid: the lattice its triangles are numbered on
		public RingCellHiding(FairWeatherTerrain host, StripGrid grid)
		{
			this.grid = grid;
			terrain = host.GroundMaterial;
			Vector4 chart = new Vector4(grid.Space.Length, grid.Space.HalfWidth, grid.CellsAlong, grid.CellsAcross);
			terrain.SetVector(GridId, chart);
			terrain.SetFloat(HidingId, 0);
			paint = CornerTexture(host.colourGrid, "Ring Ground Paint");
			kind = CornerTexture(host.groundGrid, "Ring Ground Kind");
			FineMaterial = new Material(terrain) { name = "Ring Fine Ground", hideFlags = HideFlags.DontSave };
			FineMaterial.EnableKeyword(FineKeyword);
			FineMaterial.SetVector(GridId, chart);
			FineMaterial.SetTexture(PaintId, paint);
			FineMaterial.SetTexture(KindId, kind);
		}

		/// Which cell each lattice triangle is in (triangle 2n and 2n + 1 of square n, StripGrid.Corners; below 0: none),
		/// held in a texture two wide to the square, a number for a texel
		public void Label(int[] triangleCell, int cellCount)
		{
			int across = grid.CellsAcross;
			int width = 2 * grid.CellsAlong;
			ushort[] numbers = new ushort[width * across];
			for (int t = 0; t < triangleCell.Length; t++)
			{
				int square = t / 2;
				int texel = square % across * width + square / across * 2 + t % 2;
				numbers[texel] = (ushort)(triangleCell[t] + 1);
			}

			Release(ref cellOf);
			cellOf = new Texture2D(width, across, TextureFormat.R16, false, true)
			{
				name = "Ring Ground Cells", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave,
			};
			cellOf.SetPixelData(numbers, 0);
			cellOf.Apply(false, true);

			Release(ref hidden);
			hidden = new Texture2D(cellCount, 1, TextureFormat.R8, false, true)
			{
				name = "Ring Hidden Cells", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave,
			};
			flags = new byte[cellCount];
			terrain.SetTexture(CellsId, cellOf);
			terrain.SetTexture(HiddenId, hidden);
			terrain.SetFloat(CellCountId, cellCount);
			Hide(Array.Empty<int>());
		}

		/// The cells to hide from now on, replacing those hidden before
		public void Hide(IEnumerable<int> cells)
		{
			Array.Clear(flags, 0, flags.Length);
			bool any = false;
			foreach (int cell in cells)
			{
				flags[cell] = 255;
				any = true;
			}
			hidden.LoadRawTextureData(flags);
			hidden.Apply(false);
			terrain.SetFloat(HidingId, any ? 1 : 0);
		}

		public void Dispose()
		{
			terrain.SetFloat(HidingId, 0);
			Release(ref cellOf);
			Release(ref hidden);
			Release(ref paint);
			Release(ref kind);
			UnityEngine.Object.Destroy(FineMaterial);
		}

		/// A grid of packed colours as a texture with a texel to a corner, read at the corners by the fine meshes' vertices
		/// so that they get exactly what the terrain's vertices hold, repeating round the ring
		private Texture2D CornerTexture(TextAsset source, string label)
		{
			int width = grid.CellsAlong, height = grid.CellsAcross + 1;
			Color32[] corners = new Color32[width * height];
			RingGrid field = source ? RingGrid.Load(grid.Space, source.bytes) : null;
			if (field != null)
			{
				for (int chunk = 0; chunk < grid.Space.Chunks; chunk++)
				{
					for (int i = 0; i < RingGrid.CellsAlong; i++)
					{
						for (int j = 0; j < RingGrid.VertsAcross; j++)
						{
							corners[j * width + chunk * RingGrid.CellsAlong + i] = RingGrid.UnpackColour(field.Get(chunk, i, j));
						}
					}
				}
			}
			Texture2D texture = new Texture2D(width, height, TextureFormat.RGBA32, false, true)
			{
				name = label, filterMode = FilterMode.Bilinear, wrapModeU = TextureWrapMode.Repeat, wrapModeV = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave,
			};
			texture.SetPixels32(corners);
			texture.Apply(false, true);
			return texture;
		}

		private static void Release(ref Texture2D texture)
		{
			if (texture)
			{
				UnityEngine.Object.Destroy(texture);
			}
			texture = null;
		}
	}
}
