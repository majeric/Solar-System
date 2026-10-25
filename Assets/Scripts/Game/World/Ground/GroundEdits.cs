using System.Collections.Generic;
using UnityEngine;

namespace World
{
	/// A planet's ground edits: the plan's builders' changes to the terrain itself (levelled plots, river channels and
	/// lakes, terraces, graded rail and road beds), applied in order on the GPU in the shape's height pass
	/// (CelestialBodyShape.HeightEdits), after the shape's own heights and its sites. So the drawn mesh, the collider,
	/// the fine ground of patches (PatchGround.ReadTrue) and every height query that reads the shape see the same ground.
	///
	/// Install the edits before the planet makes its meshes and they are in its coarse ground too; installed later,
	/// only what reads the shape afterwards sees them (fine patches over them, GroundPatches). A shape has two sets:
	/// the live one the streamers add to and take from as places come and go (Install), and a permanent one planned
	/// for the whole planet and installed before it is made (InstallPermanent: the railway's beds), applied after
	/// the live one so it has the last word.
	[System.Serializable]
	public class GroundEdits
	{
		private static readonly int VerticesId = Shader.PropertyToID("vertices");
		private static readonly int HeightsId = Shader.PropertyToID("heights");
		private static readonly int EditsId = Shader.PropertyToID("edits");
		private static readonly int PointsId = Shader.PropertyToID("points");
		private static readonly int NumVerticesId = Shader.PropertyToID("numVertices");
		private static readonly int NumEditsId = Shader.PropertyToID("numEdits");
		private static readonly int RadiusId = Shader.PropertyToID("radius");
		private static readonly int SpacingId = Shader.PropertyToID("spacing");
		private static readonly int NearSpacingId = Shader.PropertyToID("nearSpacing");

		public List<GroundEdit> edits = new();

		/// The edits installed on each shape, with the body's radius (m)
		private static readonly Dictionary<CelestialBodyShape, (GroundEdits edits, float radius)> Installed = new();
		/// The permanent edits on each shape, with the body's radius (m)
		private static readonly Dictionary<CelestialBodyShape, (GroundEdits edits, float radius)> Permanent = new();
		/// The spacing of each shape's near mesh (m): the finest coarse mesh it has made
		private static readonly Dictionary<CelestialBodyShape, float> NearSpacing = new();

		/// How far a cutting's floor or a bore's cover is widened on a shape's near mesh (m), or 0 before it is made
		public static float NearSpacingOf(CelestialBodyShape shape) => shape && NearSpacing.TryGetValue(shape, out float spacing) ? spacing : 0;
		private static ComputeShader _compute;
		private static ComputeBuffer _editBuffer, _pointBuffer;
		private static bool _dirty = true;

		/// Apply these edits to a shape's heights from now on (replacing any installed before)
		public static void Install(CelestialBodyShape shape, float radius, GroundEdits edits)
		{
			if (!shape)
			{
				return;
			}
			Installed[shape] = (edits, radius);
			_dirty = true;
			CelestialBodyShape.HeightEdits -= Apply;
			CelestialBodyShape.HeightEdits += Apply;
		}

		/// Apply these edits to a shape's heights for good, after its live ones (replacing any permanent ones before).
		/// Install before the planet is made, so they are in its coarse meshes and collider.
		public static void InstallPermanent(CelestialBodyShape shape, float radius, GroundEdits edits)
		{
			if (!shape)
			{
				return;
			}
			Permanent[shape] = (edits, radius);
			_dirty = true;
			CelestialBodyShape.HeightEdits -= Apply;
			CelestialBodyShape.HeightEdits += Apply;
		}

		/// The permanent edits on a shape, or null
		public static GroundEdits PermanentFor(CelestialBodyShape shape) => shape && Permanent.TryGetValue(shape, out (GroundEdits edits, float radius) e) ? e.edits : null;

		/// Stop editing a shape's heights (its live edits; permanent too if asked)
		public static void Uninstall(CelestialBodyShape shape, bool permanent = false)
		{
			if (shape && Installed.Remove(shape))
			{
				_dirty = true;
			}
			if (shape && permanent && Permanent.Remove(shape))
			{
				_dirty = true;
			}
			if (Installed.Count == 0 && Permanent.Count == 0)
			{
				CelestialBodyShape.HeightEdits -= Apply;
				ComputeHelper.Release(_editBuffer, _pointBuffer);
				_editBuffer = _pointBuffer = null;
			}
		}

		/// The edits installed on a shape, or null
		public static GroundEdits For(CelestialBodyShape shape) => shape && Installed.TryGetValue(shape, out (GroundEdits edits, float radius) e) ? e.edits : null;

		/// Say the installed edits have changed, so the next height pass packs them again
		public static void Changed()
		{
			_dirty = true;
		}

