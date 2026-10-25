using System.Collections.Generic;
using System.Diagnostics;
using HumbleAbode;
using UnityEngine;

namespace World
{
	/// GroundPatch with a grid step of its own (a long river patch is made coarser). Fine ground over a ground edit: the planet's heights (edits included) read back on a 2 m grid over the edit's
	/// map, made into a render mesh and a collider that take over from the planet's coarse ones inside a hole
	/// (TerrainHoles), as PatchGround does for settlements. The planet's own meshes are about 30 m apart, too coarse
	/// for a channel or a terrace; this is what shows them close to. Parented to the generator, so it turns with the
	/// planet.
	public class StepPatch
	{
		/// Margins of the hole round the edit: where the fine ground meets the coarse (one coarse triangle), then eases
		/// to its own (as PilotTown's)
		public const float Edge = 60, Blend = 30;

		public readonly GroundEdit Edit;
		public PatchGround Ground { get; private set; }
		public PatchFrame Frame { get; private set; }
		public string Report { get; private set; } = "Not built";

		private readonly List<Object> _owned = new();
		private CelestialBody _body;
		private readonly float _step;
		/// The hole the fine ground fills in the planet's own meshes
		public TerrainHoles.Hole Hole { get; private set; }

		public StepPatch(GroundEdit edit, float step = 2)
		{
			Edit = edit;
			_step = step;
		}

		/// Read, mesh and cut in (or leave the cut to the caller, to cut several holes at once); false (with the reason
		/// in Report) if the planet's meshes aren't there
		public bool Build(CelestialBody body, CelestialBodyGenerator generator, bool cut = true)
		{
			Stopwatch timer = Stopwatch.StartNew();
			_body = body;
			Frame = new PatchFrame(Edit.centre, Edit.east, body.radius);
			Rect bounds = Edit.Bounds();
			Rect hole = new Rect(bounds.xMin - Blend, bounds.yMin - Blend, bounds.width + 2 * Blend, bounds.height + 2 * Blend);
			// The edit must sit where the fine ground is all its own: inside Edge + Blend of the hole's edge
			hole = new Rect(hole.xMin - Edge, hole.yMin - Edge, hole.width + 2 * Edge, hole.height + 2 * Edge);
			Ground = new PatchGround(Frame, hole, Edge, Blend, _step);
			if (!Ground.ReadTrue(generator))
			{
				Report = "Height read-back returned nothing";
				return false;
			}
			long readMs = timer.ElapsedMilliseconds;
			if (!Ground.ReadCoarse(generator))
			{
				Report = "No coarse mesh to meet";
				return false;
			}
			long coarseMs = timer.ElapsedMilliseconds - readMs;

			Mesh render = Ground.RenderMesh();
			Mesh physics = Ground.ColliderMesh();
			render.name = Edit.name + " Ground";
			physics.name = Edit.name + " Ground Collider";
			_owned.Add(render);
			_owned.Add(physics);
			GameObject ground = new GameObject(Edit.name + " Ground") { layer = generator.gameObject.layer };
			ground.transform.SetParent(generator.transform, false);
			ground.AddComponent<MeshFilter>().sharedMesh = render;
			ground.AddComponent<MeshRenderer>().sharedMaterial = generator.TerrainMaterial;
			GameObject collider = new GameObject(Edit.name + " Ground Collider") { layer = generator.gameObject.layer };
			collider.transform.SetParent(generator.transform, false);
			collider.AddComponent<MeshCollider>().sharedMesh = physics;
			_owned.Add(ground);
			_owned.Add(collider);
			long meshMs = timer.ElapsedMilliseconds - readMs - coarseMs;
			Hole = Frame.Hole(hole);
			if (cut)
			{
				TerrainHoles.Add(body, Hole);
			}
			Physics.SyncTransforms();
			Report = $"{Edit.name}: {Ground.Nx}x{Ground.Ny} at {Ground.Step} m, read {readMs} ms, coarse {coarseMs} ms, meshes and collider {meshMs} ms, " +
			         $"coarse misses {Ground.Missed}";
			return true;
		}

		/// Take the fine ground away and close the hole (or leave closing it to the caller)
		public void Remove(bool uncut = true)
		{
			if (uncut && Hole != null && _body)
			{
				TerrainHoles.Remove(_body, Hole);
			}
			Hole = null;
			foreach (Object o in _owned)
			{
				if (o)
				{
					Object.Destroy(o);
				}
			}
			_owned.Clear();
		}
	}
}
