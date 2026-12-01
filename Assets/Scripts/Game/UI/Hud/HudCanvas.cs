using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

/// Immediate-mode drawing for the HUD, on a UI Toolkit panel: each frame the HUD calls Begin, draws lines, panels and
/// text in canvas coordinates (a 1920x1080 reference screen scaled to the screen's height, origin bottom-left, y up),
/// then End. The lines and panels are queued and painted in one pass by a HudSurface (Painter2D); the text is a pool
/// of absolutely positioned Labels, reused from frame to frame and hidden when not needed.
///
/// Every line is stroked three times: two wide, faint strokes for the glow and a crisp one on top, so the HUD blooms
/// on its own (it is drawn after the game's post-processing, which never reaches it). Text glows with a USS
/// text-shadow (Hud.uss).
public class HudCanvas : MonoBehaviour
{
	public const float ReferenceHeight = GamePanels.ReferenceHeight;
	private const string UxmlResource = "Game/Hud";
	private const int SortingOrder = 10;   // under the prompts (50) and the frontend (100)

	[Header("Glow (the HUD's bloom)")]
	[Tooltip("How far the glow spreads either side of a line, in reference pixels")]
	public float glowRadius = 7;
	[Tooltip("Brightness of the glow relative to the line")]
	[Range(0, 2)] public float glowStrength = 0.55f;

	private enum Kind : byte
	{
		Line,
		Fill,
		Arc
	}

	/// One queued primitive. Line: a to b. Fill: a rectangle with corners a and b. Arc: centre a, radius b.x
	private struct Primitive
	{
		public Kind kind;
		public Vector2 a, b;
		public Color colour;
		public float width;
		public float from, to;   // arc angles, degrees, anticlockwise in canvas space
		public int segments;
	}

	/// A pooled label and what it shows now, so a style is only written when it changes
	private sealed class HudLabel
	{
		public Label label;
		public bool shown;
		public string text;
		public float size = -1;
		public Color colour = Color.clear;
		public TextAnchor anchor = (TextAnchor)(-1);
		public Vector2 position = new(float.NaN, float.NaN);
	}

	private readonly List<Primitive> _primitives = new();
	private readonly List<HudLabel> _labels = new();
	private int _labelsUsed;
	private int _paintedLast;
	private UIDocument _document;
	private HudSurface _surface;
	private VisualElement _textLayer;
	private float _height = ReferenceHeight;
	private bool _live;

	/// The HUD's canvas object, "HUD Canvas" (the frontend hides the HUD by deactivating it), under the given parent
	public static HudCanvas Create(Transform parent)
	{
		GameObject go = new GameObject("HUD Canvas");
		go.SetActive(false);
		go.transform.SetParent(parent, false);
		HudCanvas canvas = go.AddComponent<HudCanvas>();
		canvas._document = GamePanels.AddDocument(go, GamePanels.Create("HUD Panel Settings", SortingOrder), UxmlResource);
		go.SetActive(true);
		return canvas;
	}

	/// Screen pixels per canvas unit; screen positions divide by it to get canvas positions
	public float ScaleFactor => Screen.height / Size.y;

	/// The canvas in reference pixels: the panel's own size once laid out, else what the panel's scaling will give
	public Vector2 Size
	{
		get
		{
			IPanel panel = _surface != null ? _surface.panel : null;
			if (panel != null)
			{
				Vector2 size = panel.visualTree.layout.size;
				if (size.x > 0 && size.y > 0)
				{
					return size;
				}
			}

			float scale = Mathf.Max(Screen.height, 1) / ReferenceHeight;
			return new Vector2(Screen.width / scale, Screen.height / scale);
		}
	}

	// ---------------------------------------------------------------- frame
	public void Begin()
	{
		_primitives.Clear();
		_labelsUsed = 0;
		_live = isActiveAndEnabled && Bind();
		_height = Size.y;
	}

	public void End()
	{
		if (!_live)
		{
			return;
		}

		// Repaint when there is something to draw, or something drawn last frame to clear
		if (_primitives.Count > 0 || _paintedLast > 0)
		{
			_surface.MarkDirtyRepaint();
		}

		_paintedLast = _primitives.Count;
		for (int i = _labelsUsed; i < _labels.Count; i++)
		{
			HudLabel l = _labels[i];
			if (l.shown)
			{
				l.shown = false;
				l.label.style.display = DisplayStyle.None;
			}
		}
	}

