using System.Collections;
using System.Collections.Generic;
using GeometryNodes;
using UnityEngine;

namespace Layout
{
	/// Where a railway crosses a river in a cell, what carries one over the other (Majeric, 2026-11-04: "The train needs a
	/// bridge... or the river needs some sort of diversion pipe or something"), found from the cell's own pieces of both. On a
	/// bank over a stream, a culvert: a stone headwall at each face of the bank with the stream's opening in it framed by a
	/// dressed surround, its barrel in shadow behind, an apron under the water and stepped wing walls returning along the
	/// stream's channel (WorldGroundEdits stops the bank square there). Under a stream, in a cutting, a trough carrying the
	/// stream over the line on an abutment at each side, the river's own water standing in it. A bridge is the line's viaduct
	/// deck, drawn with the rest of the line; a bore needs nothing. Each is a few copies of a metre block stretched to size, as a
	/// pier is, in the province's stone
	public partial class LayoutEdges
	{
		private GeometryGraph crossingBlock, crossingShade;

		/// How far over the river's bed the track must stand for a culvert under it (a low one, at the least), and under the
		/// bed for a trough over it (m): what RailAlignment fits the line to, less a little
		private const float CulvertOver = RailAlignment.LowCulvert - 0.2f, TroughUnder = 4;

		/// A culvert's walls' thickness, their footing under the bed, how far its headwalls stand over the bank's top (a low
		/// parapet at the line's side), and the stream's banks beside the opening (m)
		private const float WallThick = 0.6f, Footing = 0.6f, CopingOver = 0.3f, CulvertBanks = 4;

		/// An opening's dressed surround: how wide its jambs and head are, and how far they stand proud of the wall (m)
		private const float Surround = 0.35f, Proud = 0.12f;

		/// A wing wall's thickness, and the longest step of its falling top (m)
		private const float WingThick = 0.5f, WingStep = 3;

		/// How much darker than the province's dressed stone a culvert's walls and its apron are, so the coping and the
		/// opening's surround read as the dressed courses
		private const float WallShade = 0.9f, FootingShade = 0.75f;

		/// About how far over its bed a stream's channel meets the ground beside it (m): the channel's depth (GroundEditSettings)
		private const float ChannelLip = 2;

		/// How far the ground's mesh spreads the bank's square face into a ramp down to the channel (m): about a step of its
		/// points. The headwall stands that far out, a slab behind its coping covering the ramp
		private const float FaceRamp = 3;

		/// A trough's walls' height over the bed and thickness, its floor's depth, and how far it rests on the ground past the
		/// top of the cutting's faces (m)
		private const float TroughWall = 1.7f, TroughSide = 0.3f, TroughFloor = 0.5f, TroughBearing = 2;

		/// The smallest share of a crossing's skew counted, so a stream running nearly along the line doesn't stretch a
		/// structure out of reach
		private const float LeastSkew = 0.35f;

		/// The blocks a culvert is built of: its walls, its dressed courses (coping, the opening's surround, the wing walls'
		/// caps), its apron, and the barrel's shadow
		private struct CulvertLook
		{
			public GameObject wall, dressed, footing, shade;
		}

		/// An opening in a culvert's headwall: its middle along the face, its width and its height over the bed (m). The stream's
		/// is the only one today; a path's tunnel through the bank beside it would be another in the same wall
		private struct Opening
		{
			public float middle, width, tall;
		}

		private void LoadCrossingGraphs()
		{
			crossingBlock = FeatureGraph("World/Rail/Rail Block");
			crossingShade = FeatureGraph("World/Rail/Rail Block Dark");
		}

		/// The blocks' templates, evaluated once
		private IEnumerator CrossingTemplates(GameObject holder)
		{
			foreach ((string name, GeometryGraph graph) in new[] { ("Rail Block", crossingBlock), ("Rail Block Dark", crossingShade) })
			{
				if (templates.ContainsKey(name) || !graph)
				{
					continue;
				}
				GraphJob job = GraphJob.Start(graph, new Dictionary<string, object>(), Matrix4x4.identity, realise: true);
				while (!job.IsDone)
				{
					yield return FrameBudget.Wait;
				}
				MakeTemplate(name, job.Result != null && job.Failure == null ? GeometryOutput.From(job.Result) : null, holder.layer);
			}
		}