		private static CelestialBodyShape _packedFor;

		/// The old world's edits are switched off while the planned world (Layout) is built: they made the drawn ground
		/// differ from the planned heights by up to 117 m (Majeric, 2026-10-25). The plan's own ground edits come back
		/// as a layer of their own (docs/world-plan.md). Set false to have the old edits again
		public static bool Off = true;

		private static void Apply(CelestialBodyShape shape, ComputeBuffer vertices, ComputeBuffer heights)
		{
			if (Off || !shape)
			{
				return;
			}
			bool live = Installed.TryGetValue(shape, out (GroundEdits edits, float radius) entry) && entry.edits != null && entry.edits.edits.Count > 0;
			bool kept = Permanent.TryGetValue(shape, out (GroundEdits edits, float radius) held) && held.edits != null && held.edits.edits.Count > 0;
			if (!live && !kept)
			{
				return;
			}
			float radius = live ? entry.radius : held.radius;
			if (!_compute)
			{
				_compute = Resources.Load<ComputeShader>("GroundEdits");
				if (!_compute)
				{
					Debug.LogError("GroundEdits: no compute shader in Resources");
					return;
				}
			}
			if (_dirty || _packedFor != shape || _editBuffer == null)
			{
				Pack(live ? entry.edits : null, kept ? held.edits : null, radius, out Vector4[] editData, out Vector4[] pointData);
				ComputeHelper.CreateStructuredBuffer(ref _editBuffer, editData);
				ComputeHelper.CreateStructuredBuffer(ref _pointBuffer, pointData);
				_packedFor = shape;
				_dirty = false;
			}

			_compute.SetBuffer(0, VerticesId, vertices);
			_compute.SetBuffer(0, HeightsId, heights);
			_compute.SetBuffer(0, EditsId, _editBuffer);
			_compute.SetBuffer(0, PointsId, _pointBuffer);
			_compute.SetInt(NumVerticesId, vertices.count);
			_compute.SetInt(NumEditsId, _editBuffer.count / 5);
			_compute.SetFloat(RadiusId, radius);
			// (half as much again: the sphere's triangles vary in size, and the coarse levels' cuttings came out a few
			// centimetres short of the line where theirs were bigger than the one measured)
			float spacing = shape.MeshSpacing * radius * 1.5f;
			if (spacing > 0 && (!NearSpacing.TryGetValue(shape, out float finest) || spacing < finest))
			{
				NearSpacing[shape] = spacing;
			}

			// (the levels past the near one, twice as much again: their bigger triangles still stood a few decimetres
			// over the open line here and there)
			if (NearSpacing.TryGetValue(shape, out float nearest) && spacing > nearest * 1.01f)
			{
				spacing *= 2;
			}

			_compute.SetFloat(SpacingId, spacing);

			_compute.SetFloat(NearSpacingId, NearSpacing.TryGetValue(shape, out float near) ? near : spacing);
			ComputeHelper.Run(_compute, vertices.count);
		}

		/// The edits as the compute shader reads them (see GroundEdits.compute): the live ones, then the permanent ones
		private static void Pack(GroundEdits live, GroundEdits kept, float radius, out Vector4[] editData, out Vector4[] pointData)
		{
			List<Vector4> e = new List<Vector4>();
			List<Vector4> p = new List<Vector4>();
			List<GroundEdit> all = new List<GroundEdit>();
			if (live != null)
			{
				all.AddRange(live.edits);
			}
			if (kept != null)
			{
				all.AddRange(kept.edits);
			}
			foreach (GroundEdit edit in all)
			{
				if (edit.points.Count == 0)
				{
					continue;
				}
				Vector3 c = edit.centre.normalized;
				Vector3 east = Vector3.ProjectOnPlane(edit.east, c).normalized;
				Vector3 north = Vector3.Cross(c, east);
				float angle = edit.Reach() / radius;
				float chord = 2 * Mathf.Sin(Mathf.Min(angle, Mathf.PI) * 0.5f);
				e.Add(new Vector4(c.x, c.y, c.z, chord));
				e.Add(new Vector4(east.x, east.y, east.z, (int)edit.kind));
				e.Add(new Vector4(north.x, north.y, north.z, p.Count));
				e.Add(new Vector4(edit.points.Count, edit.skirt, edit.depth, edit.slope));
				e.Add(new Vector4(edit.squareStart ? 1 : 0, edit.squareEnd ? 1 : 0, 0, 0));
				p.AddRange(edit.points);
			}
			if (e.Count == 0)
			{
				// An empty set still needs buffers to bind: one edit that reaches nothing
				e.Add(new Vector4(0, 0, 0, -1));
				e.Add(Vector4.zero);
				e.Add(Vector4.zero);
				e.Add(Vector4.zero);
				e.Add(Vector4.zero);
			}
			if (p.Count == 0)
			{
				p.Add(Vector4.zero);
			}
			editData = e.ToArray();
			pointData = p.ToArray();
		}