	/// Finds the surface and the text layer in the document, again whenever the document has rebuilt its tree (a
	/// UIDocument rebuilds it each time it is enabled, e.g. when the frontend shows the HUD again)
	private bool Bind()
	{
		if (_surface != null && _surface.panel != null)
		{
			return true;
		}

		VisualElement root = _document ? _document.rootVisualElement : null;
		if (root == null || root.panel == null)
		{
			return false;
		}

		root.pickingMode = PickingMode.Ignore;
		_surface = root.Q<HudSurface>();
		if (_surface == null)
		{
			_surface = new HudSurface();
			root.Insert(0, _surface);
		}

		_surface.source = this;

		_textLayer = root.Q("hud-text");
		if (_textLayer == null)
		{
			_textLayer = new VisualElement { name = "hud-text", pickingMode = PickingMode.Ignore };
			root.Add(_textLayer);
		}

		_textLayer.style.position = Position.Absolute;
		_textLayer.style.left = 0;
		_textLayer.style.top = 0;
		_textLayer.style.right = 0;
		_textLayer.style.bottom = 0;
		_labels.Clear();   // any from before belonged to the old tree
		_paintedLast = 1;  // clear whatever the new surface might show
		return true;
	}

	/// World point to canvas position; false if behind the camera
	public bool WorldToCanvas(Camera cam, Vector3 world, out Vector2 canvasPos)
	{
		Vector3 screen = cam.WorldToScreenPoint(world);
		canvasPos = new Vector2(screen.x, screen.y) / ScaleFactor;
		return screen.z > 0;
	}

	// ---------------------------------------------------------------- primitives
	public void Line(Vector2 a, Vector2 b, Color colour, float width = 1.5f)
	{
		_primitives.Add(new Primitive { kind = Kind.Line, a = a, b = b, colour = colour, width = width });
	}

	public void Fill(Rect r, Color colour)
	{
		_primitives.Add(new Primitive { kind = Kind.Fill, a = r.min, b = r.max, colour = colour });
	}

	public void Box(Rect r, Color colour, float width = 1.2f)
	{
		Line(new Vector2(r.xMin, r.yMin), new Vector2(r.xMax, r.yMin), colour, width);
		Line(new Vector2(r.xMax, r.yMin), new Vector2(r.xMax, r.yMax), colour, width);
		Line(new Vector2(r.xMax, r.yMax), new Vector2(r.xMin, r.yMax), colour, width);
		Line(new Vector2(r.xMin, r.yMax), new Vector2(r.xMin, r.yMin), colour, width);
	}

	/// A panel: faint fill, thin outline
	public void Panel(Rect r, Color colour)
	{
		// Smoked glass: a dark backing so text reads over bright scenes, then a faint tint of the HUD colour
		Fill(r, new Color(0.02f, 0.05f, 0.06f, 0.45f));
		Fill(r, new Color(colour.r, colour.g, colour.b, 0.06f));
		Box(r, new Color(colour.r, colour.g, colour.b, colour.a * 0.45f), 1);
	}

	/// Four corner brackets around a rectangle
	public void Brackets(Rect r, float length, Color colour, float width = 1.5f)
	{
		length = Mathf.Min(length, r.width * 0.5f, r.height * 0.5f);
		Line(new Vector2(r.xMin, r.yMin + length), new Vector2(r.xMin, r.yMin), colour, width);
		Line(new Vector2(r.xMin, r.yMin), new Vector2(r.xMin + length, r.yMin), colour, width);
		Line(new Vector2(r.xMax - length, r.yMin), new Vector2(r.xMax, r.yMin), colour, width);
		Line(new Vector2(r.xMax, r.yMin), new Vector2(r.xMax, r.yMin + length), colour, width);
		Line(new Vector2(r.xMax, r.yMax - length), new Vector2(r.xMax, r.yMax), colour, width);
		Line(new Vector2(r.xMax, r.yMax), new Vector2(r.xMax - length, r.yMax), colour, width);
		Line(new Vector2(r.xMin + length, r.yMax), new Vector2(r.xMin, r.yMax), colour, width);
		Line(new Vector2(r.xMin, r.yMax), new Vector2(r.xMin, r.yMax - length), colour, width);
	}

