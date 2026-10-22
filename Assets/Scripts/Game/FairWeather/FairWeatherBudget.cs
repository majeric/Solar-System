using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;

namespace FairWeather
{
	/// The budget check for Fair Weather's chunk meshes (the town and the raised ways): what they draw from a spot,
	/// with and without their far levels of detail, and where the busiest chunks are. Call from play (a console or
	/// an editor script), e.g. FairWeatherBudget.Report() standing in a city centre at night. Trees and props drawn
	/// by FairWeatherInstances have no renderers to count here: the editor's frame stats (in Report) include them.
	public static class FairWeatherBudget
	{
		private static IEnumerable<(string system, Transform owner, ChunkLod lod)> Systems()
		{
			foreach (var town in FairWeatherTown.All)
			{
				if (town && town.Lod != null)
				{
					yield return ("Town", town.transform, town.Lod);
				}
			}

			foreach (var structures in FairWeatherStructures.All)
			{
				if (structures && structures.Lod != null)
				{
					yield return ("Structures", structures.transform, structures.Lod);
				}
			}
		}

		/// What the camera (Camera.main unless given) draws of the chunk meshes now, and the editor's stats for the
		/// last frame drawn in the Game view (all triangles, batches, draw calls, SetPass calls, shadow casters)
		public static string Report(Camera cam = null)
		{
			cam = cam ? cam : Camera.main;
			var text = new StringBuilder();
			text.AppendLine($"Fair Weather budget ({(cam ? cam.name : "no camera")}, far beyond {ChunkLod.FarDistance:0} m, LOD {(ChunkLod.Enabled ? "on" : "off")})");
			if (cam)
			{
				foreach (var (system, owner, lod) in Systems())
				{
					var local = owner.InverseTransformPoint(cam.transform.position);
					var planes = GeometryUtility.CalculateFrustumPlanes(cam);
					int near = 0, far = 0, inView = 0, drawn = 0, full = 0, fullInView = 0;
					foreach (var chunk in lod.Chunks)
					{
						if (!chunk.Near)
						{
							continue;
						}
						var visible = GeometryUtility.TestPlanesAABB(planes, ToWorld(owner, chunk.Bounds));
						var triangles = chunk.IsFar ? chunk.FarTriangles : chunk.NearTriangles;
						if (chunk.IsFar)
						{
							far++;
						}
						else
						{
							near++;
						}
						full += chunk.NearTriangles;
						if (!visible)
						{
							continue;
						}
						inView++;
						drawn += triangles;
						fullInView += chunk.NearTriangles;
					}

					text.AppendLine($"  {system}: {near} chunks near, {far} far; {inView} in view: {drawn:N0} triangles drawn " +
					                $"(all near would be {fullInView:N0}; the whole ring in full {full:N0}); {inView} draw calls, plus shadow casters");
					var nearest = lod.Chunks.Where(c => c.Near).OrderBy(c => ChunkLod.Distance(c, local)).Take(3);
					text.AppendLine("    nearest: " + string.Join(", ", nearest.Select(c =>
						$"#{c.Index} {ChunkLod.Distance(c, local):0} m {(c.IsFar ? "far" : "near")} ({c.NearTriangles:N0} / {c.FarTriangles:N0})")));
				}
			}

#if UNITY_EDITOR
			text.AppendLine($"  Frame (Game view stats): {UnityEditor.UnityStats.triangles:N0} triangles, {UnityEditor.UnityStats.vertices:N0} vertices, " +
			                $"{UnityEditor.UnityStats.batches} batches, {UnityEditor.UnityStats.drawCalls} draw calls, " +
			                $"{UnityEditor.UnityStats.setPassCalls} SetPass calls, {UnityEditor.UnityStats.shadowCasters} shadow casters, " +
			                $"{UnityEditor.UnityStats.frameTime * 1000:0.0} ms CPU frame, {UnityEditor.UnityStats.renderTime * 1000:0.0} ms render thread");
#endif
			Debug.Log(text.ToString());
			return text.ToString();
		}

