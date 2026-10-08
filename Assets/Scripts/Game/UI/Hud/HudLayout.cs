using UnityEngine;

/// The HUD's layout in one place (Majeric's HUD pass, 2026-10-07: "it's getting really cluttered and messy"): three
/// text sizes, two column lines and the fixed slots on them, on HudCanvas's 1920x1080 reference (origin bottom left, y
/// up). The HUD and the nav ball take their places and sizes from here, so panels can't grow into each other. See
/// docs/hud-ux.html for what goes in each slot in each context.
public static class HudLayout
{
	// ---- the three text sizes
	/// The numbers by the reticle (speed, height, the target's distance)
	public const float Big = 28;
	/// Panel titles and names (16), and rows (15): one tier
	public const float Title = 16;
	public const float Row = 15;
	/// Captions, key caps, labels on the view, the compass's scale
	public const float Caption = 13;

	// ---- the columns: panels start this far in from the left edge and end this far in from the right
	public const float Column = 130;
	public const float PanelWidth = 290;
	public const float RowHeight = 24;

	// ---- the slots
	/// The left card (the target, or on foot the place) and the right context slot (a dock's approach, the docking
	/// panel) have their tops this far above the middle of the view
	public const float SlotTop = 190;
	/// The context slot's width
	public const float ContextWidth = 340;
	/// The readout boxes by the reticle: their inner edges this far from the middle, this wide and tall
	public const float BoxGap = 130;
	public const float BoxWidth = 190;
	public const float BoxHeight = 74;
	/// The status bars: the first this far under the top, each next one this much lower
	public const float BarsFromTop = 60;
	public const float BarStep = 34;
	/// The compass's line, this far under the top
	public const float CompassFromTop = 70;
	/// The lights' row (bottom left) and the message bar (bottom centre), this high over the bottom
	public const float LightsY = 62;
	public const float MessageY = 80;

	/// The right column's line: where right-hand panels and the nav ball end
	public static float Right(Vector2 size) => size.x - Column;

	/// The top of the left card and the right context slot
	public static float SlotTopY(Vector2 size) => size.y * 0.5f + SlotTop;
}
