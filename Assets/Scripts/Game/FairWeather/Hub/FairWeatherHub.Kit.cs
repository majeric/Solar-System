using System.Collections.Generic;
using UnityEngine;
using Kit = SpaceElevator.Kit;

namespace FairWeather
{
	/// The hub's shared shapes: parts holding one mesh per material and their colliders, walls with openings and panes in
	/// them (after the Ark's), boxes, round shells and lamps; and the station's colours, Fair Weather's: white curved hull,
	/// blue glass, cyan only for the lifts' lights and the handrails (transit)
	public partial class FairWeatherHub
	{
		/// A wall's and a slab's thickness (m)
		private const float T = 0.2f;

		private static readonly Color CoolLight = new(0.86f, 0.95f, 1f);

		/// An opening in a wall's rectangle, from u0 to u1 across and v0 to v1 up: open, or glazed
		private struct Hole
		{
			public float U0, U1, V0, V1;
			public bool Glass;
		}

		private static Hole Gap(float u0, float u1, float v0, float v1) => new Hole { U0 = u0, U1 = u1, V0 = v0, V1 = v1 };
		private static Hole Pane(float u0, float u1, float v0, float v1) => new Hole { U0 = u0, U1 = u1, V0 = v0, V1 = v1, Glass = true };

		/// One part of the station: a named GameObject with a mesh for each of its materials, and its colliders
		private sealed class Part
		{
			public readonly Transform Root;
			private readonly FairWeatherHub _owner;
			private readonly List<(string name, Material material, Kit kit)> _kits = new();
			private Transform _colliders;
			private int _boxes;

			public Part(FairWeatherHub owner, string name, Transform parent)
			{
				_owner = owner;
				GameObject go = new GameObject(name) { layer = parent.gameObject.layer };
				go.transform.SetParent(parent, false);
				Root = go.transform;
			}

			public Kit K(string name, Material material)
			{
				foreach ((string n, Material m, Kit kit) in _kits)
				{
					if (n == name && m == material)
					{
						return kit;
					}
				}
				Kit made = new Kit();
				_kits.Add((name, material, made));
				return made;
			}

			/// A box collider: its centre in the part's space, its full size, and its turn
			public void Collider(Vector3 centre, Vector3 size, Quaternion rotation)
			{
				GameObject go = new GameObject($"Collider {++_boxes}") { layer = Root.gameObject.layer };
				go.transform.SetParent(Colliders, false);
				go.transform.localPosition = centre;
				go.transform.localRotation = rotation;
				go.AddComponent<BoxCollider>().size = size;
			}

			/// A collider shaped as a kit
			public void MeshCollider(string name, Kit kit)
			{
				GameObject go = new GameObject(name) { layer = Root.gameObject.layer };
				go.transform.SetParent(Colliders, false);
				go.AddComponent<MeshCollider>().sharedMesh = kit.Mesh($"{Root.name} {name}");
			}

			private Transform Colliders
			{
				get
				{
					if (!_colliders)
					{
						_colliders = new GameObject("Colliders") { layer = Root.gameObject.layer }.transform;
						_colliders.SetParent(Root, false);
					}
					return _colliders;
				}
			}

			/// Turns the kits into meshes, one per material (glass casts no shadow: the sun comes in through it)
			public void Flush()
			{
				foreach ((string name, Material material, Kit kit) in _kits)
				{
					if (kit.V.Count == 0)
					{
						continue;
					}
					GameObject go = new GameObject(name) { layer = Root.gameObject.layer };
					go.transform.SetParent(Root, false);
					go.AddComponent<MeshFilter>().sharedMesh = kit.Mesh($"{Root.name} {name}");
					MeshRenderer renderer = go.AddComponent<MeshRenderer>();
					renderer.sharedMaterial = material;
					if (material == _owner._m.Glass)
					{
						renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
					}
				}
				_kits.Clear();
			}
		}

		// ---- simple shapes

		/// A box from its centre and full size, turned
		private static void Bx(Kit kit, Vector3 centre, Vector3 size, Quaternion rotation)
		{
			kit.Box(centre, rotation * Vector3.right * (size.x / 2), rotation * Vector3.up * (size.y / 2), rotation * Vector3.forward * (size.z / 2));
		}

