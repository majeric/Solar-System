using UnityEngine;
using UnityEngine.UIElements;

/// The interface's sounds on the frontend's screens: a tick when a button is pointed at or reached with the keys, a
/// click when one is pressed, a confirmation for a dialog's confirm button, a softer sound for going back, and a tick
/// as a slider moves. Hooked onto each screen as it opens (Frontend.Open). The sounds are in Resources/Sounds/UI/.
/// Only back is chosen (back.ogg); Majeric turned down the candidates for hover, click, confirm and adjust, so those
/// hooks wait, silent (and without warnings), until better sounds are found and added under those names.
public static class UiSounds
{
	private const string Folder = "Sounds/UI/";
	/// The first focus on a screen is the frontend's own (it focuses the first button as the screen opens), not the player's
	private const float OpeningSeconds = 0.25f;
	/// Sliders tick at most this often while dragged
	private const float AdjustInterval = 0.07f;

	private static VisualElement _lastHovered;
	private static float _lastAdjust = -1;

	public static void Hover() => GameAudio.PlayUI(GameAudio.Clip(Folder + "hover", false), 0.6f);
	public static void Click() => GameAudio.PlayUI(GameAudio.Clip(Folder + "click", false));
	public static void Confirm() => GameAudio.PlayUI(GameAudio.Clip(Folder + "confirm", false));
	public static void Back() => GameAudio.PlayUI(GameAudio.Clip(Folder + "back"));

	public static void Adjust()
	{
		if (Time.unscaledTime - _lastAdjust < AdjustInterval)
		{
			return;
		}
		_lastAdjust = Time.unscaledTime;
		GameAudio.PlayUI(GameAudio.Clip(Folder + "adjust", false), 0.5f);
	}

	/// Sounds on every control of a screen just opened
	public static void Hook(VisualElement screen)
	{
		if (screen == null)
		{
			return;
		}
		var opened = Time.unscaledTime;

		screen.Query<Button>().ForEach(button =>
		{
			button.RegisterCallback<PointerEnterEvent>(evt =>
			{
				if (evt.target != button || !button.enabledInHierarchy)
				{
					return;
				}
				_lastHovered = button;
				Hover();
			});
			HookFocus(button, opened);
			if (button.name == "back" || button.name == "cancel")
			{
				button.clicked += Back;
			}
			else if (button.name == "confirm")
			{
				button.clicked += Confirm;
			}
			else
			{
				button.clicked += Click;
			}
		});

		screen.Query<Slider>().ForEach(slider =>
		{
			HookFocus(slider, opened);
			slider.RegisterValueChangedCallback(_ => Adjust());
		});
		screen.Query<Toggle>().ForEach(toggle =>
		{
			HookFocus(toggle, opened);
			toggle.RegisterValueChangedCallback(_ => Click());
		});
		screen.Query<DropdownField>().ForEach(dropdown =>
		{
			HookFocus(dropdown, opened);
			dropdown.RegisterValueChangedCallback(_ => Click());
		});
	}

	/// Reaching a control with the keys ticks. A click focuses what it clicks, which the pointer already ticked for
	private static void HookFocus(VisualElement element, float opened)
	{
		element.RegisterCallback<FocusInEvent>(evt =>
		{
			// Focus may land on a part of the control (a slider's inner field)
			if (!(evt.target is VisualElement target) || target != element && !element.Contains(target))
			{
				return;
			}
			var wasHovered = _lastHovered == element;
			_lastHovered = element;
			if (wasHovered || Time.unscaledTime - opened < OpeningSeconds)
			{
				return;
			}
			Hover();
		});
	}
}