		/// The ground's height (m above the radius) at directions in the planet's own space, as the shape has it now
		/// (with any installed edits), read back from the GPU
		public static float[] Sample(CelestialBodyShape shape, float radius, Vector3[] directions)
		{
			ComputeBuffer buffer = null;
			try
			{
				// The generator's workaround: the first dispatch after a while can read back zeros, so run one first
				ComputeHelper.CreateStructuredBuffer(ref buffer, new[] { Vector3.up });
				shape.CalculateHeights(buffer);
				ComputeHelper.CreateStructuredBuffer(ref buffer, directions);
				float[] heights = shape.CalculateHeights(buffer);
				for (int k = 0; k < heights.Length; k++)
				{
					heights[k] = (heights[k] - 1) * radius;
				}
				return heights;
			}
			finally
			{
				ComputeHelper.Release(buffer);
				shape.ReleaseBuffers();
			}
		}

		/// Ground kept up to a level along a line (map x, y, level, half width per point), falling away at the side slope
		/// out to reach metres past its edge, and never cut: the hill over a bore, so its ground is never lower than the
		/// bore's crown
		public static GroundEdit Cover(string name, Vector3 centre, Vector3 east, List<Vector4> points, float sideSlope, float reach)
		{
			return new GroundEdit { name = name, kind = GroundEditKind.Grade, centre = centre, east = east, skirt = reach, slope = sideSlope, depth = 2, points = points };
		}

		/// Flat at a level inside a polygon (map points), easing back to the ground over the skirt
		public static GroundEdit Level(string name, Vector3 centre, Vector3 east, IReadOnlyList<Vector2> polygon, float level, float skirt)
		{
			GroundEdit edit = new GroundEdit { name = name, kind = GroundEditKind.Level, centre = centre, east = east, skirt = skirt };
			foreach (Vector2 q in polygon)
			{
				edit.points.Add(new Vector4(q.x, q.y, level, 0));
			}
			return edit;
		}

		/// Flat at a level inside a disc about a map point
		public static GroundEdit LevelDisc(string name, Vector3 centre, Vector3 east, Vector2 at, float discRadius, float level, float skirt)
		{
			GroundEdit edit = new GroundEdit { name = name, kind = GroundEditKind.Level, centre = centre, east = east, skirt = skirt };
			edit.points.Add(new Vector4(at.x, at.y, level, discRadius));
			return edit;
		}

		/// A lake's bed inside a polygon: the shore at the water's level, the bed deepening to depth over the skirt
		public static GroundEdit Basin(string name, Vector3 centre, Vector3 east, IReadOnlyList<Vector2> polygon, float waterLevel, float depth, float skirt)
		{
			GroundEdit edit = Level(name, centre, east, polygon, waterLevel, skirt);
			edit.kind = GroundEditKind.Basin;
			edit.depth = depth;
			return edit;
		}

		/// Treads of a step's height along the contours inside a polygon, counted from a base level; riser is the share
		/// of each band its riser takes (0..1)
		public static GroundEdit Terraces(string name, Vector3 centre, Vector3 east, IReadOnlyList<Vector2> polygon, float baseLevel, float step, float riser, float skirt)
		{
			GroundEdit edit = Level(name, centre, east, polygon, baseLevel, skirt);
			edit.kind = GroundEditKind.Terraces;
			edit.depth = step;
			edit.slope = riser;
			return edit;
		}

		/// A river's channel along a line (map points, from its source to its mouth), its bed depth under the lowest
		/// ground across its width and always falling by at least minFall per metre, so water runs out of it. ground
		/// gives the height (m above the radius) at map points. halfWidth is at the source and the mouth (it widens
		/// downstream).
		public static GroundEdit Channel(string name, Vector3 centre, Vector3 east, IReadOnlyList<Vector2> line, Vector2 halfWidth, float depth, float skirt, float minFall,
			System.Func<Vector2[], float[]> ground)
		{
			List<Vector2> dense = Densify(line, 4);
			List<float> along = Along(dense);
			// The lowest ground across the width at each point: the centre and both banks
			Vector2[] probes = new Vector2[dense.Count * 3];
			for (int i = 0; i < dense.Count; i++)
			{
				Vector2 side = Side(dense, i);
				float w = Mathf.Lerp(halfWidth.x, halfWidth.y, along[i] / Mathf.Max(along[^1], 1));
				probes[i * 3] = dense[i];
				probes[i * 3 + 1] = dense[i] + side * w;
				probes[i * 3 + 2] = dense[i] - side * w;
			}
			float[] heights = ground(probes);
			GroundEdit edit = new GroundEdit { name = name, kind = GroundEditKind.Channel, centre = centre, east = east, skirt = skirt, depth = depth };
			float bed = float.MaxValue;
			for (int i = 0; i < dense.Count; i++)
			{
				float low = Mathf.Min(heights[i * 3], Mathf.Min(heights[i * 3 + 1], heights[i * 3 + 2]));
				float fall = i == 0 ? 0 : minFall * (along[i] - along[i - 1]);
				bed = Mathf.Min(low - depth, bed - fall);
				float w = Mathf.Lerp(halfWidth.x, halfWidth.y, along[i] / Mathf.Max(along[^1], 1));
				edit.points.Add(new Vector4(dense[i].x, dense[i].y, bed, w));
			}
			return edit;
		}

