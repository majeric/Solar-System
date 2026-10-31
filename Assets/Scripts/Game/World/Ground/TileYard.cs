using System.Collections.Generic;
using GeometryNodes;
using Heliopause.GeometryNodes;
using UnityEngine;

namespace World
{
	/// The test yard for the join tiles (docs/world-tiles.md, step 1; play mode): the Tile Yard graph on a table of its own
	/// off Humble Abode's coast, so Majeric can walk the kit and approve its shapes (TestSites.Place("tile-yard")). It
	/// stands in the sea because that is the one flat place near the elevator nothing else claims: on land it would mean a
	/// new claim in the world's plan, and this step changes nothing there. Nearest open water to the elevator, the same
	/// every visit. Made once a session, on first asking
	public static class TileYard
	{
		public const string SiteName = "Space Elevator";
		public const string GraphPath = "Assets/GeometryNodes/World/Tiles/Tile Yard.asset";

		/// The yard's ground over the sea (m)
		public const float AboveSea = 3;

		/// How far out to look for water, and how finely (m, compass points)
		private const float SearchFrom = 400, SearchStep = 200, SearchTo = 5000;
		private const int Bearings = 16;

		/// The sea bed must lie this far under the sea all over the yard (m)
		private const float Clear = 1;

		public static string Report { get; private set; } = "Not built";

		private static CelestialBody _body;
		private static GameObject _yard;
		private static Vector3 _up, _north, _east;

		/// Build the yard if it isn't there; false, and Report says why, if it can't be
		public static bool Ensure()
		{
			if (_yard)
			{
				return true;
			}
			if (!Find(out CelestialBodyGenerator generator, out Vector3 site))
			{
				return false;
			}
			GeometryGraph graph = Graph();
			if (!graph)
			{
				Report = $"no {GraphPath}: run Tools > Geometry Nodes > Create Tile Graphs";
				return false;
			}
			if (!FindWater(generator.body.shape, site))
			{
				return false;
			}
			GraphResult result = graph.Evaluate(null);
			if (!result.Ok)
			{
				Report = "the yard's graph failed: " + string.Join("; ", result.Errors);
				return false;
			}
			_yard = new GameObject("Tile Yard") { layer = _body.gameObject.layer };
			_yard.transform.SetParent(_body.transform, false);
			_yard.transform.localPosition = _up * (_body.radius + AboveSea);
			_yard.transform.localRotation = Quaternion.LookRotation(_north, _up);
			// Not realised: each tile stays copies of one shape, drawn in batches
			GeometryOutput output = GeometryOutput.From(result, realiseInstances: false);
			output.Build(_yard.transform, null, colliders: true, layer: _yard.layer);
			Physics.SyncTransforms();
			Report = $"the tile yard, {output.Triangles} triangles and {output.Instances.Count} copies, {output.Milliseconds:F0} ms";
			return true;
		}

		/// A place to stand for TestSites ("tile-yard"): on the lane east of the small T junction, looking along it
		public static bool Spot(CelestialBody body, out Vector3 point, out Vector3 up, out Vector3 forward)
		{
			point = up = forward = Vector3.zero;
			if (!Ensure())
			{
				return false;
			}
			up = PlanetPose.DirectionToPhysics(_body, _up).normalized;
			forward = PlanetPose.DirectionToPhysics(_body, _east).normalized;
			Vector3 from = ToPhysics(TileKit.YardTiles[0].SocketAt(2) + Vector3.right * 10 + Vector3.up * 50);
			if (!Physics.Raycast(from, -up, out RaycastHit hit, 100, ~0, QueryTriggerInteraction.Ignore))
			{
				Report = "nothing to stand on at the tile yard";
				return false;
			}
			point = hit.point;
			return true;
		}

		/// A point of the yard's frame in the physics world, worked out now, as the planet turns
		public static Vector3 ToPhysics(Vector3 yard) => PlanetPose.ToPhysics(_body, _up * (_body.radius + AboveSea + yard.y) + _east * yard.x + _north * yard.z);

