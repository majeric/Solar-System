using System.Collections.Generic;
using UnityEngine;
using Kit = SpaceElevator.Kit;

namespace FairWeather
{
	/// Fair Weather's tram car, built in code (Majeric, 2026-12-02: "The tram on fairweather is primitive. The windows
	/// aren't transparent. They need updating. Given a futuristic solarpunk look"). A white body with a rounded belly
	/// and an arched roof carrying solar panels, a band of see-through glass from waist to head height all round, a
	/// bowed glass nose at each end, and cyan (transit's colour) for the stripe under the roof, the glow along the
	/// skirt and the handrails by the doors. Inside: benches along the windows and lamp strips with real lights.
	///
	/// In the car's own space: the floor's top at y 0, the run along z, a doorway in the middle of each side. The
	/// colliders are the boxes the old car had (floor, roof, side walls either side of the doorways, end walls), and
	/// every inside face stands where they do, so riding is as it was. The meshes and materials are made once (Make)
	/// and shared by every car (Build).
	public static class MonorailCarKit
	{
		/// The car's width over its walls and its headroom (m)
		public const float Width = 2.9f, Height = 2.5f;
		/// Half the doorway's width (m): the doorway is open, as the old car's was
		public const float Door = 1.1f;
		/// A wall's thickness, the height of the windows' sill and of their head, and how far a nose bows out (m): the
		/// cars stand 0.8 m apart, so two noses leave a hand's breadth between them
		private const float Wall = 0.1f, Sill = 0.9f, Head = 2.2f, Nose = 0.3f;
		/// How far out from the wall the belly swells (m): no wider than the old car's roof, so it clears the platforms
		private const float Belly = 0.05f;
		/// How far the glass runs into the white round it (m)
		private const float Into = 0.02f;

		private static readonly Color LampColour = new(0.86f, 0.95f, 1f);
		private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
		private static readonly int CullId = Shader.PropertyToID("_Cull");

		/// The cars' shared meshes and materials, and where their lamps hang
		public sealed class Parts
		{
			internal readonly List<(string name, Mesh mesh, Material material, bool shadows)> Pieces = new();
			internal readonly List<Vector3> Lamps = new();
			internal readonly List<Material> Materials = new();
			internal float Length;

			/// Meshes and materials destroyed: at once in edit mode (a preview)
			public void Destroy(bool now)
			{
				foreach ((string _, Mesh mesh, Material _, bool _) in Pieces)
				{
					Dispose(mesh, now);
				}
				foreach (Material material in Materials)
				{
					Dispose(material, now);
				}
				Pieces.Clear();
				Materials.Clear();
			}

			private static void Dispose(Object o, bool now)
			{
				if (!o)
				{
					return;
				}
				if (now)
				{
					Object.DestroyImmediate(o);
				}
				else
				{
					Object.Destroy(o);
				}
			}
		}