		private static Bounds ToWorld(Transform owner, Bounds b)
		{
			var m = owner.localToWorldMatrix;
			var world = new Bounds(m.MultiplyPoint3x4(b.center), Vector3.zero);
			for (var i = 0; i < 8; i++)
			{
				world.Encapsulate(m.MultiplyPoint3x4(b.center + Vector3.Scale(b.extents, new Vector3(i & 1, i >> 1 & 1, i >> 2 & 1) * 2 - Vector3.one)));
			}

			return world;
		}

		/// The chunk meshes' triangles within the far distance of a world position, and beyond it, with and without
		/// the far levels (no frustum: everything round the viewer, as if it could look every way at once)
		public static string At(Vector3 world)
		{
			var text = new StringBuilder();
			text.AppendLine($"Fair Weather chunk triangles round {world} (far beyond {ChunkLod.FarDistance:0} m, no frustum culling)");
			foreach (var (system, owner, lod) in Systems())
			{
				var local = owner.InverseTransformPoint(world);
				int nearTriangles = 0, farFull = 0, farSimple = 0, nearCount = 0;
				foreach (var chunk in lod.Chunks)
				{
					if (ChunkLod.Distance(chunk, local) <= ChunkLod.FarDistance)
					{
						nearTriangles += chunk.NearTriangles;
						nearCount++;
					}
					else
					{
						farFull += chunk.NearTriangles;
						farSimple += chunk.FarTriangles;
					}
				}

				text.AppendLine($"  {system}: {nearCount} chunks within reach {nearTriangles:N0}; the rest {farFull:N0} in full, " +
				                $"{farSimple:N0} far ({(farFull > 0 ? 100f * farSimple / farFull : 0):0}%); total {nearTriangles + farFull:N0} -> {nearTriangles + farSimple:N0}");
			}

			Debug.Log(text.ToString());
			return text.ToString();
		}

		/// The busiest chunks (the town's and the raised ways' triangles together), with each one's ring position
		/// and the world position of its middle (to stand in for the budget check)
		public static string Busiest(int count = 5)
		{
			var totals = new Dictionary<int, (int near, int far, Bounds bounds, Transform owner)>();
			foreach (var (_, owner, lod) in Systems())
			{
				foreach (var chunk in lod.Chunks)
				{
					totals.TryGetValue(chunk.Index, out var t);
					if (!t.owner)
					{
						t.bounds = chunk.Bounds;
					}
					else
					{
						t.bounds.Encapsulate(chunk.Bounds);
					}
					totals[chunk.Index] = (t.near + chunk.NearTriangles, t.far + chunk.FarTriangles, t.bounds, t.owner ? t.owner : owner);
				}
			}

			var text = new StringBuilder();
			var all = totals.Values.Sum(t => t.near);
			var allFar = totals.Values.Sum(t => t.far);
			text.AppendLine($"Fair Weather chunk meshes: {all:N0} triangles in full, {allFar:N0} far ({(all > 0 ? 100f * allFar / all : 0):0}%). Busiest:");
			foreach (var (index, t) in totals.OrderByDescending(kv => kv.Value.near).Take(count).Select(kv => (kv.Key, kv.Value)))
			{
				var s = GroundSpace.Ring.ChunkStart(index) + GroundSpace.Ring.ChunkLength / 2;
				var world = t.owner.TransformPoint(GroundSpace.Ring.ToLocal(s, 0, 0));
				text.AppendLine($"  chunk {index} (s {s:0} m, {s / GroundSpace.Ring.Radius * Mathf.Rad2Deg:0} degrees): {t.near:N0} -> {t.far:N0} far; " +
				                $"canal centre at world {world}");
			}

			Debug.Log(text.ToString());
			return text.ToString();
		}

		/// Every chunk's triangles, full and far, as CSV (index, system, near, far)
		public static string Table()
		{
			var text = new StringBuilder("chunk,system,near,far\n");
			foreach (var (system, _, lod) in Systems())
			{
				foreach (var chunk in lod.Chunks)
				{
					text.AppendLine($"{chunk.Index},{system},{chunk.NearTriangles},{chunk.FarTriangles}");
				}
			}

			Debug.Log(text.ToString());
			return text.ToString();
		}
	}
}
