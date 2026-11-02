using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;

/// Aims the sun's directional light from the sun at the camera, so its light and shadows fall the right way where the
/// camera is. Every camera gets its own aim just before it renders (CameraEvents.PreCull): a review render's camera at
/// another planet or a station used to be lit as if the sun shone towards the main camera, 27 degrees off and dark in
/// its own shadow (2026-10-08). Between renders it follows the main camera, for anything reading the light's direction.
///
/// It also tells the planet shaders where the shadows are being drawn and how wide the sun looks from there
/// (FarSunShadow.cginc), so a body too far off for its shadow's dark core to reach the camera casts none: the point-sun
/// shadow map put the elevator's base in a hard, black eclipse under Fiery Twin, 500 km away (2026-10-29).
///
/// And it tells the glass how much of the sun a body hides from the camera: past the shadows' reach nothing stops the sun
/// but this, so its highlight showed in a train's window after sunset (Majeric, 2026-10-31).
///
/// And it stops the sun at the ground. The planet can't shadow its own night side: shadows end 90 m from the camera, and
/// the near ground's back faces don't cast, so the sun shone up through it onto whatever faced it, a viaduct's underside
/// as bright as noon (Majeric, 2026-11-01). A near camera on a planet's night side, so, gets no sun, fading through
/// dusk; other bodies in its view keep theirs, drawn on a rendering layer the sun's share reaches.
public class SunShadowCaster : MonoBehaviour
{
	private static readonly int SunShadowFocusId = Shader.PropertyToID("_SunShadowFocus");
	private static readonly int SunHiddenId = Shader.PropertyToID("_SunHidden");

	/// Where the line to the sun starts to go behind a body, and where it's fully hidden, as its nearest pass over the
	/// body's centre in radii: seen from the ground, that's from the horizon to about 6 degrees below it
	private const float HidingFrom = 1, HiddenBy = 0.995f;

	/// The sun's height (SecondLight.Height) where dusk starts at the camera, and where it's night
	private const float DuskStart = -0.02f, DuskEnd = -0.12f;
	/// Metres above a body's surface where this starts to let go, and where it has: up there the camera sees the sunlit
	/// edge of the body it's over, and nothing streamed stands that high
	private const float LowUntil = 1500, HighFrom = 3000;
	/// A far camera (CameraSplit) starts further out than this (m), and sees only what the sun really reaches
	private const float FarCameraStart = 1000;
	/// The rendering layer only the bodies drawn for a near camera on a night side are on, as well as the default one: the
	/// only thing the sun's share lights then. The two suns add up to the whole sun there
	private const uint BodiesLayerMask = 2;

	private CelestialBody _sun;
	private Light _directional, _point, _share;
	private float _directionalIntensity, _pointIntensity, _pointRange;
	private Color _pointColour;
	private bool _gated;
	private CelestialBody[] _bodies;
	private CelestialBodyGenerator[] _generators;
	private readonly List<Renderer> _standIns = new List<Renderer>();

	/// The sun's directional light as it was set, whatever a near camera on a night side has made of it
	public float FullIntensity => _directionalIntensity;

	private void OnEnable()
	{
		CameraEvents.PreCull += Aim;
		if (TryGetComponent(out Light sun))
		{
			ReachLayers.ApplyShadows(sun);
		}
		// The sun's lights have a culling mask of their own, saved with the scene
		Transform lights = transform.parent ? transform.parent : transform;
		foreach (Light light in lights.GetComponentsInChildren<Light>(true))
		{
			ReachLayers.Include(light);
			if (light.type == LightType.Directional && light.shadows != LightShadows.None)
			{
				_directional = light;
				_directionalIntensity = light.intensity;
				// So the pipeline's main light stays this one, the one with shadows, when the share outshines it at dusk
				RenderSettings.sun = light;
			}
			else if (light.type == LightType.Point)
			{
				_point = light;
				_pointIntensity = light.intensity;
				_pointRange = light.range;
				_pointColour = light.color;
			}
		}
		MakeShare();
	}

