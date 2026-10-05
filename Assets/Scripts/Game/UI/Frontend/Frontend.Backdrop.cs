using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

/// The curtain's backdrop: screenshots of the game, full screen. In the menus they crossfade every few seconds, each
/// drifting slowly closer while it shows (a Ken Burns pan); the loading screen holds one still-drifting picture. Two
/// stacked layers take turns: the incoming one is snapped back to its start, given the new picture and faded in over
/// the other, all through USS classes and transitions (.fe-bg in Frontend.uss). Dark vignettes on top keep the text
/// readable; in the menus the left side, where the menu is, is darkest. The star field stays underneath as the
/// fallback should the pictures not load.
public partial class Frontend
{
	private enum CurtainMode { Splash, Menu, Loading }

	private const string BackgroundFolder = "Frontend/Backgrounds/";
	private static readonly string[] Slides =
	{
		"01_fair_weather", "02_gas_giant", "03_ring", "04_sun", "05_lake", "06_gas_layers", "07_galaxy", "08_greenhouses_night"
	};

	private const string LoadingSlide = "loading_humble_abode";
	private const int SlideMilliseconds = 9000;
	/// Matches .fe-bg's opacity transition: the outgoing layer is let go once the incoming one covers it
	private const int CrossfadeMilliseconds = 2000;

	private VisualElement _stars;
	private VisualElement[] _layers;
	private VisualElement _vignetteEdge;
	private int _front = -1;
	private int _slide = -1;
	private bool _driftLeft;
	private string _shownImage;
	private IVisualElementScheduledItem _slideTimer;
	private readonly Dictionary<string, Texture2D> _images = new();

	private void BuildBackdrop()
	{
		_stars = new StarField { name = "stars" };
		_curtain.Insert(0, _stars);

		VisualElement a = _curtain.Q("bg-a");
		VisualElement b = _curtain.Q("bg-b");
		_layers = a != null && b != null ? new[] { a, b } : null;

		_vignetteEdge = _curtain.Q("vignette-edge");
		if (_vignetteEdge != null)
		{
			_vignetteEdge.style.backgroundImage = new StyleBackground(MakeVignette(false));
		}

		VisualElement menuSide = _curtain.Q("vignette-menu");
		if (menuSide != null)
		{
			menuSide.style.backgroundImage = new StyleBackground(MakeVignette(true));
		}

		_slide = Random.Range(0, Slides.Length) - 1;
	}

	/// Closed, the curtain hides the world: the menus' slideshow, or the loading picture. Opening, it fades away
	private void SetCurtain(bool closed, CurtainMode mode)
	{
		if (_curtain == null)
		{
			return;
		}

		_curtain.EnableInClassList("fe-hidden", !closed);
		_curtain.EnableInClassList("fe-curtain--menu", closed && mode == CurtainMode.Menu);
		if (!closed)
		{
			StopSlides();
			return;
		}

		if (mode == CurtainMode.Loading)
		{
			StopSlides();
			if (!ShowImage(LoadingSlide) && _shownImage == null)
			{
				NextSlide();
			}
		}
		else if (_slideTimer == null)
		{
			NextSlide();
			_slideTimer = _curtain.schedule.Execute(NextSlide).StartingIn(SlideMilliseconds).Every(SlideMilliseconds);
		}
	}

	private void StopSlides()
	{
		_slideTimer?.Pause();
		_slideTimer = null;
	}

	private void NextSlide()
	{
		// Skip any picture that won't load
		for (int tries = 0; tries < Slides.Length; tries++)
		{
			_slide = (_slide + 1) % Slides.Length;
			if (ShowImage(Slides[_slide]))
			{
				return;
			}
		}
	}

