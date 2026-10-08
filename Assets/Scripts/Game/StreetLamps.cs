using UnityEngine;
using Random = System.Random;

/// Street lamps along both sides of a spinning habitat's canal. Each lamp has a photocell: it switches on when its
/// own patch of floor is in darkness, either because the sun is below the local horizon or because the station
/// itself (a wall, the far side of the ring) is between the lamp and the sun. As the ring turns, the lamps come on
/// in a wave across the terminator and go out again at sunrise.
/// Only lamps near the camera carry a real Light. Further out a stand-in takes over, crossfading with it: a pool of
/// light painted on the ground under the lamp, and a glow on the lamp head that never shrinks below a few pixels, so
/// at night the whole string of lamps can be seen running up the curve of the ring.
[RequireComponent(typeof(SpinHabitat))]
public class StreetLamps : MonoBehaviour
{
	private static readonly int IntensityId = Shader.PropertyToID("_Intensity");

	public GameObject lampModel;
	[Tooltip("Lamps in total, alternating from one side of the canal to the other")]
	public int count = 192;
	[Tooltip("Distance of each row of lamps from the middle of the canal, in metres")]
	public float offsetFromCentre = 46;
	public Material glassOff;
	public Material glassOn;

	[Header("Light")]
	public Color lightColour = new(1f, 0.78f, 0.5f);
	public float lightRange = 38;
	public float lightIntensity = 2.2f;
	[Tooltip("Lamps further than this from the camera only glow; nearer ones light the ground")]
	public float lightDistance = 700;

	[Header("Stand-in light (far lamps)")]
	public Material glowMaterial;
	public Material poolMaterial;
	[Tooltip("Size of the glow on the lamp head, in metres (it is never drawn smaller than the material's Min Pixels)")]
	public float glowSize = 2.5f;
	[Tooltip("Radius of the pool of light painted on the ground")]
	public float poolRadius = 24;
	[Tooltip("Over this distance (ending at Light Distance) the real light fades out and the painted pool fades in")]
	public float crossfade = 200;

	[Header("Photocell")]
	[Tooltip("Sun elevation (sine of the angle above the local horizon) below which the lamp counts as in darkness")]
	public float duskElevation = 0.1f;
	[Tooltip("Longest random delay before a lamp reacts, in seconds, so neighbours don't switch in perfect lockstep")]
	public float maxDelay = 1.5f;
	[Tooltip("Lamps whose shadow test is refreshed each frame")]
	public int shadowChecksPerFrame = 12;

	private SpinHabitat _habitat;
	private CelestialBody _sun;
	private Lamp[] _lamps;
	private int _nextShadowCheck;
	private int _stationMask;

	private class Lamp
	{
		public Transform transform;
		public Transform lightPoint;
		public Renderer renderer;
		public Material[] offMaterials;
		public Material[] onMaterials;
		public Light light;
		public Renderer glow;
		public Renderer pool;
		public MaterialPropertyBlock poolProps;
		public bool lit;
		public bool wantLit;
		public bool shadowed;
		public float switchAt;
		public float delay;
	}

	private void Start()
	{
		_habitat = GetComponent<SpinHabitat>();
		foreach (CelestialBody body in FindObjectsByType<CelestialBody>(FindObjectsSortMode.None))
		{
			if (body.bodyType == CelestialBody.BodyType.Sun)
			{
				_sun = body;
			}
		}

		_stationMask = 1 << gameObject.layer;
		Physics.SyncTransforms();
		PlaceLamps();
	}

	private void PlaceLamps()
	{
		Transform holder = new GameObject("Street Lamps").transform;
		holder.SetParent(transform, false);
		Random random = new Random(11);

		// Which way the lamp model's arm reaches, in its own space, from where its light sits
		Transform modelPoint = FindChild(lampModel.transform, "LightPoint");
		Vector3 armLocal = modelPoint ? modelPoint.localPosition : Vector3.right;
		armLocal.y = 0;
		armLocal.Normalize();

		_lamps = new Lamp[count];
		for (int i = 0; i < count; i++)
		{
			float angle = 2 * Mathf.PI * i / count;
			int side = i % 2 == 0 ? 1 : -1;

			// In the habitat's own frame: its up is the spin axis, the ring lies in its XZ plane
			Vector3 radial = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle));
			Vector3 axial = Vector3.up * (side * offsetFromCentre);
			Vector3 above = transform.TransformPoint(radial * (_habitat.floorRadius - 20) + axial);
			Vector3 outwards = transform.TransformDirection(radial);
			Vector3 basePoint = transform.TransformPoint(radial * _habitat.floorRadius + axial);
			if (Physics.Raycast(above, outwards, out RaycastHit hit, 40, _stationMask, QueryTriggerInteraction.Ignore))
			{
				basePoint = hit.point;
			}

			Vector3 up = -outwards;
			Vector3 towardsCanal = transform.TransformDirection(Vector3.up * -side);
			Quaternion rotation = Quaternion.LookRotation(towardsCanal, up) * Quaternion.Inverse(Quaternion.LookRotation(armLocal, Vector3.up));

			GameObject go = Instantiate(lampModel, basePoint, rotation, holder);
			go.name = "Street Lamp " + i;
			foreach (Transform t in go.GetComponentsInChildren<Transform>())
			{
				t.gameObject.layer = gameObject.layer;
			}