		/// Which way is up at the yard, now
		public static Vector3 Up => _body ? PlanetPose.DirectionToPhysics(_body, _up).normalized : Vector3.up;

		private static GeometryGraph Graph()
		{
#if UNITY_EDITOR
			return UnityEditor.AssetDatabase.LoadAssetAtPath<GeometryGraph>(GraphPath);
#else
			return null;
#endif
		}

		private static bool Find(out CelestialBodyGenerator generator, out Vector3 site)
		{
			generator = null;
			site = Vector3.zero;
			foreach (CelestialBody body in Object.FindObjectsByType<CelestialBody>(FindObjectsSortMode.None))
			{
				if (body.bodyName == "Humble Abode")
				{
					_body = body;
				}
			}
			generator = _body ? _body.GetComponentInChildren<CelestialBodyGenerator>() : null;
			PlanetSites sites = generator && generator.body && generator.body.shape ? generator.body.shape.sites : null;
			if (!sites || !sites.TryGet(SiteName, out PlanetSite elevator))
			{
				Report = "Humble Abode or the elevator's site aren't there (play mode only)";
				return false;
			}
			site = elevator.direction.normalized;
			return true;
		}

		/// The nearest spot to the elevator, by rings of bearings, where the sea covers the whole table
		private static bool FindWater(CelestialBodyShape shape, Vector3 site)
		{
			Vector3 east = Vector3.Cross(Vector3.up, site).normalized, north = Vector3.Cross(site, east);
			int rings = Mathf.CeilToInt((SearchTo - SearchFrom) / SearchStep);
			Vector2[] footprint = Footprint();
			List<Vector3> centres = new List<Vector3>();
			Vector3[] directions = new Vector3[rings * Bearings * footprint.Length];
			for (int ring = 0; ring < rings; ring++)
			{
				float distance = (SearchFrom + ring * SearchStep) / _body.radius;
				for (int bearing = 0; bearing < Bearings; bearing++)
				{
					float angle = bearing * 2 * Mathf.PI / Bearings;
					Vector3 centre = (site + (east * Mathf.Sin(angle) + north * Mathf.Cos(angle)) * distance).normalized;
					Vector3 x = Vector3.Cross(Vector3.up, centre).normalized, z = Vector3.Cross(centre, x);
					for (int k = 0; k < footprint.Length; k++)
					{
						directions[centres.Count * footprint.Length + k] = (centre + (x * footprint[k].x + z * footprint[k].y) / _body.radius).normalized;
					}
					centres.Add(centre);
				}
			}
			float[] heights = GroundEdits.Sample(shape, _body.radius, directions);
			for (int c = 0; c < centres.Count; c++)
			{
				bool wet = true;
				for (int k = 0; k < footprint.Length && wet; k++)
				{
					wet = heights[c * footprint.Length + k] < -Clear;
				}
				if (wet)
				{
					_up = centres[c];
					_east = Vector3.Cross(Vector3.up, _up).normalized;
					_north = Vector3.Cross(_east, _up);
					return true;
				}
			}
			Report = $"no water within {SearchTo} m of the elevator wide enough for the yard";
			return false;
		}

		/// Spots over the table, enough that a shoal can't hide under it
		private static Vector2[] Footprint()
		{
			const int across = 7, up = 3;
			Vector2[] spots = new Vector2[across * up];
			for (int i = 0; i < across; i++)
			{
				for (int j = 0; j < up; j++)
				{
					spots[i * up + j] = new Vector2(Mathf.Lerp(-TileKit.YardHalfX, TileKit.YardHalfX, i / (across - 1f)), Mathf.Lerp(-TileKit.YardHalfZ, TileKit.YardHalfZ, j / (up - 1f)));
				}
			}
			return spots;
		}
	}
}