		/// The parts of a car of a length
		public static Parts Make(float length)
		{
			Parts parts = new Parts { Length = length };
			Material white = Lit(parts, new Color(0.93f, 0.93f, 0.91f), 0.4f);
			Material dark = Lit(parts, new Color(0.25f, 0.27f, 0.3f), 0.35f);
			Material seat = Lit(parts, new Color(0.30f, 0.72f, 0.82f), 0.3f);
			Material solar = Lit(parts, new Color(0.16f, 0.32f, 0.52f), 0.85f);
			Material cyan = Lit(parts, new Color(0.2f, 0.9f, 0.85f), 0.3f, new Color(0.25f, 1.2f, 1.1f));
			Material lamp = Lit(parts, new Color(0.85f, 0.95f, 1f), 0.2f, new Color(1.5f, 1.8f, 2f));
			// See-through glass, as the hub's and the lifts': premultiplied, drawn from both sides
			Material glass = Lit(parts, new Color(0.35f, 0.55f, 0.75f, 0.22f), 0.6f);
			UrpMaterials.MakeTransparent(glass);
			glass.SetFloat(CullId, 0);

			Kit body = new Kit();
			Kit panes = new Kit();
			Kit under = new Kit();
			Kit seats = new Kit();
			Kit legs = new Kit();
			Kit panels = new Kit();
			Kit accent = new Kit();
			Kit strips = new Kit();
			Vector3 x = Vector3.right;
			Vector3 y = Vector3.up;
			Vector3 z = Vector3.forward;
			float half = length / 2;
			float w = Width / 2;
			float inner = w - Wall;
			// Where the side walls stop and the ends begin
			float end = half - Wall;
			void B(Kit kit, Vector3 centre, Vector3 halfSize) => kit.Box(centre, x * halfSize.x, y * halfSize.y, z * halfSize.z);

			// The floor, its edges turned under, and the skirt round the beam with a cyan glow along each side
			Prism(body, Vector3.zero, x, y, z, new[]
			{
				new Vector2(-w, 0), new Vector2(-w, -0.12f), new Vector2(-w + 0.25f, -0.3f), new Vector2(w - 0.25f, -0.3f), new Vector2(w, -0.12f), new Vector2(w, 0),
			}, -half, half);
			Prism(under, Vector3.zero, x, y, z, new[]
			{
				new Vector2(-1, -0.3f), new Vector2(-1, -1.1f), new Vector2(-0.8f, -1.3f), new Vector2(0.8f, -1.3f), new Vector2(1, -1.1f), new Vector2(1, -0.3f),
			}, -half + 1, half - 1);

			// The roof: an arch over the whole car, flat along its crown for the solar panels, a cyan stripe under each eave
			Prism(body, Vector3.zero, x, y, z, new[]
			{
				new Vector2(-w - 0.05f, Height), new Vector2(w + 0.05f, Height), new Vector2(w + 0.05f, Height + 0.08f), new Vector2(w - 0.25f, Height + 0.22f),
				new Vector2(0.7f, Height + 0.32f), new Vector2(-0.7f, Height + 0.32f), new Vector2(-w + 0.25f, Height + 0.22f), new Vector2(-w - 0.05f, Height + 0.08f),
			}, -half, half);
			const int solarPanels = 4;
			float panel = (length - 1.6f) / solarPanels;
			for (int k = 0; k < solarPanels; k++)
			{
				B(panels, new Vector3(0, Height + 0.335f, -half + 0.8f + panel * (k + 0.5f)), new Vector3(0.62f, 0.015f, panel / 2 - 0.08f));
			}

			foreach (float s in new[] { -1f, 1f })
			{
				B(accent, new Vector3(s * (w + 0.06f), Height + 0.04f, 0), new Vector3(0.01f, 0.04f, half));
				B(accent, new Vector3(s * 1.01f, -0.5f, 0), new Vector3(0.01f, 0.04f, half - 1.4f));

				// Above the windows, a rail from end to end, over the doorway too
				B(body, new Vector3(s * (inner + Wall / 2), (Head + Height) / 2, 0), new Vector3(Wall / 2, (Height - Head) / 2, end));

				foreach (float f in new[] { -1f, 1f })
				{
					// Below the windows: the belly, swelling out from the sill and back in to the floor
					float z0 = f > 0 ? Door : -end;
					float z1 = f > 0 ? end : -Door;
					Prism(body, Vector3.zero, x * s, y, z, new[]
					{
						new Vector2(inner, 0), new Vector2(w, 0), new Vector2(w + Belly, 0.2f), new Vector2(w + Belly, 0.6f), new Vector2(w, Sill), new Vector2(inner, Sill),
					}, z0, z1);

					// The windows: a post at the doorway, one halfway and one at the corner, a pane in each bay
					float mid = (Door + end) / 2;
					float[] posts = { Door + 0.075f, mid, end - 0.075f };
					float[] postHalf = { 0.075f, 0.05f, 0.075f };
					for (int k = 0; k < posts.Length; k++)
					{
						B(body, new Vector3(s * (inner + Wall / 2), (Sill + Head) / 2, f * posts[k]), new Vector3(Wall / 2, (Head - Sill) / 2, postHalf[k]));
						if (k == 0)
						{
							continue;
						}
						float from = posts[k - 1] + postHalf[k - 1];
						float to = posts[k] - postHalf[k];
						// (run a little into the white round it, as the lifts' glass is: a pane ending in a face fights with it)
						B(panes, new Vector3(s * (inner + Wall / 2), (Sill + Head) / 2, f * (from + to) / 2), new Vector3(0.02f, (Head - Sill) / 2 + Into, (to - from) / 2 + Into));
					}

					// A bench under the windows on two legs, and a handrail from floor to roof beside the doorway
					float benchFrom = Door + 0.6f;
					float benchTo = end - 0.3f;
					B(seats, new Vector3(s * (inner - 0.275f), 0.45f, f * (benchFrom + benchTo) / 2), new Vector3(0.275f, 0.05f, (benchTo - benchFrom) / 2));
					foreach (float t in new[] { 0.2f, 0.8f })
					{
						B(legs, new Vector3(s * (inner - 0.25f), 0.2f, f * Mathf.Lerp(benchFrom, benchTo, t)), new Vector3(0.12f, 0.2f, 0.12f));
					}
					accent.Frustum(new Vector3(s * (inner - 0.2f), 0, f * (Door + 0.25f)), new Vector3(s * (inner - 0.2f), Height, f * (Door + 0.25f)), 0.025f, 0.025f, 8, x);
				}
			}

			// The ends: a bowed nose, white to the sill and over the head, glass between, and a bumper carrying the bow
			// down past the floor's end
			foreach (float f in new[] { -1f, 1f })
			{
				Vector2[] bow =
				{
					new Vector2(-w, end), new Vector2(w, end), new Vector2(w, half), new Vector2(1, half + Nose * 0.67f), new Vector2(0.4f, half + Nose),
					new Vector2(-0.4f, half + Nose), new Vector2(-1, half + Nose * 0.67f), new Vector2(-w, half),
				};
				Vector2[] bumper =
				{
					new Vector2(-w + 0.25f, half), new Vector2(w - 0.25f, half), new Vector2(1, half + Nose * 0.67f), new Vector2(0.4f, half + Nose),
					new Vector2(-0.4f, half + Nose), new Vector2(-1, half + Nose * 0.67f),
				};
				Prism(body, Vector3.zero, x, z * f, y, bow, 0, Sill);
				// The glass stands a centimetre inside the white's faces and runs a little into it above and below
				Vector2[] glazed = new Vector2[bow.Length];
				for (int k = 0; k < bow.Length; k++)
				{
					glazed[k] = new Vector2(bow[k].x * (w - 0.01f) / w, bow[k].y + (bow[k].y <= end ? 0.01f : -0.01f));
				}
				Prism(panes, Vector3.zero, x, z * f, y, glazed, Sill - Into, Head + Into);
				Prism(body, Vector3.zero, x, z * f, y, bow, Head, Height);
				Prism(body, Vector3.zero, x, z * f, y, bumper, -0.3f, 0);

				// A lamp strip along the ceiling over each half of the car, with a real light under it
				float lampZ = f * (Door + end) / 2;
				B(strips, new Vector3(0, Height - 0.02f, lampZ), new Vector3(0.15f, 0.02f, (end - Door) / 2 - 0.4f));
				parts.Lamps.Add(new Vector3(0, Height - 0.6f, lampZ));
			}

			Add(parts, "Body", body, white, true);
			Add(parts, "Glass", panes, glass, false);
			Add(parts, "Skirt", under, dark, true);
			Add(parts, "Benches", seats, seat, true);
			Add(parts, "Bench Legs", legs, dark, true);
			Add(parts, "Solar Panels", panels, solar, true);
			Add(parts, "Stripes and Handrails", accent, cyan, false);
			Add(parts, "Lamps", strips, lamp, false);
			return parts;
		}

