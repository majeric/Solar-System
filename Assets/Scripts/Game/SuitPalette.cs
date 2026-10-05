using UnityEngine;

/// The crew's suit colours, chosen in the lobby: one hue each, made into a whole suit (panels in the hue, light plates,
/// bright trim, a dark tinted helmet), so every crewmate reads apart from across the cabin
public static class SuitPalette
{
	public static readonly string[] Names = { "Orange", "Red", "Yellow", "Green", "Teal", "Blue", "Purple", "Pink" };
	private static readonly float[] Hues = { 0.07f, 0.0f, 0.14f, 0.33f, 0.47f, 0.6f, 0.76f, 0.9f };

	public static int Count => Hues.Length;

	/// The colour that stands for the suit (its trim): the lobby's swatches and the players' rows
	public static Color Swatch(int index) => Color.HSVToRGB(Hue(index), 0.85f, 0.95f);

	/// Paints a suit in the palette's colour index (out of range: left as it is)
	public static void Apply(SuitColours suit, int index)
	{
		if (!suit || index < 0 || index >= Hues.Length)
		{
			return;
		}
		var h = Hue(index);
		suit.main = Color.HSVToRGB(h, 0.6f, 0.55f);
		suit.mainDark = Color.HSVToRGB(h, 0.55f, 0.22f);
		suit.plates = new Color(0.88f, 0.89f, 0.9f);
		suit.accent = Swatch(index);
		suit.helmet = Color.HSVToRGB(h, 0.25f, 0.14f);
		suit.Apply();
	}

	private static float Hue(int index) => Hues[Mathf.Clamp(index, 0, Hues.Length - 1)];
}