			CapsuleCollider pole = go.AddComponent<CapsuleCollider>();
			pole.direction = 1;
			pole.radius = 0.25f;
			pole.height = 7;
			pole.center = Vector3.up * 3.5f;

			Lamp lamp = new Lamp
			{
				transform = go.transform,
				lightPoint = FindChild(go.transform, "LightPoint") ?? go.transform,
				renderer = go.GetComponentInChildren<Renderer>(),
				delay = (float)random.NextDouble() * maxDelay
			};

			// Material arrays for the two states: the glass slot swapped, everything else shared
			Material[] materials = lamp.renderer.sharedMaterials;
			lamp.offMaterials = (Material[])materials.Clone();
			lamp.onMaterials = (Material[])materials.Clone();
			for (int m = 0; m < materials.Length; m++)
			{
				if (materials[m] && materials[m].name.Contains("LampGlass"))
				{
					lamp.offMaterials[m] = glassOff;
					lamp.onMaterials[m] = glassOn;
				}
			}

			lamp.renderer.sharedMaterials = lamp.offMaterials;

			GameObject lightObject = new GameObject("Light");
			lightObject.transform.SetParent(lamp.lightPoint, false);
			lamp.light = lightObject.AddComponent<Light>();
			lamp.light.type = LightType.Point;
			lamp.light.color = lightColour;
			lamp.light.range = lightRange;
			lamp.light.intensity = lightIntensity;
			lamp.light.shadows = LightShadows.None;
			lamp.light.renderMode = LightRenderMode.ForcePixel;
			lamp.light.enabled = false;

			if (glowMaterial)
			{
				lamp.glow = MakeQuad("Glow", lamp.lightPoint, glowMaterial);
				lamp.glow.transform.localPosition = Vector3.zero;
				lamp.glow.transform.localScale = Vector3.one * glowSize;
			}

			if (poolMaterial)
			{
				// On the ground directly under the lantern, lying flat
				lamp.pool = MakeQuad("Light Pool", go.transform, poolMaterial);
				Vector3 head = go.transform.InverseTransformPoint(lamp.lightPoint.position);
				lamp.pool.transform.localPosition = new Vector3(head.x, 0.05f, head.z);
				lamp.pool.transform.localRotation = Quaternion.Euler(90, 0, 0);
				lamp.pool.transform.localScale = Vector3.one * (poolRadius * 2);
				lamp.poolProps = new MaterialPropertyBlock();
			}

			_lamps[i] = lamp;
		}
	}

	private void Update()
	{
		if (_lamps == null || !_sun)
		{
			return;
		}

		// Refresh a few lamps' shadow tests each frame: is the station between this lamp and the sun?
		for (int k = 0; k < shadowChecksPerFrame; k++)
		{
			Lamp lamp = _lamps[_nextShadowCheck];
			_nextShadowCheck = (_nextShadowCheck + 1) % _lamps.Length;
			Vector3 from = lamp.lightPoint.position + lamp.transform.up * 1.5f;
			Vector3 toSun = (_sun.transform.position - from).normalized;
			lamp.shadowed = Physics.Raycast(from, toSun, 6000, _stationMask, QueryTriggerInteraction.Ignore);
		}

		Vector3 cam = Camera.main ? Camera.main.transform.position : transform.position;
		// The world clock (the same for every player in a multiplayer game), for the lamps' small switching delays
		float now = CrewClock.WorldFixedTime;
		foreach (Lamp lamp in _lamps)
		{
			Vector3 toSun = (_sun.transform.position - lamp.transform.position).normalized;
			float elevation = Vector3.Dot(toSun, lamp.transform.up);
			bool dark = lamp.shadowed || elevation < duskElevation;

			// React after this lamp's own small delay, and only to a change that persists
			if (dark != lamp.wantLit)
			{
				lamp.wantLit = dark;
				lamp.switchAt = now + lamp.delay;
			}

			if (lamp.lit != lamp.wantLit && now >= lamp.switchAt)
			{
				lamp.lit = lamp.wantLit;
				lamp.renderer.sharedMaterials = lamp.lit ? lamp.onMaterials : lamp.offMaterials;
			}

			// Near: the real light. Far: the painted pool. In between they crossfade
			float distance = (lamp.lightPoint.position - cam).magnitude;
			float far = Mathf.Clamp01((distance - (lightDistance - crossfade)) / Mathf.Max(crossfade, 1));
			lamp.light.enabled = lamp.lit && far < 1;
			lamp.light.intensity = lightIntensity * (1 - far);
			if (lamp.glow)
			{
				lamp.glow.enabled = lamp.lit;
			}

			if (lamp.pool)
			{
				lamp.pool.enabled = lamp.lit && far > 0;
				if (lamp.pool.enabled)
				{
					lamp.poolProps.SetFloat(IntensityId, far);
					lamp.pool.SetPropertyBlock(lamp.poolProps);
				}
			}
		}
	}

	private Renderer MakeQuad(string name, Transform parent, Material material)
	{
		GameObject quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
		quad.name = name;
		Destroy(quad.GetComponent<Collider>());
		quad.transform.SetParent(parent, false);
		quad.layer = gameObject.layer;
		MeshRenderer renderer = quad.GetComponent<MeshRenderer>();
		renderer.sharedMaterial = material;
		renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
		renderer.receiveShadows = false;
		renderer.enabled = false;
		return renderer;
	}

	private static Transform FindChild(Transform root, string name)
	{
		foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
		{
			if (t.name == name)
			{
				return t;
			}
		}

		return null;
	}
}
