using UnityEngine;

namespace HumbleAbode
{
	/// The wild's own colours for the CC0 trees (Majeric, 2026-10-07: "review the tree colourings for things that make
	/// sense... saturated and vibrant colours would make this world pop more"). The pack's colours are pastel (leaves
	/// 0.82-0.96, every trunk the same pale pink), right for flat art, washed out under the planet's real sun and sky; and
	/// one material serves several families, so a pine had an oak's green. Each family's source colour maps to a colour
	/// that suits it; a shade of a source colour (the far stand-ins' vertex colours darken a crown's underside) maps to
	/// the same shade of its new colour; anything else is only made a little richer. The wild's copies only: Fair Weather
	/// keeps its look.
	public static class WildPalette
	{
		// The pack's source colours
		private static readonly Color Bark = C(0.96f, 0.77f, 0.73f), LeafA = C(0.82f, 0.96f, 0.74f), LeafB = C(0.73f, 0.85f, 0.65f),
			AutumnOrange = C(1, 0.79f, 0.58f), AutumnGold = C(1, 0.88f, 0.64f), BirchWhite = C(0.99f, 1, 0.98f), BirchMarks = C(0.76f, 0.76f, 0.76f),
			BirchAutumn = C(1, 0.81f, 0.76f), Blossom = C(0.96f, 0.66f, 0.78f), PalmTrunk = C(1, 0.81f, 0.77f), Apple = C(0.92f, 0.52f, 0.63f),
			OrangeFruit = C(1, 0.78f, 0.49f);

		/// (family, or "" for any; the source colour; the wild's colour), the first match wins
		private static readonly (string family, Color from, Color to)[] Table =
		{
			// Pines: dark blue-green needles on red-brown bark
			("PineTree", LeafA, C(0.13f, 0.38f, 0.24f)),
			("PineTree", Bark, C(0.36f, 0.22f, 0.15f)),
			// Birches: yellow-green leaves, white bark with dark marks
			("BirchTree", LeafA, C(0.52f, 0.72f, 0.22f)),
			("BirchTree", LeafB, C(0.40f, 0.60f, 0.18f)),
			("BirchTree_Autumn", BirchAutumn, C(0.88f, 0.58f, 0.16f)),
			("", BirchWhite, C(0.86f, 0.86f, 0.82f)),
			("", BirchMarks, C(0.22f, 0.22f, 0.22f)),
			// Willows: light, soft green
			("Willow", LeafB, C(0.47f, 0.64f, 0.24f)),
			// Palms: bright tropical green, tan trunks
			("PalmTree", LeafA, C(0.30f, 0.66f, 0.18f)),
			("PalmTree", LeafB, C(0.20f, 0.50f, 0.14f)),
			("PalmTree", PalmTrunk, C(0.62f, 0.48f, 0.30f)),
			("PalmTree", Bark, C(0.62f, 0.48f, 0.30f)),
			// Blossom: pink crowns over fresh green
			("", Blossom, C(0.96f, 0.52f, 0.72f)),
			// Fruit
			("", Apple, C(0.82f, 0.12f, 0.12f)),
			("", OrangeFruit, C(0.98f, 0.55f, 0.08f)),
			// Autumn: orange and gold
			("", AutumnOrange, C(0.90f, 0.42f, 0.10f)),
			("", AutumnGold, C(0.95f, 0.70f, 0.14f)),
			// Broadleaves (oak and beech, fruit trees, blossom's leaves): a vivid mid green and a deeper one, brown bark
			("", LeafA, C(0.36f, 0.63f, 0.20f)),
			("", LeafB, C(0.22f, 0.47f, 0.16f)),
			("", Bark, C(0.40f, 0.27f, 0.17f)),
		};

		/// A model's family: its name without the variant number ("CommonTree_3@Blossom" is "CommonTree@Blossom")
		public static string Family(string prototype)
		{
			string name = prototype;
			int at = name.IndexOf('@');
			string tag = at >= 0 ? name.Substring(at) : "";
			string body = at >= 0 ? name.Substring(0, at) : name;
			int underscore = body.LastIndexOf('_');
			if (underscore > 0 && int.TryParse(body.Substring(underscore + 1), out _))
			{
				body = body.Substring(0, underscore);
			}
			return body + tag;
		}

		/// The wild's colour for a model family's colour (a material's, or a vertex's)
		public static Color Map(string family, Color colour)
		{
			// The colour itself first, then a shade of one (the pack's second leaf colour is nearly 0.89 of its first, so
			// read as a shade it would never get its own)
			for (int pass = 0; pass < 2; pass++)
			{
				foreach ((string match, Color from, Color to) in Table)
				{
					if (match.Length > 0 && !family.StartsWith(match))
					{
						continue;
					}
					float shade = pass == 0 ? 1 : (colour.r * from.r + colour.g * from.g + colour.b * from.b) / (from.r * from.r + from.g * from.g + from.b * from.b);
					Color off = colour - from * shade;
					if (shade > 0.3f && shade < 1.2f && Mathf.Abs(off.r) + Mathf.Abs(off.g) + Mathf.Abs(off.b) < (pass == 0 ? 0.015f : 0.04f))
					{
						return new Color(Mathf.Clamp01(to.r * shade), Mathf.Clamp01(to.g * shade), Mathf.Clamp01(to.b * shade), colour.a);
					}
				}
			}
			// Not one of the trees' colours (bushes, rocks, plants are already in sensible colours): a little richer
			float grey = (colour.r + colour.g + colour.b) / 3;
			const float Richer = 1.15f;
			return new Color(Mathf.Clamp01(grey + (colour.r - grey) * Richer), Mathf.Clamp01(grey + (colour.g - grey) * Richer), Mathf.Clamp01(grey + (colour.b - grey) * Richer), colour.a);
		}

		private static Color C(float r, float g, float b) => new(r, g, b, 1);
	}
}