		/// A copy of a block's template with its vertex colours set to a colour (keeping their alpha), made once per colour: the
		/// province's stone without a graph for each province
		private GameObject Tinted(GameObject source, Color colour)
		{
			string key = $"{source.name} in {ColorUtility.ToHtmlStringRGB(colour)}";
			if (templates.TryGetValue(key, out GameObject made) && made)
			{
				return made;
			}
			made = Instantiate(source, source.transform.parent, false);
			made.name = key;
			foreach (MeshFilter filter in made.GetComponentsInChildren<MeshFilter>(true))
			{
				if (!filter.sharedMesh)
				{
					continue;
				}
				Mesh mesh = Instantiate(filter.sharedMesh);
				mesh.name = key;
				Color[] colours = mesh.colors;
				if (colours.Length != mesh.vertexCount)
				{
					colours = new Color[mesh.vertexCount];
					for (int i = 0; i < colours.Length; i++)
					{
						colours[i] = Color.white;
					}
				}
				for (int i = 0; i < colours.Length; i++)
				{
					colours[i] = new Color(colour.r, colour.g, colour.b, colours[i].a);
				}
				mesh.colors = colours;
				filter.sharedMesh = mesh;
			}
			templates[key] = made;
			return made;
		}

		/// The culverts and troughs where a railway's piece meets a river's inside this cell
		private IEnumerator RiverCrossings(GameObject holder, CellPlan plan, float bodyRadius, float bodyScale)
		{
			int culverts = 0, troughs = 0;
			Transform group = null;
			foreach (CellPiece rail in plan.pieces)
			{
				if (!WorldCorridors.IsRailway(rail.kind) || rail.track == null || rail.editHeight == null)
				{
					continue;
				}
				foreach (CellPiece river in plan.pieces)
				{
					if (river.kind != ClaimKind.River || river.editHeight == null)
					{
						continue;
					}
					for (int a = 0; a + 1 < rail.points.Length; a++)
					{
						for (int b = 0; b + 1 < river.points.Length; b++)
						{
							if (!Meet(rail.points[a], rail.points[a + 1], river.points[b], river.points[b + 1], out float s, out float u) || !Inside(plan.corners, Vector2.Lerp(rail.points[a], rail.points[a + 1], s)))
							{
								continue;
							}
							// (a deck or a bore on both sides: a crossing by a portal still gets its trough)
							if (float.IsNaN(rail.editHeight[a]) && float.IsNaN(rail.editHeight[a + 1]) || rail.bore != null && rail.bore[a] && rail.bore[a + 1])
							{
								continue;
							}
							float track = Mathf.Lerp(rail.track[a], rail.track[a + 1], s);
							float bed = Mathf.Lerp(river.editHeight[b], river.editHeight[b + 1], u);
							bool culvert = track - bed >= CulvertOver;
							if (!culvert && track > bed - TroughUnder || culvert && (float.IsNaN(rail.editHeight[a]) || float.IsNaN(rail.editHeight[a + 1])))
							{
								continue;
							}
							IEnumerator making = CrossingTemplates(holder);
							while (making.MoveNext())
							{
								yield return making.Current;
							}
							if (!templates.TryGetValue("Rail Block", out GameObject block) || !block || !templates.TryGetValue("Rail Block Dark", out GameObject shade) || !shade)
							{
								yield break;
							}
							if (!group)
							{
								group = new GameObject("River Crossings") { layer = holder.layer }.transform;
								group.SetParent(holder.transform, false);
							}
							// The crossing on the base surface and the two lines' ways across it, flat there
							Vector3 Point(Vector2 local, float height) => host.Surface.Foot(plan.ToWorld(local)) * ((1 + height / bodyRadius) * bodyScale);
							Vector2 at = Vector2.Lerp(rail.points[a], rail.points[a + 1], s);
							Vector3 centre = Point(at, bed);
							Vector3 up = host.Surface.Up(centre);
							Vector3 along = Vector3.ProjectOnPlane(Point(rail.points[a + 1], track) - Point(rail.points[a], track), up).normalized;
							Vector3 flow = Vector3.ProjectOnPlane(Point(river.points[b + 1], bed) - Point(river.points[b], bed), up).normalized;
							float width = Mathf.Lerp(river.widths[b], river.widths[b + 1], u);
							float half = Mathf.Lerp(rail.editHalf[a], rail.editHalf[a + 1], s);
							Transform made = new GameObject(culvert ? $"Culvert {++culverts}" : $"Trough {++troughs}") { layer = holder.layer }.transform;
							made.SetParent(group, false);
							// (in the province's stone, as its river bridges' abutments and its streets' kerbs are, not the viaduct's white)
							Color stone = Heliopause.GeometryNodes.PathStyle.Stone(ProvinceOf(plan));
							CulvertLook look = new CulvertLook
							{
								wall = Tinted(block, stone * WallShade), dressed = Tinted(block, stone), footing = Tinted(block, stone * FootingShade), shade = shade,
							};
							if (culvert)
							{
								Culvert(made, look, centre, up, along, flow, width, half, track + CopingOver - bed);
							}
							else
							{
								Trough(made, look.wall, centre, up, along, flow, width, half, bed - track);
							}
							HumbleAbode.Appear.On(made.gameObject);
							Spent(3);
							yield return null;
						}
					}
				}
			}
		}

