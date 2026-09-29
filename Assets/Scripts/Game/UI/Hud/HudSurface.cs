using UnityEngine.UIElements;

/// The HUD's vector layer: a full-screen element that paints whatever HudCanvas queued this frame with Painter2D.
/// HudCanvas marks it dirty each frame it draws, which is what makes UI Toolkit call Paint again.
[UxmlElement]
public partial class HudSurface : VisualElement
{
	internal HudCanvas source;

	public HudSurface()
	{
		pickingMode = PickingMode.Ignore;
		style.position = Position.Absolute;
		style.left = 0;
		style.top = 0;
		style.right = 0;
		style.bottom = 0;
		generateVisualContent += Paint;
	}

	private void Paint(MeshGenerationContext context)
	{
		if (source)
		{
			source.Paint(context.painter2D);
		}
	}
}