	/// Crossfades to a picture; false if it can't be loaded
	private bool ShowImage(string image)
	{
		if (_layers == null)
		{
			return false;
		}

		if (image == _shownImage)
		{
			return true;
		}

		Texture2D texture = LoadImage(image);
		if (!texture)
		{
			return false;
		}

		VisualElement incoming = _layers[_front == 0 ? 1 : 0];
		VisualElement outgoing = _front >= 0 ? _layers[_front] : null;
		_front = incoming == _layers[0] ? 0 : 1;
		_shownImage = image;

		// Snap back to the start of the drift, unseen, with the new picture, and over the outgoing layer
		incoming.RemoveFromClassList("fe-bg--shown");
		incoming.RemoveFromClassList("fe-bg--drift-left");
		incoming.RemoveFromClassList("fe-bg--drift-right");
		incoming.AddToClassList("fe-bg--reset");
		incoming.style.backgroundImage = new StyleBackground(texture);
		if (_vignetteEdge != null)
		{
			incoming.PlaceBehind(_vignetteEdge);
		}

		// Then, once that has been styled, fade in and start drifting (alternating directions)
		_driftLeft = !_driftLeft;
		string drift = _driftLeft ? "fe-bg--drift-left" : "fe-bg--drift-right";
		incoming.schedule.Execute(() =>
		{
			incoming.RemoveFromClassList("fe-bg--reset");
			incoming.AddToClassList("fe-bg--shown");
			incoming.AddToClassList(drift);
		}).StartingIn(40);

		outgoing?.schedule.Execute(() =>
		{
			if (_layers[_front] != outgoing)
			{
				outgoing.RemoveFromClassList("fe-bg--shown");
			}
		}).StartingIn(CrossfadeMilliseconds + 300);

		if (_stars != null)
		{
			_stars.style.display = DisplayStyle.None;   // covered from now on
		}

		return true;
	}

	private Texture2D LoadImage(string image)
	{
		if (!_images.TryGetValue(image, out Texture2D texture))
		{
			texture = Resources.Load<Texture2D>(BackgroundFolder + image);
			if (!texture)
			{
				Debug.LogWarning("Frontend: missing background Resources/" + BackgroundFolder + image);
			}

			_images[image] = texture;
		}

		return texture;
	}

	/// A darkening overlay (USS has no gradients): round the edges, or for the menus down the left side and along the
	/// foot of the screen, where the menu and the key hints sit
	private static Texture2D MakeVignette(bool menuSide)
	{
		const int width = 256;
		const int height = 144;
		Texture2D texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
		{
			wrapMode = TextureWrapMode.Clamp,
			filterMode = FilterMode.Bilinear,
			hideFlags = HideFlags.DontSave,
			name = menuSide ? "Frontend Menu Vignette" : "Frontend Edge Vignette"
		};

		Color32[] pixels = new Color32[width * height];
		for (int y = 0; y < height; y++)
		{
			float v = (y + 0.5f) / height;   // 0 at the bottom
			for (int x = 0; x < width; x++)
			{
				float u = (x + 0.5f) / width;
				float alpha;
				if (menuSide)
				{
					float left = 0.9f * (1 - SmoothStep(0.03f, 0.62f, u));
					float foot = 0.55f * (1 - SmoothStep(0f, 0.2f, v));
					alpha = 1 - (1 - left) * (1 - foot);
				}
				else
				{
					float dx = (u - 0.5f) * 2;
					float dy = (v - 0.5f) * 2;
					float d = Mathf.Sqrt(dx * dx * 0.8f + dy * dy);
					alpha = 0.15f + 0.6f * SmoothStep(0.55f, 1.45f, d);
				}

				pixels[y * width + x] = new Color32(1, 6, 9, (byte)(Mathf.Clamp01(alpha) * 255));
			}
		}

		texture.SetPixels32(pixels);
		texture.Apply(false, true);
		return texture;
	}

	private static float SmoothStep(float edge0, float edge1, float x)
	{
		float t = Mathf.Clamp01((x - edge0) / (edge1 - edge0));
		return t * t * (3 - 2 * t);
	}
}