		/// A culvert's two faces, each where the stream meets the bank's face beside the line (a bed's half width out and the
		/// face's reach), turned to face out along the line's side: `height` is the bank's top over the bed. The headwall must
		/// be the bank's whole height, as the ground stops the bank square over the channel (WorldGroundEdits.Culverts); it is
		/// one plain stone wall with the opening framed in it, a coping along its top, and wing walls stepping down beside the
		/// stream rather than leaning slabs
		private void Culvert(Transform made, CulvertLook look, Vector3 centre, Vector3 up, Vector3 along, Vector3 flow, float width, float half, float height)
		{
			Vector3 side = Vector3.Cross(up, along);
			float skew = Vector3.Dot(flow, side);
			skew = Mathf.Abs(skew) < LeastSkew ? (skew < 0 ? -LeastSkew : LeastSkew) : skew;
			// (out past the ramp the ground's mesh makes of the bank's square face, so the opening stands clear of it)
			float face = half + WorldGroundEdits.CulvertFace + FaceRamp;
			// (a stream crossing at a slant meets the face over a longer stretch of it)
			float opening = Mathf.Clamp((width + 0.6f) / Mathf.Abs(skew), 1.8f, 8), tall = Mathf.Clamp(height - 1.2f, 1.4f, 2.6f);
			float reach = (width / 2 + CulvertBanks) / Mathf.Abs(skew) + 1;
			Opening[] openings = { new Opening { middle = 0, width = opening, tall = tall } };
			foreach (int s in new[] { -1, 1 })
			{
				// Where the stream reaches this face, and a frame there: x along the face, y up from the bed, z out from the bank
				Vector3 mouth = centre + flow * (s * face / skew);
				Matrix4x4 frame = Matrix4x4.TRS(mouth, Quaternion.LookRotation(side * s, up), Vector3.one);
				string which = s < 0 ? "Near" : "Far";
				Headwall(made, look, frame, reach, height, openings, which);
				Block(made, look.wall, frame, new Vector3(-reach, height - CopingOver - 0.4f, -FaceRamp - 1), new Vector3(2 * reach, 0.4f, FaceRamp + 1 - WallThick), $"{which} Top Slab");
				Block(made, look.dressed, frame, new Vector3(-reach - 0.15f, height, -WallThick - 0.15f), new Vector3(2 * reach + 0.3f, 0.25f, WallThick + 0.3f), $"{which} Coping");
				Block(made, look.shade, frame, new Vector3(-opening / 2, -0.3f, -WallThick - 1), new Vector3(opening, tall + 0.3f, 1), $"{which} Barrel");
				Block(made, look.footing, frame, new Vector3(-opening / 2 - Surround, -0.45f, 0), new Vector3(opening + 2 * Surround, 0.4f, 1.5f), $"{which} Apron");
				// The wing walls run out from the headwall's ends along the edges of the stream's channel and banks, where the
				// bank stops (WorldGroundEdits.Edited), both turned with the stream, their tops stepping down with the bank's 1 in 2
				// to the ground at the channel's lip: upright courses, as a masonry wing wall is
				Vector3 outward = flow * (Vector3.Dot(flow, side * s) >= 0 ? 1 : -1);
				float yaw = Mathf.Clamp(Vector3.SignedAngle(side * s, outward, up), -60, 60);
				float drop = Mathf.Max(0.3f, height - ChannelLip);
				float length = Mathf.Clamp(2 * drop / Mathf.Cos(yaw * Mathf.Deg2Rad), 1.5f, 14);
				int steps = Mathf.Clamp(Mathf.CeilToInt(length / WingStep), 1, 5);
				float step = length / steps;
				foreach (int end in new[] { -1, 1 })
				{
					Matrix4x4 wing = frame * Matrix4x4.TRS(new Vector3(end * reach, 0, 0), Quaternion.Euler(0, yaw, 0), Vector3.one);
					float inner = end < 0 ? 0 : -WingThick;
					string named = $"{which} Wing Wall, {(end < 0 ? "Left" : "Right")}";
					for (int i = 0; i < steps; i++)
					{
						float top = height - drop * i / steps;
						Block(made, look.wall, wing, new Vector3(inner, -Footing, i * step), new Vector3(WingThick, top + Footing, step), $"{named}, Course {i + 1}");
						Block(made, look.dressed, wing, new Vector3(inner - 0.08f, top, i * step), new Vector3(WingThick + 0.16f, 0.2f, step), $"{named}, Cap {i + 1}");
					}
				}
			}
		}