		/// A graded bed along a line at given levels (map x, y, level, half width per point): cuttings and embankments
		/// at the side slope (rise over run) reaching at most reach metres past its edge, or cuttings only (a viaduct's
		/// or a glass tube's bed, which must not be filled under)
		public static GroundEdit Bed(string name, Vector3 centre, Vector3 east, List<Vector4> points, float sideSlope, float reach, bool cutOnly)
		{
			return new GroundEdit
			{
				name = name, kind = GroundEditKind.Grade, centre = centre, east = east, skirt = reach, slope = sideSlope, depth = cutOnly ? 1 : 0, points = points,
			};
		}

		/// A graded bed along a line (map points): the ground smoothed over smoothing metres, then held to a greatest
		/// gradient, flat across its half width, with cuttings and embankments at the side slope (rise over run)
		/// reaching at most reach metres past its edge. ground gives the height (m above the radius) at map points.
		public static GroundEdit Grade(string name, Vector3 centre, Vector3 east, IReadOnlyList<Vector2> line, float halfWidth, float sideSlope, float maxGradient,
			float smoothing, float reach, System.Func<Vector2[], float[]> ground)
		{
			List<Vector2> dense = Densify(line, 4);
			List<float> along = Along(dense);
			float[] heights = ground(dense.ToArray());
			int n = dense.Count;
			float[] bed = new float[n];
			for (int i = 0; i < n; i++)
			{
				float sum = 0, weight = 0;
				for (int j = 0; j < n; j++)
				{
					if (Mathf.Abs(along[j] - along[i]) <= smoothing * 0.5f)
					{
						sum += heights[j];
						weight++;
					}
				}
				bed[i] = sum / weight;
			}
			// Hold the gradient: forward then backward, so no step climbs faster than maxGradient either way
			for (int i = 1; i < n; i++)
			{
				float most = maxGradient * (along[i] - along[i - 1]);
				bed[i] = Mathf.Clamp(bed[i], bed[i - 1] - most, bed[i - 1] + most);
			}
			for (int i = n - 2; i >= 0; i--)
			{
				float most = maxGradient * (along[i + 1] - along[i]);
				bed[i] = Mathf.Clamp(bed[i], bed[i + 1] - most, bed[i + 1] + most);
			}
			GroundEdit edit = new GroundEdit { name = name, kind = GroundEditKind.Grade, centre = centre, east = east, skirt = reach, slope = sideSlope };
			for (int i = 0; i < n; i++)
			{
				edit.points.Add(new Vector4(dense[i].x, dense[i].y, bed[i], halfWidth));
			}
			return edit;
		}

		/// A line with points no more than spacing apart
		private static List<Vector2> Densify(IReadOnlyList<Vector2> line, float spacing)
		{
			List<Vector2> dense = new List<Vector2> { line[0] };
			for (int i = 1; i < line.Count; i++)
			{
				int steps = Mathf.Max(1, Mathf.CeilToInt(Vector2.Distance(line[i - 1], line[i]) / spacing));
				for (int s = 1; s <= steps; s++)
				{
					dense.Add(Vector2.Lerp(line[i - 1], line[i], s / (float)steps));
				}
			}
			return dense;
		}

		private static List<float> Along(List<Vector2> line)
		{
			List<float> along = new List<float> { 0 };
			for (int i = 1; i < line.Count; i++)
			{
				along.Add(along[i - 1] + Vector2.Distance(line[i - 1], line[i]));
			}
			return along;
		}

		/// The unit sideways direction of a line at a point
		private static Vector2 Side(List<Vector2> line, int i)
		{
			Vector2 a = line[Mathf.Max(0, i - 1)];
			Vector2 b = line[Mathf.Min(line.Count - 1, i + 1)];
			Vector2 d = (b - a).normalized;
			return new Vector2(-d.y, d.x);
		}
	}
}
