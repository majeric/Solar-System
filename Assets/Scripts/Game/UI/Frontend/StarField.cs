using UnityEngine;
using UnityEngine.UIElements;

/// A field of faintly twinkling stars, drawn with UI Toolkit's vector API (Painter2D): the backdrop of the splash
/// and the loading screen. A few of the brightest have a soft halo and a teal cast, like the HUD.
[UxmlElement]
public partial class StarField : VisualElement
{
	private struct Star
	{
		public Vector2 position;   // 0..1 across the element
		public float radius;
		public float brightness;
		public float phase;
		public bool teal;
	}

	private readonly Star[] _stars;
	private IVisualElementScheduledItem _twinkle;

	public StarField() : this(320, 1977)
	{
	}

	public StarField(int count, int seed)
	{
		pickingMode = PickingMode.Ignore;
		style.position = Position.Absolute;
		style.left = 0;
		style.top = 0;
		style.right = 0;
		style.bottom = 0;

		var random = new System.Random(seed);
		_stars = new Star[count];
		for (var i = 0; i < count; i++)
		{
			var size = (float)random.NextDouble();
			_stars[i] = new Star
			{
				position = new Vector2((float)random.NextDouble(), (float)random.NextDouble()),
				radius = 0.6f + size * size * size * 1.6f,
				brightness = 0.25f + 0.75f * size,
				phase = (float)random.NextDouble() * 6.28f,
				teal = random.NextDouble() < 0.12
			};
		}

		generateVisualContent += Draw;
		RegisterCallback<AttachToPanelEvent>(_ => _twinkle = schedule.Execute(MarkDirtyRepaint).Every(100));
		RegisterCallback<DetachFromPanelEvent>(_ => _twinkle?.Pause());
	}

	private void Draw(MeshGenerationContext context)
	{
		var rect = contentRect;
		if (rect.width <= 0 || rect.height <= 0)
		{
			return;
		}

		var painter = context.painter2D;
		var time = Time.unscaledTime;
		var full = new Angle(360, AngleUnit.Degree);
		var none = new Angle(0, AngleUnit.Degree);
		foreach (var star in _stars)
		{
			var centre = new Vector2(star.position.x * rect.width, star.position.y * rect.height);
			var alpha = star.brightness * (0.8f + 0.2f * Mathf.Sin(time * 1.1f + star.phase));
			var colour = star.teal ? new Color(0.62f, 0.95f, 0.82f, alpha) : new Color(0.9f, 0.93f, 1f, alpha);

			if (star.radius > 1.6f)
			{
				// Halo
				painter.fillColor = new Color(colour.r, colour.g, colour.b, alpha * 0.12f);
				painter.BeginPath();
				painter.Arc(centre, star.radius * 3.5f, none, full);
				painter.ClosePath();
				painter.Fill();
			}

			painter.fillColor = colour;
			painter.BeginPath();
			painter.Arc(centre, star.radius, none, full);
			painter.ClosePath();
			painter.Fill();
		}
	}
}