	private void OnDisable()
	{
		CameraEvents.PreCull -= Aim;
		Ungate();
	}

	private void LateUpdate()
	{
		Camera main = Camera.main;
		if (main)
		{
			transform.LookAt(main.transform.position);
		}
	}

	private void Aim(Camera cam)
	{
		if (cam && cam.cameraType != CameraType.Preview)
		{
			transform.LookAt(cam.transform.position);
			SetFocus(cam.transform.position);
			Gate(cam);
		}
	}

	/// The point sun can't be one here: the Universal pipeline's point lights fall off as the square of the distance, so
	/// at millions of metres it lights nothing. Its share of the sun comes from a directional light of its own, as much as
	/// the built-in's falloff gave it at the camera (a directional light can't fall off, but the camera is what counts)
	private void MakeShare()
	{
		if (!_point || _share)
		{
			return;
		}
		GameObject go = new GameObject("Sun Share");
		go.transform.SetParent(transform, false);
		_share = go.AddComponent<Light>();
		_share.type = LightType.Directional;
		_share.shadows = LightShadows.None;
		_share.color = _pointColour;
		_share.cullingMask = _point.cullingMask;
		_point.enabled = false;
	}

	/// The point sun's share at a place: its intensity over its falloff, as the built-in pipeline worked it out
	private float Share(Vector3 position)
	{
		float toSun = (transform.position - position).magnitude / _pointRange;
		return toSun < 1 ? _pointIntensity / (1 + 25 * toSun * toSun) : 0;
	}

	/// How far the sun is cut off from a near camera on a body's night side, 0 not at all .. 1 wholly, and that body
	private float Night(Camera cam, out CelestialBody home)
	{
		home = null;
		if (cam.cameraType != CameraType.Game || cam.nearClipPlane > FarCameraStart || !_sun || !_directional || !_share)
		{
			return 0;
		}
		_bodies ??= GameWorld.CurrentOrScene.Bodies;
		if (_bodies == null)
		{
			return 0;
		}
		Vector3 eye = cam.transform.position;
		float nearest = HighFrom;
		foreach (CelestialBody body in _bodies)
		{
			if (body && body.bodyType is CelestialBody.BodyType.Planet or CelestialBody.BodyType.Moon)
			{
				float above = (body.Position - eye).magnitude - body.radius;
				if (above < nearest)
				{
					nearest = above;
					home = body;
				}
			}
		}
		if (!home)
		{
			return 0;
		}
		float low = 1 - Mathf.InverseLerp(LowUntil, HighFrom, nearest);
		float day = Mathf.InverseLerp(DuskEnd, DuskStart, SecondLight.Height(eye, _sun.Position, home));
		return low * (1 - Mathf.SmoothStep(0, 1, day));
	}

	/// The sun's lights for this camera. By day and for a far camera they stay as they were, with the share at its
	/// strength here. The share goes to the directional light as that fades, so a wall turned to the sunset doesn't step
	/// down; and the share, on the rendering layer only the bodies drawn here are on, takes up what the fade leaves, so a
	/// moon overhead doesn't change
	private void Gate(Camera cam)
	{
		if (!_share)
		{
			return;
		}
		Vector3 eye = cam.transform.position;
		float share = Share(eye);
		float night = Night(cam, out CelestialBody home);
		if (night <= 0)
		{
			Ungate();
			_share.intensity = cam.nearClipPlane > FarCameraStart ? share : share * (1 - SunHidden(eye));
			return;
		}

		ShowBodies();
		_gated = true;
		float whole = _directionalIntensity + share;
		_directional.intensity = whole * (1 - night);
		_directional.enabled = night < 1;
		_share.GetUniversalAdditionalLightData().renderingLayers = BodiesLayerMask;
		_share.color = _directional.color;
		_share.intensity = whole * night;
		DrawBodies(cam, home);
	}

	private void Ungate()
	{
		ShowBodies();
		if (!_gated)
		{
			return;
		}
		_gated = false;
		_directional.enabled = true;
		_directional.intensity = _directionalIntensity;
		_share.GetUniversalAdditionalLightData().renderingLayers = uint.MaxValue;
		_share.color = _pointColour;
	}