		/// A box that is also solid
		private static void Solid(Part p, Kit kit, Vector3 centre, Vector3 size, Quaternion rotation)
		{
			Bx(kit, centre, size, rotation);
			p.Collider(centre, size, rotation);
		}

		/// A square bar from a to b, half as thick as given, its faces square to side
		private static void Strut(Kit kit, Vector3 a, Vector3 b, float half, Vector3 side)
		{
			Vector3 along = b - a;
			if (along.sqrMagnitude < 1e-6f)
			{
				return;
			}
			Quaternion turn = Quaternion.LookRotation(along, Vector3.Cross(along, side));
			kit.Box((a + b) / 2, turn * Vector3.right * half, turn * Vector3.up * half, along / 2);
		}

		/// A round shell about the spin axis from y0 to y1, radius r0 to r1, facing out (or in, for a room's inside)
		private static void Shell(Kit kit, float y0, float y1, float r0, float r1, int sides, bool inward = false)
		{
			for (int k = 0; k < sides; k++)
			{
				float a0 = 2 * Mathf.PI * k / sides;
				float a1 = 2 * Mathf.PI * (k + 1) / sides;
				Vector3 d0 = new Vector3(Mathf.Cos(a0), 0, Mathf.Sin(a0));
				Vector3 d1 = new Vector3(Mathf.Cos(a1), 0, Mathf.Sin(a1));
				Vector3 outward = d0 + d1;
				kit.Quad(d0 * r0 + Vector3.up * y0, d1 * r0 + Vector3.up * y0, d1 * r1 + Vector3.up * y1, d0 * r1 + Vector3.up * y1, inward ? -outward : outward);
			}
		}

		/// A flat ring across the axis at y, between two radii, facing up or down the axis
		private static void Annulus(Kit kit, float y, float r0, float r1, int sides, bool facingUp)
		{
			kit.Ring(Vector3.up * y, Vector3.right, Vector3.forward, r0, r1, sides, facingUp ? Vector3.up : Vector3.down);
		}

		/// A wall: the rectangle from corner o, w along u and h along v, its thickness out along n, with openings and panes
		/// in it. Cut into upright strips at every opening's edges, each strip solid but for the openings crossing it; a
		/// collider for each solid piece and each pane
		private void Wall(Part p, Vector3 o, Vector3 u, Vector3 v, Vector3 n, float w, float h, Material material, params Hole[] holes)
		{
			Kit wall = p.K(material == _m.Floor ? "Floor" : "Walls", material);
			Kit glass = p.K("Glass", _m.Glass);
			Quaternion turn = Quaternion.LookRotation(n, v);
			List<float> cuts = new List<float> { 0, w };
			foreach (Hole hole in holes)
			{
				cuts.Add(Mathf.Clamp(hole.U0, 0, w));
				cuts.Add(Mathf.Clamp(hole.U1, 0, w));
			}
			cuts.Sort();
			for (int i = 0; i + 1 < cuts.Count; i++)
			{
				float a = cuts[i];
				float b = cuts[i + 1];
				if (b - a < 1e-3f)
				{
					continue;
				}
				float mid = (a + b) / 2;
				List<Hole> crossing = new List<Hole>();
				foreach (Hole hole in holes)
				{
					if (hole.U0 <= mid && hole.U1 >= mid)
					{
						crossing.Add(hole);
					}
				}
				crossing.Sort((x, y) => x.V0.CompareTo(y.V0));
				float from = 0;
				foreach (Hole hole in crossing)
				{
					Piece(p, wall, o, u, v, n, turn, a, b, from, Mathf.Max(from, hole.V0));
					if (hole.Glass)
					{
						Vector3 centre = o + u * mid + v * ((hole.V0 + hole.V1) / 2) + n * (T / 2);
						Vector3 size = new Vector3(b - a, hole.V1 - hole.V0, 0.04f);
						Bx(glass, centre, size, turn);
						p.Collider(centre, new Vector3(size.x, size.y, T), turn);
					}
					from = Mathf.Max(from, hole.V1);
				}
				Piece(p, wall, o, u, v, n, turn, a, b, from, h);
			}
		}

		private static void Piece(Part p, Kit kit, Vector3 o, Vector3 u, Vector3 v, Vector3 n, Quaternion turn, float a, float b, float v0, float v1)
		{
			if (v1 - v0 < 1e-3f)
			{
				return;
			}
			Vector3 centre = o + u * ((a + b) / 2) + v * ((v0 + v1) / 2) + n * (T / 2);
			Solid(p, kit, centre, new Vector3(b - a, v1 - v0, T), turn);
		}

