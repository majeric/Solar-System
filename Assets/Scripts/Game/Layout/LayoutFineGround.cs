using System.Collections.Generic;
using UnityEngine;
using World;

namespace Layout
{
	/// Fine ground round the player on Humble Abode: one patch of the planet's heights on a 2 m grid, centred on the
	/// camera, taking over from the planet's coarse meshes inside a hole (World.GroundPatch, which reads the heights
	/// through the shape's height pass, so the world layout's edits are in it: LayoutGround). The coarse meshes' 16 to
	/// 30 m triangles show the edits only in outline; here the rail beds, channels and benches come out sharp. When the
	/// camera has moved far enough from the patch's centre a new one is built over several frames round it, then swapped
	/// in, the old one's hole closed in the same frame
	public class LayoutFineGround : MonoBehaviour
	{
		/// Set false to leave the planet's coarse ground alone. Off since 2026-10-27: the fine ground is fixed to the world
		/// in cells (LayoutCellGround), so the same spot always has the same triangles
		public static bool Enabled = false;

		/// The fine ground's own square (m; the patch reaches 150 m further for its seam), how far the camera may go
		/// from its centre before a new one is built (m), and the grid's spacing (m). GroundPatch keeps a patch within
		/// 90,000 nodes, so a bigger square would coarsen the grid: at 240 m it stays at 2 m
		private const float Size = 240, Recentre = 60, Spacing = 2;

		/// Above this height over the planet's radius (m), no fine ground is built
		private const float Highest = 1500;

		public string Report { get; private set; } = "";

		/// The body this streams on
		public ILayoutHost host;

		private CelestialBody body;
		private CelestialBodyGenerator generator;
		private GroundPatch live;
		private GroundPatch building;
		private Vector3 liveCentre;
		private float nextCheck;

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
		private static void Install()
		{
			if (!Enabled)
			{
				return;
			}
			foreach (ILayoutHost host in LayoutHosts.All())
			{
				if (!host.Body.GetComponentInChildren<LayoutFineGround>())
				{
					LayoutFineGround made = new GameObject("Layout Fine Ground").AddComponent<LayoutFineGround>();
					made.host = host;
					made.body = host.Body;
				}
			}
		}

		private void Start()
		{
			transform.SetParent(body.transform, false);
			gameObject.layer = body.gameObject.layer;
			generator = body.GetComponentInChildren<CelestialBodyGenerator>();
		}

		private void Update()
		{
			if (!generator)
			{
				return;
			}
			if (building != null && building.Step())
			{
				Swap();
			}
			if (building != null || Time.unscaledTime < nextCheck)
			{
				return;
			}
			nextCheck = Time.unscaledTime + 0.4f;
			Camera cam = Camera.main;
			if (!cam)
			{
				return;
			}
			Vector3 local = body.transform.InverseTransformPoint(cam.transform.position);
			if (local.magnitude > body.radius + Highest)
			{
				return;
			}
			Vector3 direction = local.normalized;
			if (live != null && Vector3.Angle(direction, liveCentre) * Mathf.Deg2Rad * body.radius < Recentre)
			{
				return;
			}
			Vector3 east = Vector3.Cross(Vector3.up, direction);
			GroundEdit area = new GroundEdit
			{
				name = "Layout Fine Ground", centre = direction, east = east.sqrMagnitude > 1e-6f ? east.normalized : Vector3.right, skirt = 0,
				points = new List<Vector4> { new Vector4(-Size / 2, -Size / 2, 0, 0), new Vector4(Size / 2, Size / 2, 0, 0) },
			};
			building = new GroundPatch(area, Spacing);
			building.Begin(body, generator, false);
		}

		/// The patch just built in place of the live one: the old hole closed and the new one cut in the same frame
		private void Swap()
		{
			GroundPatch made = building;
			building = null;
			if (!made.Ready)
			{
				Report = made.Report;
				Debug.LogWarning("Layout fine ground: " + made.Report);
				made.Remove(false);
				return;
			}
			if (live != null)
			{
				TerrainHoles.Hole old = live.Hole;
				live.Remove(false);
				if (old != null)
				{
					TerrainHoles.Remove(body, old);
				}
			}
			TerrainHoles.Add(body, made.Hole);
			live = made;
			liveCentre = made.Edit.centre.normalized;
			Report = made.Report;
		}

		private void OnDestroy()
		{
			building?.Remove(false);
			if (live != null && body)
			{
				TerrainHoles.Hole old = live.Hole;
				live.Remove(false);
				if (old != null)
				{
					TerrainHoles.Remove(body, old);
				}
			}
		}
	}
}
