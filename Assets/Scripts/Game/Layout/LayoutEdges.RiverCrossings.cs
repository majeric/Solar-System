using System.Collections;
using System.Collections.Generic;
using GeometryNodes;
using Heliopause.GeometryNodes;
using UnityEngine;

namespace Layout
{
	/// Where a railway crosses a river in a cell, what carries one over the other (Majeric, 2026-11-04: "The train needs a
	/// bridge... or the river needs some sort of diversion pipe or something"), found from the cell's own pieces of both. On a
	/// bank over a stream, the kit's Bank Face (docs/intersections-kit.md, pieces 10 to 12; Majeric, 2026-11-11: "a clean culvert
	/// thatt directs the river... and two pathway tunnels under the bridge"): a stone headwall at each toe of the bank with the
	/// stream's segmental arch in it, a barrel between, an apron and short wing walls, the bank's turf running down over it to the
	/// coping line (WorldGroundEdits cuts the bank to BankFace.CutPast). Under a stream, in a cutting, a trough carrying the stream
	/// over the line on an abutment at each side, the river's own water standing in it, from stretched copies of a metre block. A
	/// bridge is the line's viaduct deck, drawn with the rest of the line; a bore needs nothing
	public partial class LayoutEdges
	{
		private GeometryGraph crossingBlock, bankFace;

		/// How far over the river's bed the track must stand for a Bank Face under it (a low arch, at the least), and under the bed
		/// for a trough over it (m): what RailAlignment fits the line to, less a little
		internal const float CulvertOver = RailAlignment.LowCulvert - 0.2f, TroughUnder = 4;

		/// The bank's slope as the ground edits make it (GroundEditSettings.SideSlope, 2 on Humble Abode): the Bank Face's
		/// headwalls stand where the ground stops the bank, so the two must agree
		private const float BankSlope = 2;

		/// Passages for riverside walks: the ground cuts the bank over the walks' band beside the stream where one could stand
		/// (WorldGroundEdits, BankFace.WalkBand) and a river walk stops at the face's outer side (WorldStreets.Asked). Off, a Bank
		/// Face has the stream's arch alone and a plain wall over the band
		public static bool PassagesCut = true;

		/// How far from a crossing a river walk's end is taken as the walk wanting to pass under the line there (m): the walk stops
		/// short of the railway's claim and its verge (WorldStreets.Asked), about 15 m from the line on a bank
		private const float WalkReach = 30;

		/// How far past the face's outer side a river walk's end may stop and still arrive at its Passage (m): the walk stops at the
		/// railway's claim until the streets are laid again with the face's reach (WorldStreets.ToPassages)
		private const float WalkArrives = 6;

		/// How much darker than the province's stone a trough is
		internal const float WallShade = 0.9f;

		/// A trough's walls' height over the bed and thickness, its floor's depth, and how far it rests on the ground past the
		/// top of the cutting's faces (m)
		private const float TroughWall = 1.7f, TroughSide = 0.3f, TroughFloor = 0.5f, TroughBearing = 2;

		/// The smallest share of a crossing's skew counted for a trough, so a stream running nearly along the line doesn't
		/// stretch it out of reach
		private const float LeastSkew = 0.35f;

		/// The steepest skew a Bank Face is built to (degrees, the kit's 0 to 45): a stream crossing more steeply has its arch
		/// turned to 45
		internal const float SteepestSkew = 45;

		private void LoadCrossingGraphs()
		{
			crossingBlock = FeatureGraph("World/Rail/Rail Block");
			bankFace = FeatureGraph("World/Rail/Rail Bank Face");
		}

