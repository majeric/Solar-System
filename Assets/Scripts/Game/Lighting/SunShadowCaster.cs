using System.Collections.Generic;
using UnityEngine;

/// Aims the sun's directional light from the sun at the camera, so its light and shadows fall the right way where the
/// camera is. Every camera gets its own aim just before it renders (Camera.onPreCull): a review render's camera at
/// another planet or a station used to be lit as if the sun shone towards the main camera, 27 degrees off and dark in
/// its own shadow (2026-10-08). Between renders it follows the main camera, for anything reading the light's direction.
///
/// It also tells the planet shaders where the shadows are being drawn and how wide the sun looks from there
/// (FarSunShadow.cginc), so a body too far off for its shadow's dark core to reach the camera casts none: the point-sun
/// shadow map put the elevator's base in a hard, black eclipse under Fiery Twin, 500 km away (2026-10-29).
///
/// And it tells the glass how much of the sun a body hides from the camera: transparent surfaces get no shadow maps and
/// the point sun has none, so the sun's highlight showed in a train's window after sunset (Majeric, 2026-10-31).
///
/// And it stops the sun at the ground. The planet can't shadow its own night side: shadows end 90 m from the camera, and
/// the near ground's back faces don't cast, so the sun shone up through it onto whatever faced it, a viaduct's underside
/// as bright as noon (Majeric, 2026-11-01). A near camera on a planet's night side, so, gets no sun, fading through
/// dusk; other bodies in its view keep theirs, drawn on a layer only the point sun reaches.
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
	/// The point sun's range while it stands in for the directional one: its falloff gone
	private const float WholeRange = 1e9f;

	private CelestialBody _sun;
	private Light _directional, _point;
	private float _directionalIntensity, _pointIntensity, _pointRange;
	private int _pointMask;
	private Color _pointColour;
	private bool _gated;
	private CelestialBody[] _bodies;
	private CelestialBodyGenerator[] _generators;
	private readonly List<Renderer> _standIns = new List<Renderer>();

	/// The sun's directional light as it was set, whatever a near camera on a night side has made of it
	public float FullIntensity => _directionalIntensity;

	private void OnEnable()
	{
		Camera.onPreCull += Aim;
		if (TryGetComponent(out Light sun))
		{
			ReachLayers.ApplyShadows(sun);
		}
		// The sun's lights have a culling mask of their own, saved with the scene
		Transform lights = transform.parent ? transform.parent : transform;
		foreach (Light light in lights.GetComponentsInChildren<Light>(true))
		{
			ReachLayers.Include(light);
			if (light.type == LightType.Directional)
			{
				_directional = light;
				_directionalIntensity = light.intensity;
			}
			else if (light.type == LightType.Point)
			{
				_point = light;
				_pointIntensity = light.intensity;
				_pointRange = light.range;
				_pointMask = light.cullingMask;
				_pointColour = light.color;
			}
		}
	}

	private void OnDisable()
	{
		Camera.onPreCull -= Aim;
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

	/// How far the sun is cut off from a near camera on a body's night side, 0 not at all .. 1 wholly, and that body
	private float Night(Camera cam, out CelestialBody home)
	{
		home = null;
		if (cam.cameraType != CameraType.Game || cam.nearClipPlane > FarCameraStart || !_sun || !_directional || !_point)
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

	/// The sun's lights for this camera. By day and for a far camera they stay as they were. The point sun's share goes
	/// to the directional one as it fades, so a wall turned to the sunset doesn't step down; the point sun, with its
	/// falloff gone and its mask on the Bodies layer, takes up what the fade leaves, so a moon overhead doesn't change
	private void Gate(Camera cam)
	{
		float night = Night(cam, out CelestialBody home);
		if (night <= 0)
		{
			Ungate();
			return;
		}

		ShowBodies();
		_gated = true;
		float toSun = (transform.position - cam.transform.position).magnitude / _pointRange;
		float whole = _directionalIntensity + (toSun < 1 ? _pointIntensity / (1 + 25 * toSun * toSun) : 0);
		_directional.intensity = whole * (1 - night);
		_directional.enabled = night < 1;
		_point.range = WholeRange;
		_point.cullingMask = 1 << ReachLayers.Bodies;
		_point.color = _directional.color;
		_point.intensity = whole * night;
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
		_point.range = _pointRange;
		_point.cullingMask = _pointMask;
		_point.color = _pointColour;
		_point.intensity = _pointIntensity;
	}

	/// The other bodies in the near camera's view, drawn on the Bodies layer for it alone. Their own objects stay on their
	/// layer: a body's collider is on the same one, and the walkable masks read it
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
				camera = cam, layer = ReachLayers.Bodies, worldBounds = renderer.bounds, receiveShadows = false,
				shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On,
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