		/// A car: its parts' meshes drawn, its colliders, its lamps' lights (switched off: the train lights those near
		/// the camera, or the caller does) and the MonorailCar on its kinematic body
		public static MonorailCar Build(string name, int layer, Parts parts, List<Light> lamps)
		{
			GameObject go = new GameObject(name) { layer = layer };
			foreach ((string part, Mesh mesh, Material material, bool shadows) in parts.Pieces)
			{
				GameObject child = new GameObject(part) { layer = layer };
				child.transform.SetParent(go.transform, false);
				child.AddComponent<MeshFilter>().sharedMesh = mesh;
				MeshRenderer renderer = child.AddComponent<MeshRenderer>();
				renderer.sharedMaterial = material;
				renderer.shadowCastingMode = shadows ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
			}

			for (int k = 0; k < parts.Lamps.Count; k++)
			{
				GameObject lampObject = new GameObject($"Lamp {k + 1}") { layer = layer };
				lampObject.transform.SetParent(go.transform, false);
				lampObject.transform.localPosition = parts.Lamps[k];
				Light light = lampObject.AddComponent<Light>();
				light.type = LightType.Point;
				light.color = LampColour;
				light.range = 6;
				light.intensity = 0.5f;
				light.shadows = LightShadows.None;
				light.enabled = false;
				lamps?.Add(light);
			}

			Rigidbody rb = go.AddComponent<Rigidbody>();
			rb.isKinematic = true;
			rb.interpolation = RigidbodyInterpolation.Interpolate;
			rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
			float half = parts.Length / 2;
			void Box(Vector3 centre, Vector3 size)
			{
				BoxCollider box = go.AddComponent<BoxCollider>();
				box.center = centre;
				box.size = size;
			}

			Box(new Vector3(0, -0.15f, 0), new Vector3(Width, 0.3f, parts.Length));                 // floor
			Box(new Vector3(0, Height + 0.15f, 0), new Vector3(Width, 0.3f, parts.Length));         // roof
			foreach (int side in new[] { -1, 1 })
			{
				float wallX = side * (Width / 2 - 0.05f);
				float run = half - Door;
				Box(new Vector3(wallX, Height / 2, -(Door + run / 2)), new Vector3(0.1f, Height, run));
				Box(new Vector3(wallX, Height / 2, Door + run / 2), new Vector3(0.1f, Height, run));
				Box(new Vector3(0, Height / 2, side * (half - 0.05f)), new Vector3(Width, Height, 0.1f));   // ends
			}

			MonorailCar car = go.AddComponent<MonorailCar>();
			car.Body = rb;
			return car;
		}