		/// A headwall across a face from -reach to reach, from its footing to the bank's top, with its openings left in it, each
		/// framed by jambs and a head of dressed stone standing a little proud. Openings are in order along the face
		private void Headwall(Transform made, CulvertLook look, Matrix4x4 frame, float reach, float height, Opening[] openings, string which)
		{
			float from = -reach;
			for (int k = 0; k <= openings.Length; k++)
			{
				float to = k < openings.Length ? openings[k].middle - openings[k].width / 2 - Surround : reach;
				if (to - from > 0.01f)
				{
					Block(made, look.wall, frame, new Vector3(from, -Footing, -WallThick), new Vector3(to - from, height + Footing, WallThick), $"{which} Headwall {k + 1}");
				}
				if (k == openings.Length)
				{
					break;
				}
				Opening o = openings[k];
				float left = o.middle - o.width / 2, right = o.middle + o.width / 2;
				float head = o.tall + Surround;
				if (height - head > 0.01f)
				{
					Block(made, look.wall, frame, new Vector3(left - Surround, head, -WallThick), new Vector3(o.width + 2 * Surround, height - head, WallThick), $"{which} Headwall over Opening {k + 1}");
				}
				Block(made, look.dressed, frame, new Vector3(left - Surround, -Footing, -WallThick), new Vector3(Surround, o.tall + Footing, WallThick + Proud), $"{which} Opening {k + 1}, Left Jamb");
				Block(made, look.dressed, frame, new Vector3(right, -Footing, -WallThick), new Vector3(Surround, o.tall + Footing, WallThick + Proud), $"{which} Opening {k + 1}, Right Jamb");
				Block(made, look.dressed, frame, new Vector3(left - Surround, o.tall, -WallThick), new Vector3(o.width + 2 * Surround, Mathf.Min(Surround, height - o.tall), WallThick + Proud), $"{which} Opening {k + 1}, Head");
				from = right + Surround;
			}
		}

