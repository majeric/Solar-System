using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// Immediate-mode drawing for the HUD: each frame the HUD calls Begin, draws lines, panels and text in canvas
/// coordinates (a 1920x1080 reference screen, origin bottom-left), then End. Lines are drawn twice: a crisp core and,
/// underneath it, a wide soft glow added as light, so the HUD blooms on its own (it is drawn after the game's
/// post-processing, which never reaches it). Text glows the same way through TextMeshPro's glow.
public class HudCanvas : MonoBehaviour
{
	public const float ReferenceHeight = 1080;

	public Shader lineShader;

	[Header("Glow (the HUD's bloom)")]
	[Tooltip("How far the glow spreads either side of a line, in reference pixels")]
	public float glowRadius = 7;
	[Tooltip("Brightness of the glow relative to the line")]
	[Range(0, 2)] public float glowStrength = 0.55f;
	[Tooltip("Glow around text")]
	[Range(0, 1)] public float textGlow = 0.35f;

	private readonly List<HudSegment> _segments = new();
	private readonly List<TextMeshProUGUI> _texts = new();
	private int _textsUsed;
	private Canvas _canvas;
	private HudLayer _glowLayer;
	private HudLayer _coreLayer;
	private RectTransform _textRoot;
	private Material _textMaterial;

	/// Canvas units per screen pixel is 1 / ScaleFactor; screen positions divide by it to get canvas positions
	public float ScaleFactor => _canvas ? _canvas.scaleFactor : 1;

	public Vector2 Size => new(Screen.width / ScaleFactor, Screen.height / ScaleFactor);

	private void Awake()
	{
		_canvas = gameObject.AddComponent<Canvas>();
		_canvas.renderMode = RenderMode.ScreenSpaceOverlay;
		_canvas.sortingOrder = 50;
		var scaler = gameObject.AddComponent<CanvasScaler>();
		scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
		scaler.referenceResolution = new Vector2(1920, ReferenceHeight);
		scaler.matchWidthOrHeight = 1;

		var shader = lineShader ? lineShader : Shader.Find("UI/Hud Line");
		var glowMaterial = new Material(shader) { hideFlags = HideFlags.DontSave };
		glowMaterial.SetFloat("_Mode", 1);
		glowMaterial.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.One);
		glowMaterial.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
		var coreMaterial = new Material(shader) { hideFlags = HideFlags.DontSave };

		_glowLayer = MakeLayer("Glow", glowMaterial, true);
		_coreLayer = MakeLayer("Lines", coreMaterial, false);
		_textRoot = new GameObject("Text", typeof(RectTransform)).GetComponent<RectTransform>();
		Stretch(_textRoot);
	}

	private HudLayer MakeLayer(string layerName, Material material, bool glow)
	{
		var go = new GameObject(layerName, typeof(RectTransform), typeof(CanvasRenderer));
		Stretch(go.GetComponent<RectTransform>());
		var layer = go.AddComponent<HudLayer>();
		layer.material = material;
		layer.raycastTarget = false;
		layer.segments = _segments;
		layer.glow = glow;
		return layer;
	}

	private void Stretch(RectTransform rt)
	{
		rt.SetParent(transform, false);
		rt.anchorMin = Vector2.zero;
		rt.anchorMax = Vector2.zero;
		rt.pivot = Vector2.zero;
		rt.anchoredPosition = Vector2.zero;
		rt.sizeDelta = Vector2.zero;
	}

	// ---------------------------------------------------------------- frame
	public void Begin()
	{
		_segments.Clear();
		_textsUsed = 0;
	}

	public void End()
	{
		_glowLayer.glowRadius = glowRadius;
		_glowLayer.glowStrength = glowStrength;
		_glowLayer.SetVerticesDirty();
		_coreLayer.SetVerticesDirty();
		for (var i = _textsUsed; i < _texts.Count; i++)
		{
			if (_texts[i].enabled)
			{
				_texts[i].enabled = false;
			}
		}
	}

	/// World point to canvas position; false if behind the camera
	public bool WorldToCanvas(Camera cam, Vector3 world, out Vector2 canvasPos)
	{
		var screen = cam.WorldToScreenPoint(world);
		canvasPos = new Vector2(screen.x, screen.y) / ScaleFactor;
		return screen.z > 0;
	}

	// ---------------------------------------------------------------- primitives
	public void Line(Vector2 a, Vector2 b, Color colour, float width = 1.5f)
	{
		_segments.Add(new HudSegment { a = a, b = b, colour = colour, width = width });
	}

	public void Fill(Rect r, Color colour)
	{
		_segments.Add(new HudSegment { a = r.min, b = r.max, colour = colour, fill = true });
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
		var previous = Vector2.zero;
		for (var i = 0; i <= segments; i++)
		{
			var a = Mathf.Lerp(fromDegrees, toDegrees, i / (float)segments) * Mathf.Deg2Rad;
			var p = centre + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius;
			if (i > 0)
			{
				Line(previous, p, colour, width);
			}

			previous = p;
		}
	}

	public void Circle(Vector2 centre, float radius, Color colour, float width = 1.5f)
	{
		Arc(centre, radius, 0, 360, colour, width, Mathf.Clamp((int)(radius * 0.8f), 12, 64));
	}

	/// Text at a canvas position; alignment says which point of the text sits there
	public void Text(Vector2 position, string text, float size, Color colour, TextAlignmentOptions alignment = TextAlignmentOptions.BottomLeft)
	{
		var label = NextText();
		label.text = text;
		label.fontSize = size;
		label.color = colour;
		label.alignment = alignment;
		var rt = label.rectTransform;
		rt.pivot = alignment switch
		{
			TextAlignmentOptions.Bottom => new Vector2(0.5f, 0),
			TextAlignmentOptions.BottomRight => new Vector2(1, 0),
			TextAlignmentOptions.Center => new Vector2(0.5f, 0.5f),
			TextAlignmentOptions.Left => new Vector2(0, 0.5f),
			TextAlignmentOptions.Right => new Vector2(1, 0.5f),
			TextAlignmentOptions.Top => new Vector2(0.5f, 1),
			TextAlignmentOptions.TopLeft => new Vector2(0, 1),
			TextAlignmentOptions.TopRight => new Vector2(1, 1),
			_ => Vector2.zero
		};
		rt.anchoredPosition = position;
	}

	private TextMeshProUGUI NextText()
	{
		if (_textsUsed == _texts.Count)
		{
			var go = new GameObject("Label", typeof(RectTransform));
			go.transform.SetParent(_textRoot, false);
			var t = go.AddComponent<TextMeshProUGUI>();
			t.raycastTarget = false;
			t.enableWordWrapping = false;
			t.overflowMode = TextOverflowModes.Overflow;
			t.rectTransform.anchorMin = Vector2.zero;
			t.rectTransform.anchorMax = Vector2.zero;
			t.rectTransform.sizeDelta = new Vector2(10, 10);
			if (_textMaterial == null && t.font)
			{
				// The font's own material with TextMeshPro's glow switched on
				_textMaterial = new Material(t.font.material) { hideFlags = HideFlags.DontSave };
				_textMaterial.EnableKeyword("GLOW_ON");
				_textMaterial.SetColor("_GlowColor", new Color(0.4f, 1f, 0.85f, textGlow));
				_textMaterial.SetFloat("_GlowOuter", 0.5f);
				_textMaterial.SetFloat("_GlowPower", 0.8f);
			}

			if (_textMaterial)
			{
				t.fontSharedMaterial = _textMaterial;
			}

			_texts.Add(t);
		}

		var label = _texts[_textsUsed++];
		label.enabled = true;
		return label;
	}
}
