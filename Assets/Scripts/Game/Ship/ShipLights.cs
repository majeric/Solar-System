using UnityEngine;

/// The ship's own lamps (its floodlights and headlight: every spot light under it) take priority while it's flown
/// (Majeric, 2026-10-07: "the ship lights should take priority when you're flying"): then they're Important, always
/// lit per pixel, since the planet's ground takes only the four most important lights near it and ordinary ones left it
/// black; the rest of the time they're ordinary lights, so a ship parked or left behind doesn't crowd out the lamps
/// round it.
public class ShipLights : MonoBehaviour
{
	private Ship _ship;
	private Light[] _lamps;
	private bool _flying;

	private void Awake()
	{
		_ship = GetComponent<Ship>();
		_lamps = System.Array.FindAll(GetComponentsInChildren<Light>(true), l => l.type == LightType.Spot);
		Apply(false);
	}

	private void Update()
	{
		bool flying = _ship && _ship.IsPiloted;
		if (flying != _flying)
		{
			Apply(flying);
		}
	}

	private void Apply(bool flying)
	{
		_flying = flying;
		foreach (Light lamp in _lamps)
		{
			if (lamp)
			{
				lamp.renderMode = flying ? LightRenderMode.ForcePixel : LightRenderMode.Auto;
			}
		}
	}
}
