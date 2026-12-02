using System.Collections;
using UnityEngine;

/// The wormhole: a lens sphere orbiting Ember, the sun's red companion, 200 km over its surface (Majeric, 2026-12-01:
/// "Create a wormhole portal that orbits ember"; Majeric chose the look of Interstellar's lensing sphere, a look only
/// first, and a close orbit). The game plan's way out of the solar system (docs/visual-targets.md, "The wormhole"). It
/// has no light of its own and nothing to touch yet: Wormhole.shader bends the sky round its throat and shows another
/// sky through it. It rides a circular orbit on rails round Ember, in Ember's own orbital plane, at the speed a craft
/// would need to orbit with it (Gravity.CraftMu), timed by GameClock so time warp carries it on. Made at load, as
/// Ember is (BinaryStar), in every scene that has the binary star.
public class Wormhole : MonoBehaviour
{
	private static readonly int ThroatId = Shader.PropertyToID("_Throat");
	private static readonly int LensId = Shader.PropertyToID("_Lens");
	private static readonly int GalaxyTexId = Shader.PropertyToID("_GalaxyTex");
	private static readonly int WorldToGalacticId = Shader.PropertyToID("_WorldToGalactic");
	private static readonly int OtherToGalacticId = Shader.PropertyToID("_OtherToGalactic");
	private static readonly int GalaxyIntensityId = Shader.PropertyToID("_GalaxyIntensity");
	private static readonly int EmberDiscId = Shader.PropertyToID("_EmberDisc");
	private static readonly int EmberCentreId = Shader.PropertyToID("_EmberCentre");
	private static readonly int EmberLimbId = Shader.PropertyToID("_EmberLimb");
	private static readonly int SunDiscId = Shader.PropertyToID("_SunDisc");
	private static readonly int SunColourId = Shader.PropertyToID("_SunColour");
	private static readonly int FarSunDiscId = Shader.PropertyToID("_FarSunDisc");
	private static readonly int FarSunColourId = Shader.PropertyToID("_FarSunColour");

	[Tooltip("The throat's radius (m): the disc through which the other side shows")]
	public float throatRadius = 1000;
	[Tooltip("How far round it the sky is bent (m), as a multiple of the throat's radius")]
	public float lensReach = 4;
	[Tooltip("Height of the orbit over Ember's surface (m)")]
	public float altitude = 200_000;

	private CelestialBody _ember, _sun;
	private BinaryStar _binary;
	private Vector3 _normal, _outward;
	private double _rate, _phase;
	private Material _material;

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
	private static void Install()
	{
		SceneOptions options = SceneOptions.Current;
		if (options && !options.binaryStar)
		{
			return;
		}
		if (FindFirstObjectByType<NBodySimulation>() && !FindFirstObjectByType<Wormhole>())
		{
			new GameObject("Wormhole").AddComponent<Wormhole>();
		}
	}

	private IEnumerator Start()
	{
		// Ember joins the bodies in its own Start (BinaryStar)
		while (!_ember)
		{
			yield return null;
			if (GameWorld.Current == null)
			{
				continue;
			}
			_binary = FindFirstObjectByType<BinaryStar>();
			foreach (CelestialBody body in GameWorld.Current.Bodies)
			{
				if (body.bodyType == CelestialBody.BodyType.Sun)
				{
					_sun = body;
				}
				else if (_binary && body.bodyName == _binary.starName)
				{
					_ember = body;
				}
			}
		}

		// The orbit lies in Ember's plane round the sun, turning the same way
		_normal = Vector3.up;
		if (_sun)
		{
			Vector3 h = Vector3.Cross(_ember.Position - _sun.Position, _ember.Velocity - _sun.Velocity);
			if (h.sqrMagnitude > 0)
			{
				_normal = h.normalized;
			}
		}
		Vector3 axis = Mathf.Abs(_normal.x) < 0.6f ? Vector3.right : Vector3.up;
		_outward = Vector3.ProjectOnPlane(axis, _normal).normalized;
		double r = _ember.radius + altitude;
		_rate = System.Math.Sqrt(Gravity.CraftMu((double)_ember.Mass) / (r * r * r));
		_phase = -_rate * GameClock.Now;

		Shader shader = Resources.Load<Shader>("Wormhole/Wormhole");
		if (!shader)
		{
			Debug.LogWarning("Wormhole: no Wormhole/Wormhole shader in Resources");
			yield break;
		}
		_material = new Material(shader) { name = "Wormhole Lens" };
		_material.SetFloat(ThroatId, throatRadius);
		_material.SetFloat(LensId, throatRadius * lensReach);
		// The other side's galaxy: the same galaxy seen from elsewhere, turned well away from ours
		_material.SetMatrix(OtherToGalacticId, Matrix4x4.Rotate(Quaternion.Euler(-35, 140, 70)));
		Vector3 farSun = Quaternion.Euler(20, 75, 0) * Vector3.forward;
		_material.SetVector(FarSunDiscId, new Vector4(farSun.x, farSun.y, farSun.z, 0.012f));
		_material.SetColor(FarSunColourId, new Color(0.85f, 0.92f, 1f));

		GameObject lens = new GameObject("Lens");
		lens.transform.SetParent(transform, false);
		lens.transform.localScale = Vector3.one * (2 * throatRadius * lensReach);
		lens.AddComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("New-Sphere.fbx");
		MeshRenderer meshRenderer = lens.AddComponent<MeshRenderer>();
		meshRenderer.sharedMaterial = _material;
		meshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
		meshRenderer.receiveShadows = false;
		Place();
	}

	private void LateUpdate()
	{
		if (!_material || !_ember)
		{
			return;
		}
		Place();

		// What the lens bends: the galaxy as the sky draws it, and the two stars' discs as seen from here
		if (StarTest.GalaxyTexture)
		{
			_material.SetTexture(GalaxyTexId, StarTest.GalaxyTexture);
		}
		_material.SetMatrix(WorldToGalacticId, StarTest.WorldToGalactic);
		_material.SetFloat(GalaxyIntensityId, StarTest.GalaxyIntensity);
		_material.SetVector(EmberDiscId, Disc(_ember.transform.position, _ember.radius));
		_material.SetColor(EmberCentreId, _binary ? _binary.centreColour : Color.red);
		_material.SetColor(EmberLimbId, _binary ? _binary.limbColour : Color.red);
		if (_sun)
		{
			_material.SetVector(SunDiscId, Disc(_sun.transform.position, _sun.radius));
			_material.SetColor(SunColourId, new Color(1f, 0.96f, 0.88f));
		}
	}

	/// On its orbit round Ember now (Ember's drawn position, so the two move together on screen)
	private void Place()
	{
		double angle = _phase + _rate * GameClock.Now;
		Vector3 along = Vector3.Cross(_normal, _outward);
		Vector3 offset = (_outward * (float)System.Math.Cos(angle) + along * (float)System.Math.Sin(angle)) * (_ember.radius + altitude);
		transform.position = _ember.transform.position + offset;
	}

	/// A star seen from the wormhole: its direction (xyz) and angular radius (w)
	private Vector4 Disc(Vector3 position, float radius)
	{
		Vector3 to = position - transform.position;
		float distance = to.magnitude;
		Vector3 d = to / Mathf.Max(distance, 1);
		return new Vector4(d.x, d.y, d.z, Mathf.Asin(Mathf.Clamp01(radius / Mathf.Max(distance, radius))));
	}
}