	/// The other bodies in the near camera's view, drawn again for it alone with the share as their sun. Their own objects
	/// stay as they are: a body's collider is on the same layer, and the walkable masks read it
	private void DrawBodies(Camera cam, CelestialBody home)
	{
		if (_generators == null || _generators.Length != _bodies.Length)
		{
			_generators = new CelestialBodyGenerator[_bodies.Length];
			for (int i = 0; i < _bodies.Length; i++)
			{
				_generators[i] = _bodies[i] ? _bodies[i].GetComponentInChildren<CelestialBodyGenerator>() : null;
			}
		}
		for (int i = 0; i < _bodies.Length; i++)
		{
			CelestialBody body = _bodies[i];
			CelestialBodyGenerator generator = _generators[i];
			if (!body || body == home || !generator || body.bodyType is not (CelestialBody.BodyType.Planet or CelestialBody.BodyType.Moon))
			{
				continue;
			}
			MeshFilter filter = generator.TerrainFilter;
			if (!filter || !filter.sharedMesh || (body.Position - cam.transform.position).magnitude - body.radius > cam.farClipPlane
			    || !filter.TryGetComponent(out MeshRenderer renderer) || !renderer.enabled)
			{
				continue;
			}
			renderer.forceRenderingOff = true;
			_standIns.Add(renderer);
			RenderParams draw = new RenderParams(renderer.sharedMaterial)
			{
				camera = cam, layer = renderer.gameObject.layer, worldBounds = renderer.bounds, receiveShadows = false,
				shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On, renderingLayerMask = BodiesLayerMask | 1,
			};
			Graphics.RenderMesh(draw, filter.sharedMesh, 0, filter.transform.localToWorldMatrix);
		}
	}

	private void ShowBodies()
	{
		foreach (Renderer renderer in _standIns)
		{
			if (renderer)
			{
				renderer.forceRenderingOff = false;
			}
		}
		_standIns.Clear();
	}

	/// The camera's position, and in w the sun's angular diameter from there (radians): a body's shadow has a dark core
	/// about its diameter over that long, and FarSunShadow.cginc folds a body further away than that out of the shadow map
	private void SetFocus(Vector3 position)
	{
		if (!_sun)
		{
			foreach (CelestialBody body in FindObjectsByType<CelestialBody>(FindObjectsSortMode.None))
			{
				if (body.bodyType == CelestialBody.BodyType.Sun)
				{
					_sun = body;
				}
			}
		}

		float distance = Vector3.Distance(position, transform.position);
		float sunRadius = _sun ? _sun.radius : 0;
		float angle = distance > sunRadius && sunRadius > 0 ? 2 * Mathf.Asin(sunRadius / distance) : 0;
		Shader.SetGlobalVector(SunShadowFocusId, new Vector4(position.x, position.y, position.z, angle));
		Shader.SetGlobalFloat(SunHiddenId, SunHidden(position));
	}

	/// How much of the sun the bodies hide from a point: 0 in sight, 1 behind one
	private float SunHidden(Vector3 position)
	{
		CelestialBody[] bodies = GameWorld.CurrentOrScene.Bodies;
		if (bodies == null)
		{
			return 0;
		}
		Vector3 toSun = transform.position - position;
		float distance = toSun.magnitude;
		toSun /= distance;
		float hidden = 0;
		foreach (CelestialBody body in bodies)
		{
			if (!body || body == _sun || body.radius <= 0)
			{
				continue;
			}
			Vector3 toBody = body.Position - position;
			float along = Vector3.Dot(toBody, toSun);
			if (along <= 0 || along >= distance)
			{
				continue;
			}
			float pass = Mathf.Sqrt(Mathf.Max(0, toBody.sqrMagnitude - along * along)) / body.radius;
			hidden = Mathf.Max(hidden, Mathf.InverseLerp(HidingFrom, HiddenBy, pass));
		}
		return hidden;
	}
}