		/// A real point light, lit near the camera (LateUpdate); its fitting is the caller's
		private void Lamp(Part p, Vector3 at, float range, float intensity)
		{
			GameObject go = new GameObject($"Lamp {_lamps.Count + 1}") { layer = p.Root.gameObject.layer };
			go.transform.SetParent(p.Root, false);
			go.transform.localPosition = at;
			Light light = go.AddComponent<Light>();
			light.type = LightType.Point;
			light.color = CoolLight;
			light.range = range;
			light.intensity = intensity;
			light.shadows = LightShadows.None;
			light.enabled = false;
			_lamps.Add(light);
		}

		/// A lamp's glowing fitting facing along down, and its real light a little way out from it
		private void LampWithFitting(Part p, Vector3 at, Vector3 down, Vector3 side, float range, float intensity)
		{
			Quaternion turn = Quaternion.LookRotation(side, -down);
			Bx(p.K("Lamps", _m.Lamp), at + down * 0.04f, new Vector3(0.9f, 0.06f, 0.4f), turn);
			Lamp(p, at + down * 0.5f, range, intensity);
		}

		/// The station's colours
		private sealed class Materials
		{
			public readonly Material White, Hull, Floor, Glass, BlueGlass, Cyan, Lamp, Dark, Red, Green;
			public readonly Material CarSeat, CarStrip, CarScreen;
			private readonly List<Material> _all = new();

			public Materials()
			{
				White = Make(new Color(0.93f, 0.93f, 0.91f), 0.4f);
				Hull = Make(new Color(0.87f, 0.88f, 0.87f), 0.35f);
				Floor = Make(new Color(0.82f, 0.79f, 0.73f), 0.25f);
				Glass = Clear(new Color(0.35f, 0.55f, 0.75f, 0.22f));
				BlueGlass = Make(new Color(0.16f, 0.32f, 0.52f), 0.85f);
				Cyan = Make(new Color(0.2f, 0.9f, 0.85f), 0.3f, new Color(0.25f, 1.2f, 1.1f));
				Lamp = Make(new Color(0.85f, 0.95f, 1f), 0.2f, new Color(1.5f, 1.8f, 2f));
				Dark = Make(new Color(0.25f, 0.27f, 0.3f), 0.35f);
				Red = Make(new Color(0.9f, 0.15f, 0.1f), 0.3f, new Color(1.6f, 0.15f, 0.1f));
				Green = Make(new Color(0.15f, 0.9f, 0.3f), 0.3f, new Color(0.15f, 1.6f, 0.3f));
				CarSeat = Make(new Color(0.30f, 0.72f, 0.82f), 0.3f);
				CarStrip = Make(new Color(0.75f, 0.95f, 1f), 0.2f, new Color(0.6f, 1.6f, 2f));
				CarScreen = Make(new Color(0.2f, 0.85f, 0.8f), 0.3f, new Color(0.1f, 0.6f, 0.55f));
			}

			/// The cars' look, the space elevator's
			public ElevatorCarKit.Look CarLook => new ElevatorCarKit.Look { White = White, Clear = Glass, Seat = CarSeat, Dark = Dark, Light = CarStrip, Accent = CarScreen };

			private Material Make(Color colour, float gloss, Color? glow = null)
			{
				Material m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = colour };
				UrpMaterials.SetSmoothness(m, gloss);
				if (glow.HasValue)
				{
					m.EnableKeyword("_EMISSION");
					m.SetColor(EmissionColorId, glow.Value);
					m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
				}
				_all.Add(m);
				return m;
			}

			/// See-through glass, drawn from both sides
			private Material Clear(Color colour)
			{
				Material m = Make(colour, 0.6f);
				UrpMaterials.MakeTransparent(m);
				m.SetFloat(CullId, 0);
				return m;
			}

			public void DestroyNow()
			{
				foreach (Material m in _all)
				{
					if (m)
					{
						Object.DestroyImmediate(m);
					}
				}
			}

			public void Destroy()
			{
				foreach (Material m in _all)
				{
					if (m)
					{
						Object.Destroy(m);
					}
				}
			}
		}

		private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
		private static readonly int CullId = Shader.PropertyToID("_Cull");
	}
}