		private static void Add(Parts parts, string name, Kit kit, Material material, bool shadows)
		{
			parts.Pieces.Add((name, kit.Mesh($"Tram Car {name}"), material, shadows));
		}

		private static Material Lit(Parts parts, Color colour, float gloss, Color? glow = null)
		{
			Material m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = colour };
			UrpMaterials.SetSmoothness(m, gloss);
			if (glow.HasValue)
			{
				m.EnableKeyword("_EMISSION");
				m.SetColor(EmissionColorId, glow.Value);
				m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
			}
			parts.Materials.Add(m);
			return m;
		}

		/// A closed prism: a convex outline, drawn in u and v from an origin, carried from w0 to w1 along w
		private static void Prism(Kit kit, Vector3 origin, Vector3 u, Vector3 v, Vector3 w, Vector2[] outline, float w0, float w1)
		{
			int n = outline.Length;
			Vector2 middle = Vector2.zero;
			foreach (Vector2 p in outline)
			{
				middle += p / n;
			}
			Vector3 P(int i, float t) => origin + u * outline[i].x + v * outline[i].y + w * t;
			for (int i = 0; i < n; i++)
			{
				int j = (i + 1) % n;
				Vector2 outward = (outline[i] + outline[j]) / 2 - middle;
				kit.Quad(P(i, w0), P(j, w0), P(j, w1), P(i, w1), u * outward.x + v * outward.y);
			}
			for (int i = 1; i < n - 1; i++)
			{
				Triangle(kit, P(0, w0), P(i, w0), P(i + 1, w0), -w);
				Triangle(kit, P(0, w1), P(i, w1), P(i + 1, w1), w);
			}
		}

		private static void Triangle(Kit kit, Vector3 a, Vector3 b, Vector3 c, Vector3 outward)
		{
			Vector3 normal = Vector3.Cross(b - a, c - a).normalized;
			if (Vector3.Dot(normal, outward) < 0)
			{
				normal = -normal;
				(b, c) = (c, b);
			}
			int i = kit.V.Count;
			kit.V.AddRange(new[] { a, b, c });
			kit.N.AddRange(new[] { normal, normal, normal });
			kit.T.AddRange(new[] { i, i + 1, i + 2 });
		}
	}
}