	public void Arc(Vector2 centre, float radius, float fromDegrees, float toDegrees, Color colour, float width = 1.5f, int segments = 32)
	{
		_primitives.Add(new Primitive
		{
			kind = Kind.Arc, a = centre, b = new Vector2(radius, 0), from = fromDegrees, to = toDegrees, colour = colour,
			width = width, segments = Mathf.Max(1, segments)
		});
	}

	public void Circle(Vector2 centre, float radius, Color colour, float width = 1.5f)
	{
		Arc(centre, radius, 0, 360, colour, width, Mathf.Clamp((int)(radius * 0.8f), 12, 64));
	}

	/// A key cap: the key's name in a small outlined box, and what it does after it; its left edge at the position, its
	/// middle at the position's height. Returns how wide it all is
	public float KeyCap(Vector2 position, string key, string action, Color colour, float size = HudLayout.Caption)
	{
		float keyWidth = KeyWidth(key, size);
		Rect cap = new Rect(position.x, position.y - size * 0.8f, keyWidth, size * 1.6f);
		Fill(cap, new Color(colour.r, colour.g, colour.b, 0.1f));
		Box(cap, new Color(colour.r, colour.g, colour.b, colour.a * 0.7f), 1);
		Text(new Vector2(cap.center.x, position.y), key, size, colour, TextAnchor.MiddleCenter);
		if (!string.IsNullOrEmpty(action))
		{
			Text(new Vector2(cap.xMax + 6, position.y), action, size, colour, TextAnchor.MiddleLeft);
		}
		return KeyCapWidth(key, action, size);
	}

	/// How wide a key cap and its action are (KeyCap), to place one by its right edge
	public static float KeyCapWidth(string key, string action, float size = HudLayout.Caption)
	{
		return KeyWidth(key, size) + (string.IsNullOrEmpty(action) ? 0 : 6 + action.Length * size * 0.56f);
	}

	private static float KeyWidth(string key, float size) => Mathf.Max(size * 1.7f, key.Length * size * 0.6f + 10);

	/// How wide every label's box is (wider than any line the HUD writes)
	private const float LabelBox = 2400;

	/// Text at a canvas position; the anchor says which point of the text sits there
	public void Text(Vector2 position, string text, float size, Color colour, TextAnchor anchor = TextAnchor.LowerLeft)
	{
		if (!_live)
		{
			return;
		}

		HudLabel l = NextLabel();
		IStyle style = l.label.style;
		if (!l.shown)
		{
			l.shown = true;
			style.display = DisplayStyle.Flex;
		}

		if (!string.Equals(l.text, text))
		{
			l.text = text;
			l.label.text = text;
		}

		if (!Mathf.Approximately(l.size, size))
		{
			l.size = size;
			style.fontSize = size;
		}

		if (l.colour != colour)
		{
			l.colour = colour;
			style.color = colour;
		}

		// Which point of the text sits at the position. Across: the label is a fixed box LabelBox wide, placed so the
		// position is its left edge, middle or right edge, and the text aligned within it (a box sized to its text and
		// pulled back by half its width was squeezed by the screen's edge, so a long centred line sat off centre).
		// Up and down: shifted by a fraction of its own height
		int column = (int)anchor % 3;   // left, centre, right
		if (l.anchor != anchor)
		{
			l.anchor = anchor;
			int row = (int)anchor / 3;      // upper, middle, lower
			style.width = LabelBox;
			style.translate = new Translate(0, Length.Percent(-50 * row));
			style.unityTextAlign = anchor;
		}

		// Canvas y runs up from the bottom; the panel's runs down from the top
		Vector2 at = new Vector2(position.x - column * LabelBox * 0.5f, _height - position.y);
		if (l.position != at)
		{
			l.position = at;
			style.left = at.x;
			style.top = at.y;
		}
	}

	private HudLabel NextLabel()
	{
		if (_labelsUsed == _labels.Count)
		{
			Label label = new Label { pickingMode = PickingMode.Ignore };
			label.AddToClassList("hud-label");
			label.style.position = Position.Absolute;
			label.style.whiteSpace = WhiteSpace.NoWrap;
			_textLayer.Add(label);
			_labels.Add(new HudLabel { label = label, shown = true });
		}

		return _labels[_labelsUsed++];
	}