		/// A trough carrying the stream over the cutting, along the stream, from one side of the cutting to the other at the
		/// bed's level: `depth` is how far under the bed the track is, so how far out the cutting's faces have reached there
		private void Trough(Transform made, GameObject block, Vector3 centre, Vector3 up, Vector3 along, Vector3 flow, float width, float half, float depth)
		{
			Vector3 side = Vector3.Cross(up, along);
			float skew = Mathf.Max(LeastSkew, Mathf.Abs(Vector3.Dot(flow, side)));
			float reach = (half + depth / WorldGroundEdits.RailFace + TroughBearing) / skew;
			float inner = width + 0.4f;
			Matrix4x4 frame = Matrix4x4.TRS(centre, Quaternion.LookRotation(flow, up), Vector3.one);
			Block(made, block, frame, new Vector3(-inner / 2 - TroughSide, -TroughFloor, -reach), new Vector3(inner + 2 * TroughSide, TroughFloor, 2 * reach), "Floor");
			Block(made, block, frame, new Vector3(-inner / 2 - TroughSide, 0, -reach), new Vector3(TroughSide, TroughWall, 2 * reach), "Left Wall");
			Block(made, block, frame, new Vector3(inner / 2, 0, -reach), new Vector3(TroughSide, TroughWall, 2 * reach), "Right Wall");
			// Its edge beams, deeper than the floor, and an abutment under each end on the ground past the cutting's top
			Block(made, block, frame, new Vector3(-inner / 2 - TroughSide, -TroughFloor - 0.7f, -reach), new Vector3(TroughSide + 0.2f, 0.7f, 2 * reach), "Left Beam");
			Block(made, block, frame, new Vector3(inner / 2 - 0.2f, -TroughFloor - 0.7f, -reach), new Vector3(TroughSide + 0.2f, 0.7f, 2 * reach), "Right Beam");
			foreach (int end in new[] { -1, 1 })
			{
				float from = end < 0 ? -reach : reach - TroughBearing;
				Block(made, block, frame, new Vector3(-inner / 2 - 0.8f, -TroughFloor - 4, from), new Vector3(inner + 1.6f, 4, TroughBearing), end < 0 ? "Upstream Abutment" : "Downstream Abutment");
			}
		}

		/// A block's copy stretched to a box in a frame: from its least corner, so big
		private void Block(Transform parent, GameObject template, Matrix4x4 frame, Vector3 least, Vector3 size, string label)
		{
			pool ??= new TemplatePool(transform, "Spare Trees and Signposts");
			GameObject go = pool.Get(template, parent);
			go.name = label;
			// (the frame is in the planet's space, the cell holder's own, as its group and the crossing's object stand at its origin)
			go.transform.localPosition = frame.MultiplyPoint3x4(least);
			go.transform.localRotation = frame.rotation;
			go.transform.localScale = size;
		}

		/// Whether two segments in a cell's frame cross, and how far along each
		private static bool Meet(Vector2 a0, Vector2 a1, Vector2 b0, Vector2 b1, out float s, out float u)
		{
			s = u = 0;
			Vector2 r = a1 - a0, q = b1 - b0;
			float cross = r.x * q.y - r.y * q.x;
			if (Mathf.Abs(cross) < 1e-9f)
			{
				return false;
			}
			Vector2 d = b0 - a0;
			s = (d.x * q.y - d.y * q.x) / cross;
			u = (d.x * r.y - d.y * r.x) / cross;
			return s >= 0 && s <= 1 && u >= 0 && u <= 1;
		}

		/// Whether a point in a cell's frame lies inside its corners, so a crossing reaching two cells is built once
		private static bool Inside(Vector2[] corners, Vector2 point)
		{
			bool inside = false;
			for (int i = 0, j = corners.Length - 1; i < corners.Length; j = i++)
			{
				if ((corners[i].y > point.y) != (corners[j].y > point.y)
					&& point.x < (corners[j].x - corners[i].x) * (point.y - corners[i].y) / (corners[j].y - corners[i].y) + corners[i].x)
				{
					inside = !inside;
				}
			}
			return inside;
		}
	}
}
