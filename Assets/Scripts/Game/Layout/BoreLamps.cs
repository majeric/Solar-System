using System.Collections.Generic;
using UnityEngine;

namespace Layout
{
	/// The world layout's bores near the camera: which are drawn, and which of their lamps are lit. A long tunnel costs
	/// nothing from afar: past DrawReach its runs aren't drawn at all (the hill hides them, but nothing tells Unity so),
	/// and with none built this does nothing. The lining's shader lights itself from the nearest lamps' places, sent as
	/// an array each frame, so the sun can't reach it and it takes no draw for each lamp; only the few nearest are real
	/// Lights too, for what passes through (the astronaut, a train), and those only with the camera down at the lamps'
	/// level: over the hill they would shine up through the ground. Lamps at a portal count as the bore's
	public class BoreLamps
	{
		/// As BoreLining.hlsl's array
		private const int MostLamps = 16;

		/// Bores are drawn within this of the camera, lamps within LampReach, the nearest few as Lights; looked at this
		/// often (s), the lamps' places sent every frame as the world moves
		private const float DrawReach = 350, LampReach = 200, Every = 0.25f;
		private const int RealLights = 4;

		/// A camera this far over a lamp is on the hill, not in the bore (m)
		private const float OverTheHill = 8;

		private static readonly int LampsId = Shader.PropertyToID("_BoreLamps");
		private static readonly int CountId = Shader.PropertyToID("_BoreLampCount");

		private class Entry
		{
			public Transform root;
			public Renderer[] renderers;
			public Light[] lights;
			public bool drawn = true;
		}

		private readonly List<Entry> entries = new List<Entry>();
		private readonly HashSet<Transform> held = new HashSet<Transform>();
		private readonly List<(float distance, Light light)> near = new List<(float, Light)>();
		private readonly Light[] sent = new Light[MostLamps];
		private readonly Vector4[] places = new Vector4[MostLamps];
		private int count;
		private float next;

		/// A bore's run (drawn: its renderers are this class's to show) or a portal, once
		public void Add(GameObject go, bool draw)
		{
			if (!held.Add(go.transform))
			{
				return;
			}
			Light[] lights = go.GetComponentsInChildren<Light>(true);
			foreach (Light light in lights)
			{
				light.enabled = false;
			}
			Renderer[] renderers = draw ? go.GetComponentsInChildren<Renderer>(true) : new Renderer[0];
			foreach (Renderer renderer in renderers)
			{
				renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
			}
			entries.Add(new Entry { root = go.transform, renderers = renderers, lights = lights });
		}

		/// Whether a thing is a bore's run, which keeps its own meshes: drawn by reach, and with few lamps on each
		public bool Holds(Transform t) => held.Contains(t);

		public void Tick(Camera camera, Vector3 planetCentre)
		{
			if (entries.Count == 0 || !camera)
			{
				return;
			}
			if (Time.unscaledTime >= next)
			{
				next = Time.unscaledTime + Every;
				Choose(camera.transform.position, planetCentre);
			}
			if (count == 0)
			{
				return;
			}
			for (int i = 0; i < count; i++)
			{
				if (sent[i])
				{
					Vector3 at = sent[i].transform.position;
					places[i] = new Vector4(at.x, at.y, at.z, sent[i].range);
				}
				else
				{
					places[i] = Vector4.zero;
				}
			}
			Shader.SetGlobalVectorArray(LampsId, places);
			Shader.SetGlobalFloat(CountId, count);
		}

		private void Choose(Vector3 camera, Vector3 planetCentre)
		{
			near.Clear();
			for (int e = entries.Count - 1; e >= 0; e--)
			{
				Entry entry = entries[e];
				if (!entry.root)
				{
					held.Remove(entry.root);
					entries.RemoveAt(e);
					continue;
				}
				bool live = entry.root.gameObject.activeInHierarchy;
				bool drawn = live && (entry.renderers.Length == 0 || Near(entry, camera));
				if (drawn != entry.drawn)
				{
					entry.drawn = drawn;
					foreach (Renderer renderer in entry.renderers)
					{
						if (renderer)
						{
							renderer.enabled = drawn;
						}
					}
				}
				foreach (Light light in entry.lights)
				{
					if (!light)
					{
						continue;
					}
					LampFade.Switch(light, false);
					float distance = live ? (light.transform.position - camera).sqrMagnitude : float.PositiveInfinity;
					if (distance < LampReach * LampReach)
					{
						near.Add((distance, light));
					}
				}
			}
			near.Sort((a, b) => a.distance.CompareTo(b.distance));
			int previous = count;
			count = Mathf.Min(near.Count, MostLamps);
			float cameraHeight = (camera - planetCentre).magnitude;
			for (int i = 0; i < count; i++)
			{
				sent[i] = near[i].light;
				if (i < RealLights && cameraHeight < (sent[i].transform.position - planetCentre).magnitude + OverTheHill)
				{
					LampFade.Switch(sent[i], true);
				}
			}
			if (count == 0 && previous > 0)
			{
				Shader.SetGlobalFloat(CountId, 0);
			}
		}

		private static bool Near(Entry entry, Vector3 camera)
		{
			foreach (Renderer renderer in entry.renderers)
			{
				if (renderer && renderer.bounds.SqrDistance(camera) < DrawReach * DrawReach)
				{
					return true;
				}
			}
			return false;
		}
	}
}
