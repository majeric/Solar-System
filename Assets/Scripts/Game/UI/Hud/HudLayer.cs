using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// One primitive drawn by HudCanvas: a line from a to b, or (fill) a filled panel with corners a and b
public struct HudSegment
{
	public Vector2 a, b;
	public Color colour;
	public float width;
	public bool fill;      // a filled panel (a, b = corners) rather than a line
}

/// A mesh of HUD primitives. HudCanvas uses two: the glow underneath (wide, soft, additive) and the crisp lines
public class HudLayer : MaskableGraphic
{
	public List<HudSegment> segments;
	public bool glow;
	public float glowRadius;
	public float glowStrength;

	protected override void OnPopulateMesh(VertexHelper vh)
	{
		vh.Clear();
		if (segments == null)
		{
			return;
		}

		foreach (var s in segments)
		{
			if (s.fill)
			{
				if (!glow)
				{
					AddQuad(vh, s.a, new Vector2(s.b.x, s.a.y), s.b, new Vector2(s.a.x, s.b.y), s.colour, 1e6f);
				}

				continue;
			}

			var direction = s.b - s.a;
			if (direction.sqrMagnitude < 1e-6f)
			{
				continue;
			}

			direction.Normalize();
			var normal = new Vector2(-direction.y, direction.x);
			// Core: half the line width plus a pixel for antialiasing. Glow: much wider, and extended past the ends
			var half = glow ? s.width * 0.5f + glowRadius : s.width * 0.5f + 1;
			var extend = glow ? direction * glowRadius * 0.5f : Vector2.zero;
			var colour = glow ? new Color(s.colour.r, s.colour.g, s.colour.b, s.colour.a * glowStrength) : s.colour;
			AddQuad(vh, s.a - extend - normal * half, s.b + extend - normal * half, s.b + extend + normal * half,
				s.a - extend + normal * half, colour, half);
		}
	}

	private static void AddQuad(VertexHelper vh, Vector2 p0, Vector2 p1, Vector2 p2, Vector2 p3, Color colour, float halfWidth)
	{
		var start = vh.currentVertCount;
		vh.AddVert(p0, colour, new Vector4(halfWidth, 0));
		vh.AddVert(p1, colour, new Vector4(halfWidth, 0));
		vh.AddVert(p2, colour, new Vector4(halfWidth, 1));
		vh.AddVert(p3, colour, new Vector4(halfWidth, 1));
		vh.AddTriangle(start, start + 1, start + 2);
		vh.AddTriangle(start, start + 2, start + 3);
	}
}