	// ---------------------------------------------------------------- painting (called by HudSurface)
	internal void Paint(MeshGenerationContext context)
	{
		if (_primitives.Count == 0)
		{
			return;
		}

		Painter2D painter = context.painter2D;

		painter.lineJoin = LineJoin.Round;
		painter.lineCap = LineCap.Round;

		// The glow: two faint, wide strokes under every line, the wider fainter
		if (glowStrength > 0 && glowRadius > 0)
		{
			StrokePass(context, painter, glowRadius * 2, glowStrength * 0.16f, false);
			StrokePass(context, painter, glowRadius, glowStrength * 0.3f, false);
		}

		// Then the panels' fills and the crisp lines, in the order they were drawn
		StrokePass(context, painter, 0, 1, true);
	}

	/// Strokes every line and arc, widened and faded for the glow. Consecutive primitives of one colour and width go in
	/// one path, and a line starting where the last ended continues it (so a bracket's corner is joined, not capped).
	/// The core pass also fills the panels, in order.
	private void StrokePass(MeshGenerationContext context, Painter2D painter, float extraWidth, float alphaScale, bool core)
	{
		bool open = false;
		Color colour = Color.clear;
		float width = 0f;
		Vector2 last = new Vector2(float.NaN, float.NaN);
		for (int i = 0; i < _primitives.Count; i++)
		{
			Primitive p = _primitives[i];
			if (p.kind == Kind.Fill)
			{
				if (!core)
				{
					continue;
				}

				if (open)
				{
					painter.Stroke();
					open = false;
				}

				FillRect(context, p);
				continue;
			}

			if (p.kind == Kind.Line && (p.b - p.a).sqrMagnitude < 1e-6f)
			{
				continue;
			}

			Color c = p.colour;
			c.a *= alphaScale;
			float w = p.width + extraWidth;
			if (!open || c != colour || !Mathf.Approximately(w, width))
			{
				if (open)
				{
					painter.Stroke();
				}

				painter.strokeColor = c;
				painter.lineWidth = w;
				painter.BeginPath();
				open = true;
				colour = c;
				width = w;
				last = new Vector2(float.NaN, float.NaN);
			}

			if (p.kind == Kind.Line)
			{
				Vector2 a = Flip(p.a);
				if (a != last)
				{
					painter.MoveTo(a);
				}

				last = Flip(p.b);
				painter.LineTo(last);
			}
			else
			{
				for (int s = 0; s <= p.segments; s++)
				{
					float angle = Mathf.Lerp(p.from, p.to, s / (float)p.segments) * Mathf.Deg2Rad;
					Vector2 point = Flip(p.a + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * p.b.x);
					if (s == 0 && point != last)
					{
						painter.MoveTo(point);
					}
					else
					{
						painter.LineTo(point);
					}

					last = point;
				}
			}
		}

		if (open)
		{
			painter.Stroke();
		}
	}

	private static readonly ushort[] QuadIndices = { 0, 1, 2, 2, 3, 0 };

	/// A panel's fill as two triangles of its own. Through the painter's Fill each rectangle went to the shape
	/// tessellator, every frame: about 4.6 ms of a 22 ms frame in the shuttle's seat (profiled 2026-11-30)
	private void FillRect(MeshGenerationContext context, Primitive p)
	{
		Vector2 a = Flip(p.a);
		Vector2 b = Flip(p.b);
		float left = Mathf.Min(a.x, b.x), right = Mathf.Max(a.x, b.x);
		float top = Mathf.Min(a.y, b.y), bottom = Mathf.Max(a.y, b.y);
		if (right - left <= 0 || bottom - top <= 0)
		{
			return;
		}
		Color32 tint = p.colour;
		MeshWriteData mesh = context.Allocate(4, 6);
		mesh.SetNextVertex(new Vertex { position = new Vector3(left, top, Vertex.nearZ), tint = tint });
		mesh.SetNextVertex(new Vertex { position = new Vector3(right, top, Vertex.nearZ), tint = tint });
		mesh.SetNextVertex(new Vertex { position = new Vector3(right, bottom, Vertex.nearZ), tint = tint });
		mesh.SetNextVertex(new Vertex { position = new Vector3(left, bottom, Vertex.nearZ), tint = tint });
		mesh.SetAllIndices(QuadIndices);
	}

	/// Canvas (y up from the bottom) to panel (y down from the top)
	private Vector2 Flip(Vector2 p)
	{
		return new Vector2(p.x, _height - p.y);
	}
}