		/// The block's template, evaluated once
		private IEnumerator CrossingTemplates(GameObject holder)
		{
			if (templates.ContainsKey("Rail Block") || !crossingBlock)
			{
				yield break;
			}
			GraphJob job = GraphJob.Start(crossingBlock, new Dictionary<string, object>(), Matrix4x4.identity, realise: true);
			while (!job.IsDone)
			{
				yield return FrameBudget.Wait;
			}
			GeometryOutput output = job.Result != null && job.Failure == null ? GeometryOutput.From(job.Result) : null;
			// (drawn from its Ada3D bake where there is one: Ada3DBaked)
			Ada3DBaked.Swap(output, "World/Rail/Rail Block");
			MakeTemplate("Rail Block", output, holder.layer);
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

		/// The materials of a Bank Face: its stone on the default, its lamps' glass, a Passage's floor in the paths' material
		internal static Material[] BankFaceSlots
		{
			get
			{
				if (bankFaceSlots == null)
				{
					bankFaceSlots = (Material[])BridgeSlots.Clone();
					bankFaceSlots[4] = RailMaterial("Rail Lamp");
				}
				return bankFaceSlots;
			}
		}

		private static Material[] bankFaceSlots;

		/// The Bank Faces and troughs where a railway's piece meets a river's inside this cell
		private IEnumerator RiverCrossings(GameObject holder, CellPlan plan, float bodyRadius, float bodyScale)
		{
			int faces = 0, troughs = 0;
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
							// (the kit's 1a: from 6 m a viaduct, whose stretch has no bed and is skipped above; under it a Bank Face down to
							// RailAlignment's least; under the bed a trough)
							bool bank = track - bed >= CulvertOver;
							if (!bank && track > bed - TroughUnder || bank && (float.IsNaN(rail.editHeight[a]) || float.IsNaN(rail.editHeight[a + 1])))
							{
								continue;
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
							// (in the province's stone, as its river bridges' abutments and its streets' kerbs are, not the viaduct's white)
							string province = ProvinceOf(plan);
							Color stone = PathStyle.Stone(province);
							if (bank)
							{
								if (!bankFace)
								{
									continue;
								}
								float bedHere = bed;
								IEnumerator building = BankFaceAt(group, plan, at, local => Point(local, bedHere), centre, up, along, flow, width, half, track - bed, stone, province, ++faces);
								while (building.MoveNext())
								{
									yield return building.Current;
								}
								continue;
							}
							IEnumerator making = CrossingTemplates(holder);
							while (making.MoveNext())
							{
								yield return making.Current;
							}
							if (!templates.TryGetValue("Rail Block", out GameObject block) || !block)
							{
								continue;
							}
							Transform made = new GameObject($"Trough {++troughs}") { layer = holder.layer }.transform;
							made.SetParent(group, false);
							Trough(made, Tinted(block, stone * WallShade), centre, up, along, flow, width, half, bed - track);
							HumbleAbode.Appear.On(made.gameObject);
							Spent(3);
							yield return null;
						}
					}
				}
			}
		}

		/// A Bank Face where the line on its bank crosses a stream (`over` the track over the stream's bed): the frame stands on the
		/// bed under the line's middle, x along the line and z across it, the stream sheared through at its skew. The headwalls'
		/// inner faces stand where the ground stops the bank (BankFace.CutPast, as WorldGroundEdits cuts it); the face reaches over
		/// the stream's channel and banks, which the ground cuts square. A riverside walk ending near the crossing on a bank asks
		/// for a Passage there by the kit's 1b, built once the ground and the walk are ready for it (PassagesCut)
		private IEnumerator BankFaceAt(Transform group, CellPlan plan, Vector2 at, System.Func<Vector2, Vector3> onBed, Vector3 centre, Vector3 up, Vector3 along, Vector3 flow, float width, float half,
			float over, Color stone, string province, int number)
		{
			Vector3 side = Vector3.Cross(up, along);
			Quaternion rotation = Quaternion.LookRotation(side, up);
			Vector3 right = rotation * Vector3.right;
			// (the stream's way through, turned to run out along +z; its skew off square to the line, up to the kit's steepest)
			if (Vector3.Dot(flow, side) < 0)
			{
				flow = -flow;
			}
			float skew = Mathf.Clamp(Mathf.Atan2(Vector3.Dot(flow, right), Vector3.Dot(flow, side)) * Mathf.Rad2Deg, -SteepestSkew, SteepestSkew);
			// (square across the stream in the frame, towards the face's +x: a walk's side and its distance from the water)
			Vector3 across = right * Mathf.Cos(skew * Mathf.Deg2Rad) - side * Mathf.Sin(skew * Mathf.Deg2Rad);
			Dictionary<string, object> inputs = BankFaceInputs(plan, width, half, over, skew, stone, province, out float inner, out float reach);
			float banks = width / 2 + RiverMargin(plan);
			string passages = Passages(plan, at, end => Vector3.Dot(onBed(end) - centre, across), end => Mathf.Abs(Vector3.Dot(onBed(end) - centre, side)), over, banks, reach,
				inner + BankFace.Thick, inputs);
			string label = $"Bank Face {number}{(over < BankFace.StandardOver ? ", Low Arch" : "")}{passages}";
			GraphJob job = GraphJob.Start(bankFace, inputs, Matrix4x4.identity, realise: true);
			while (!job.IsDone)
			{
				yield return FrameBudget.Wait;
			}
			if (job.Result == null || job.Failure != null || !group)
			{
				yield break;
			}
			GameObject go = new GameObject(label) { layer = group.gameObject.layer };
			go.transform.SetParent(group, false);
			// (the frame is in the planet's space, the cell holder's own, as its group stands at its origin)
			go.transform.localPosition = centre;
			go.transform.localRotation = rotation;
			GeometryOutput.From(job.Result).Build(go.transform, BankFaceSlots, colliders: true, layer: go.layer);
			HumbleAbode.Appear.On(go);
			Spent(3);
		}

		/// What a Bank Face's graph is given for a stream this wide under track this far over its bed, with no Passage asked: and
		/// where its headwalls' inner faces stand from the line, and how far the face reaches from the stream (m). One rule for
		/// every world that stands one
		internal static Dictionary<string, object> BankFaceInputs(CellPlan plan, float width, float half, float over, float skew, Color stone, string province, out float inner,
			out float reach)
		{
			bool town = plan.settlement >= 0;
			float span = BankFace.Span(width, town);
			float coping = BankFace.FaceCoping(width, over);
			inner = half + BankFace.CutPast(width, over, BankSlope, WorldGroundEdits.CulvertFace);
			// (the ground cuts the bank over the channel and its banks, the river's margin as the claims and ground edits have it, and
			// over the walks' band beyond where a Passage could stand)
			reach = width / 2 + RiverMargin(plan) + (BankFace.CutsWalkBand(over) ? BankFace.WalkBand : 0);
			return new Dictionary<string, object>
			{
				["Span"] = span, ["Springing"] = BankFace.StreamSpringing(over, BankFace.Span(width, false)), ["Inner"] = inner, ["Left End"] = reach, ["Right End"] = reach,
				["Skew"] = skew, ["Least Coping"] = coping, ["Stone"] = stone, ["Surface"] = StripColour("River walk", province), ["Lamps"] = town, ["Colliders"] = true,
			};
		}

		/// Where a Bank Face stands, in a cell plan's frame, for the ground opened round it (LayoutCellGround) and the riverbed kept
		/// off its bank (LayoutRivers): the crossing, square across the line, square across the stream, the headwalls' inner faces
		/// from the line, and how far the face and the stream's banks reach from the stream (m)
		public sealed class BankFaceSite
		{
			public CellPlan plan;
			public Vector2 at, side, across;
			public float inner, reach, banks;

			/// How far a point (in the plan's frame) is from the line, square to it, and from the stream, square to it
			public void Measure(Vector2 local, out float fromLine, out float fromStream)
			{
				fromLine = Mathf.Abs(Vector2.Dot(local - at, side));
				fromStream = Mathf.Abs(Vector2.Dot(local - at, across));
			}

			/// Whether a point (in the plan's frame) lies where the ground's mesh steps down over the cut at a headwall: a small
			/// triangle's reach either side of its inner face, inside the wall's 2 m, along the whole face
			public bool InCut(Vector2 local)
			{
				Measure(local, out float fromLine, out float fromStream);
				return fromStream <= reach && fromLine >= inner - CutBehind && fromLine <= inner + CutBeyond;
			}

			/// Whether a point (in the plan's frame) lies on the bank between the headwalls' outer faces, over the stream's banks
			public bool OnBank(Vector2 local) => Near(local, 0);

			/// Whether a point (in the plan's frame) lies over the stream's banks within this far past the headwalls' outer faces
			public bool Near(Vector2 local, float past)
			{
				Measure(local, out float fromLine, out float fromStream);
				return fromStream <= banks && fromLine <= inner + BankFace.Thick + past;
			}
		}

		/// How far behind and in front of a headwall's inner face the ground is opened (m): the middles of the 2 m fine ground's
		/// triangles across the cut lie within; the coping's back covers what is behind (BankFace.Backing), the wall what is in front
		private const float CutBehind = 1.0f, CutBeyond = 1.5f;

		/// The Bank Faces a cell's plan builds (those whose crossing lies inside it; any its pieces meet in, unless own), by the rules
		/// RiverCrossings builds them by
		public static List<BankFaceSite> BankFaceSites(CellPlan plan, bool own = true)
		{
			List<BankFaceSite> sites = new List<BankFaceSite>();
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
							if (!Meet(rail.points[a], rail.points[a + 1], river.points[b], river.points[b + 1], out float s, out float u) || own && !Inside(plan.corners, Vector2.Lerp(rail.points[a], rail.points[a + 1], s))
								|| float.IsNaN(rail.editHeight[a]) || float.IsNaN(rail.editHeight[a + 1]) || rail.bore != null && (rail.bore[a] || rail.bore[a + 1]))
							{
								continue;
							}
							float over = Mathf.Lerp(rail.track[a], rail.track[a + 1], s) - Mathf.Lerp(river.editHeight[b], river.editHeight[b + 1], u);
							if (over < CulvertOver)
							{
								continue;
							}
							float width = Mathf.Lerp(river.widths[b], river.widths[b + 1], u);
							Vector2 along = (rail.points[a + 1] - rail.points[a]).normalized, flow = (river.points[b + 1] - river.points[b]).normalized;
							sites.Add(new BankFaceSite
							{
								plan = plan, at = Vector2.Lerp(rail.points[a], rail.points[a + 1], s), side = new Vector2(-along.y, along.x), across = new Vector2(-flow.y, flow.x),
								inner = Mathf.Lerp(rail.editHalf[a], rail.editHalf[a + 1], s) + BankFace.CutPast(width, over, BankSlope, WorldGroundEdits.CulvertFace),
								reach = width / 2 + river.margin + (BankFace.CutsWalkBand(over) ? BankFace.WalkBand : 0), banks = width / 2 + river.margin,
							});
						}
					}
				}
			}
			return sites;
		}

		/// The river's margin either side of its water that the ground edits cut as its banks (ClaimSettings.RiverBank), from the
		/// plan's river piece
		private static float RiverMargin(CellPlan plan)
		{
			foreach (CellPiece piece in plan.pieces)
			{
				if (piece.kind == ClaimKind.River)
				{
					return piece.margin;
				}
			}
			return 4;
		}

		/// The Passages a crossing asks for (docs/intersections-kit.md, 1b): only where a river walk of the cell's plan arrives at the
		/// face, with the line high enough over the walk's ground for one: the walk's end in the walks' band beside the stream (from
		/// its banks to the face's end), near the face's outer side, its other end further from the line. across gives a point's
		/// distance from the water, square to it, signed by the face's side; fromLine its distance from the line. Sets the Bank Face's
		/// inputs when PassagesCut, and says in the label what was asked
		private static string Passages(CellPlan plan, Vector2 at, System.Func<Vector2, float> across, System.Func<Vector2, float> fromLine, float over, float banks, float reach,
			float face, Dictionary<string, object> inputs)
		{
			string asked = "";
			foreach (CellPath path in plan.paths)
			{
				if (path.kind != PathKind.RiverWalk)
				{
					continue;
				}
				foreach ((Vector2 end, Vector2 other) in new[] { (path.a, path.b), (path.b, path.a) })
				{
					if ((end - at).sqrMagnitude > WalkReach * WalkReach)
					{
						continue;
					}
					float offset = across(end), near = fromLine(end);
					if (Mathf.Abs(offset) < banks - 1 || Mathf.Abs(offset) > reach + 1 || near > face + WalkArrives || fromLine(other) <= near)
					{
						continue;
					}
					string name = offset < 0 ? "Left" : "Right";
					if (asked.Contains(name) || !BankFace.Passage(over - BankFace.Lip, out float floor, out float headroom))
					{
						continue;
					}
					asked += $", {name} Passage{(floor < 0 ? " (walk lowered)" : "")}{(PassagesCut ? "" : " asked")}";
					if (PassagesCut)
					{
						inputs[$"{name} Passage"] = Mathf.Abs(offset);
						inputs[$"{name} Floor"] = BankFace.Lip + floor;
						inputs[$"{name} Headroom"] = headroom;
					}
				}
			}
			return asked;
		}

		/// A trough carrying the stream over the cutting, along the stream, from one side of the cutting to the other at the
		/// bed's level: `depth` is how far under the bed the track is, so how far out the cutting's faces have reached there
		private void Trough(Transform made, GameObject block, Vector3 centre, Vector3 up, Vector3 along, Vector3 flow, float width, float half, float depth)
		{
			Matrix4x4 frame = Matrix4x4.TRS(centre, Quaternion.LookRotation(flow, up), Vector3.one);
			foreach ((string label, Vector3 least, Vector3 size) in TroughBlocks(up, along, flow, width, half, depth))
			{
				Block(made, block, frame, least, size, label);
			}
		}

		/// A trough's blocks, each from its least corner and so big, in the frame that looks along the stream from the crossing on
		/// its bed: the floor, the walls, the edge beams, and an abutment under each end. One rule for every world that stands one
		internal static List<(string label, Vector3 least, Vector3 size)> TroughBlocks(Vector3 up, Vector3 along, Vector3 flow, float width, float half, float depth)
		{
			Vector3 side = Vector3.Cross(up, along);
			float skew = Mathf.Max(LeastSkew, Mathf.Abs(Vector3.Dot(flow, side)));
			float reach = (half + depth / WorldGroundEdits.RailFace + TroughBearing) / skew;
			float inner = width + 0.4f;
			List<(string label, Vector3 least, Vector3 size)> blocks = new List<(string label, Vector3 least, Vector3 size)>
			{
				("Floor", new Vector3(-inner / 2 - TroughSide, -TroughFloor, -reach), new Vector3(inner + 2 * TroughSide, TroughFloor, 2 * reach)),
				("Left Wall", new Vector3(-inner / 2 - TroughSide, 0, -reach), new Vector3(TroughSide, TroughWall, 2 * reach)),
				("Right Wall", new Vector3(inner / 2, 0, -reach), new Vector3(TroughSide, TroughWall, 2 * reach)),
				// Its edge beams, deeper than the floor, and an abutment under each end on the ground past the cutting's top
				("Left Beam", new Vector3(-inner / 2 - TroughSide, -TroughFloor - 0.7f, -reach), new Vector3(TroughSide + 0.2f, 0.7f, 2 * reach)),
				("Right Beam", new Vector3(inner / 2 - 0.2f, -TroughFloor - 0.7f, -reach), new Vector3(TroughSide + 0.2f, 0.7f, 2 * reach)),
			};
			foreach (int end in new[] { -1, 1 })
			{
				float from = end < 0 ? -reach : reach - TroughBearing;
				blocks.Add((end < 0 ? "Upstream Abutment" : "Downstream Abutment", new Vector3(-inner / 2 - 0.8f, -TroughFloor - 4, from), new Vector3(inner + 1.6f, 4, TroughBearing)));
			}
			return blocks;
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
		internal static bool Meet(Vector2 a0, Vector2 a1, Vector2 b0, Vector2 b1, out float s, out float u)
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
		internal static bool Inside(Vector2[] corners, Vector2 point)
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
