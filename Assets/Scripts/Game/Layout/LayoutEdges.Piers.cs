using System.Collections.Generic;
using GeometryNodes;
using Heliopause.GeometryNodes;
using UnityEngine;

namespace Layout
{
	/// A viaduct's piers and arches (docs/intersections-kit.md, piece 13): where its spacing wants piers (RailPiers), moved off the ways,
	/// rivers and other railways by rule (RailPierSpots), each a stone pier, a stone arcade's pier or a tower with its girder, all in the
	/// province's stone (PathStyle.Stone). Between two piers a bay is an arch where its span is short and the room under the deck lets an
	/// arch clear what passes under it, else the deck spans it; in a town some arches that nothing passes under hold a shop (Majeric chose
	/// shops in the arches). A pier that would stand in a way running along under the line stands as a straddle, two legs and a lintel
	/// over the way, or is left out
	public partial class LayoutEdges
	{
		/// What a pier was placed as, for the bays between piers
		private struct PlacedPier
		{
			public float point;
			public RailPier kind;
			public Vector3 top, ground, up;
		}

		/// The piers under a viaduct run's deck (its points from deckFirst to deckLast): the run's plan points, their
		/// directions and ground, and the spacing's piers as (run point, plan point); none on a river bridge's points (skip),
		/// which the bridge kit carries (LayoutEdges.RailBridges)
		private void Piers(Transform holder, CellPlan plan, Vector3[] railPoints, Vector3[] directions, Vector3[] ground, int from, List<(int at, int point)> piers, int deckFirst,
			int deckLast, string what, bool[] skip = null)
		{
			if (piers.Count == 0)
			{
				return;
			}
			// The piece's points from the run's: a run point p is the piece's point p + start
			CellPiece piece = PieceAt(plan, piers[0].point, directions[from + piers[0].at]);
			int start = piece != null ? piers[0].point - piece.firstPoint - piers[0].at : 0;
			List<(int point, RailPier kind)> wanted = new List<(int, RailPier)>();
			foreach ((int p, int point) in piers)
			{
				RailPier kind = p < deckFirst || p > deckLast || skip != null && skip[p] ? RailPier.None : RailPiers.At(point, railPoints[p].magnitude - ground[from + p].magnitude);
				if (kind != RailPier.None)
				{
					wanted.Add((point - (piece?.firstPoint ?? 0), kind));
				}
			}
			// (no piece found: the piers stand where the spacing put them, as before)
			List<float> straddles = new List<float>();
			List<(float point, RailPier kind)> placed = piece != null
				? RailPierSpots.Placed(plan, piece, wanted, start + deckFirst, start + deckLast, null, straddles)
				: wanted.ConvertAll(w => ((float)w.point, w.kind));
			Color stone = PathStyle.Stone(ProvinceOf(plan));
			int layer = holder.gameObject.layer;
			int count = railPoints.Length;
			List<PlacedPier> standing = new List<PlacedPier>();
			foreach ((float k, RailPier kind) in placed)
			{
				// A pier moved between two points stands on a line of three through it, the ground under it between theirs
				float at = piece != null ? k - start : k - piers[0].point + piers[0].at;
				int p = Mathf.Clamp(Mathf.FloorToInt(at), 0, count - 1), q = Mathf.Min(p + 1, count - 1);
				float f = at - p;
				Vector3 here = Vector3.Lerp(railPoints[p], railPoints[q], f);
				Vector3[] line = { railPoints[Mathf.Max(f > 0 ? p : p - 1, 0)], here, railPoints[q] };
				Vector3 under = Vector3.Lerp(ground[from + p], ground[from + q], f);
				string label = $"{(kind == RailPier.Tower ? "Tower" : "Pier")} {p + 1}{(f > 0 ? " and a half" : "")} of {what}";
				bool stood = kind == RailPier.Tower ? StoneTower(holder, line, under, label, stone) : StonePier(holder, line, under, label, stone, layer);
				if (stood)
				{
					Vector3 up = host.Surface.Up(here);
					standing.Add(new PlacedPier { point = k, kind = kind, top = here - up * DeckDepth, ground = under, up = up });
				}
			}
			if (piece != null)
			{
				Bays(holder, plan, piece, standing, what, stone, layer);
				foreach (float k in straddles)
				{
					float at = k - start;
					int p = Mathf.Clamp(Mathf.FloorToInt(at), 0, count - 1), q = Mathf.Min(p + 1, count - 1);
					Straddle(holder, plan, piece, k, Vector3.Lerp(railPoints[p], railPoints[q], at - p), Vector3.Lerp(ground[from + p], ground[from + q], at - p), $"Straddle {p + 1} of {what}",
						stone, layer);
				}
			}
		}

		/// The viaduct deck graph's inputs for a cell: its province's stone (the deck and parapets, as the piers and arches)
		private static Dictionary<string, object> ViaductInputs(CellPlan plan) => new Dictionary<string, object> { ["Stone"] = PathStyle.Stone(ProvinceOf(plan)) };

		/// A part of the viaduct kit in a stone, made once per stone (it's a few hundred faces, made here rather than by a graph job, so the
		/// piers need no wait); null if it can't be made
		private GameObject KitTemplate(ViaductKit.Part part, Color stone, int layer)
		{
			string key = $"Viaduct {part} in {ColorUtility.ToHtmlStringRGB(stone)}";
			if (templates.TryGetValue(key, out GameObject made))
			{
				return made;
			}
			GraphResult result = new GraphResult { Geometry = ViaductKit.Build(part, stone, true) };
			MakeTemplate(key, GeometryOutput.From(result), layer);
			return templates.TryGetValue(key, out made) ? made : null;
		}

		/// A copy of a template at a place, turned and scaled, named, dissolving in
		private void Copy(Transform holder, GameObject template, string label, Vector3 at, Quaternion turned, Vector3 scale)
		{
			pool ??= new TemplatePool(transform, "Spare Trees and Signposts");
			GameObject go = pool.Get(template, holder);
			go.name = label;
			go.transform.localPosition = at;
			go.transform.localRotation = turned;
			go.transform.localScale = scale;
			HumbleAbode.Appear.On(go);
		}

		/// A stone pier under the deck at the middle of three line points, stretched down to the ground and into it, turned across the line
		/// (as Pier, from the kit in the province's stone); false where the deck is too near the ground for one
		private bool StonePier(Transform holder, Vector3[] line, Vector3 ground, string label, Color stone, int layer)
		{
			GameObject template = KitTemplate(ViaductKit.Part.Pier, stone, layer);
			if (!template)
			{
				return false;
			}
			Vector3 up = host.Surface.Up(line[1]);
			Vector3 top = line[1] - up * DeckDepth;
			float height = host.Surface.Level(top) - host.Surface.Level(ground) + PierSink;
			if (height < PierSink + 1)
			{
				return false;
			}
			Vector3 along = Vector3.ProjectOnPlane(line[2] - line[0], up);
			Copy(holder, template, label, top, Quaternion.LookRotation(along.sqrMagnitude > 1e-6f ? along : Vector3.Cross(up, Vector3.up), up), new Vector3(1, height, 1));
			return true;
		}

		/// A tall viaduct's tower and its girder (as Tower), in the province's stone
		private bool StoneTower(Transform holder, Vector3[] line, Vector3 ground, string label, Color stone)
		{
			if (!templates.TryGetValue("Rail Tall Pier", out GameObject tower) || !tower || !templates.TryGetValue("Rail Pier Head", out GameObject head) || !head)
			{
				return false;
			}
			Vector3 up = host.Surface.Up(line[1]);
			Vector3 top = line[1] - up * DeckDepth;
			Vector3 along = line[2] - line[0];
			Copy(holder, Tinted(tower, stone), label, top, Quaternion.LookRotation(Vector3.ProjectOnPlane(along, up), up), new Vector3(1, host.Surface.Level(top) - host.Surface.Level(ground) + PierSink, 1));
			Copy(holder, Tinted(head, stone), label + " Head", top, Quaternion.LookRotation(along, up), Vector3.one);
			return true;
		}

		/// The bays between neighbouring piers: an arch where its span is short enough and the room under the deck lets it clear whatever
		/// passes under (a way's headroom, RailPierSpots.Headroom); otherwise the deck spans the bay alone. In a town, two arches in
		/// three that nothing passes under, on level ground with the room for a shop, hold one
		private void Bays(Transform holder, CellPlan plan, CellPiece piece, List<PlacedPier> standing, string what, Color stone, int layer)
		{
			int arches = 0;
			for (int j = 0; j + 1 < standing.Count; j++)
			{
				PlacedPier a = standing[j], b = standing[j + 1];
				if (a.kind == RailPier.Tower || b.kind == RailPier.Tower)
				{
					continue;
				}
				Vector3 up = (a.up + b.up).normalized;
				Vector3 along = Vector3.ProjectOnPlane(b.top - a.top, up);
				float clear = along.magnitude - ViaductKit.PierThick;
				// (the bay's top level with the higher pier's head, under the deck's slab at the lower one: no slit under the deck)
				float level = Mathf.Max(host.Surface.Level(a.top), host.Surface.Level(b.top));
				float footing = Mathf.Max(host.Surface.Level(a.ground), host.Surface.Level(b.ground));
				float upScale = ViaductKit.ArchScale(clear, level - footing);
				if (upScale <= 0)
				{
					continue;
				}
				float spring = level - footing - ViaductKit.UnitHeight * upScale;
				// What passes under: the river's channel, and each way's headroom across the bay (sampled along its middle)
				bool water = false, way = false, fits = true;
				float pitch = along.magnitude;
				for (int s = 1; s < 10; s++)
				{
					float t = s / 10f;
					Vector2 p = RailPierSpots.PointOf(piece, Mathf.Lerp(a.point, b.point, t));
					water |= (RailPierSpots.Under(plan, p) & RailPierSpots.Hit.River) != 0;
					float headroom = RailPierSpots.Headroom(plan, p, out float width);
					if (headroom > 0)
					{
						way = true;
						fits &= ViaductKit.ClearAt(clear, upScale, spring, Mathf.Abs(t - 0.5f) * pitch + width / 2 + 0.5f) >= headroom;
					}
				}
				if (!fits)
				{
					continue;
				}
				Vector3 middle = Vector3.Lerp(a.top, b.top, 0.5f);
				middle += up * (level - host.Surface.Level(middle));
				Quaternion turned = Quaternion.LookRotation(along, up);
				GameObject bay = KitTemplate(ViaductKit.Part.ArchBay, stone, layer);
				if (!bay)
				{
					return;
				}
				arches++;
				Vector3 scale = new Vector3(1, upScale, clear / ViaductKit.UnitClear);
				Copy(holder, bay, $"Arch {arches} of {what}", middle, turned, scale);
				float groundA = host.Surface.Level(a.ground), groundB = host.Surface.Level(b.ground);
				if (plan.settlement < 0 || water || way || Mathf.Abs(groundA - groundB) > ShopLevel || spring < ShopLowest || spring > ShopHighest
				    || Mathf.Abs((plan.cell * 7919 + Mathf.RoundToInt(a.point * 2) * 104729) % 3) == 0)
				{
					continue;
				}
				GameObject head = KitTemplate(ViaductKit.Part.ShopHead, stone, layer), front = KitTemplate(ViaductKit.Part.Shopfront, stone, layer);
				if (!head || !front)
				{
					continue;
				}
				Copy(holder, head, $"Shop Head in Arch {arches} of {what}", middle, turned, scale);
				// (the front from the springing down to the ground between the piers, and a little into it)
				float tall = level - ViaductKit.UnitHeight * upScale - (groundA + groundB) / 2 + 0.1f;
				Copy(holder, front, $"Shopfront in Arch {arches} of {what}", middle - up * (ViaductKit.UnitHeight * upScale), turned,
					new Vector3(1, tall / ViaductKit.ShopUnitHeight, clear / ViaductKit.UnitClear));
			}
		}

		/// A shop goes in an arch whose ground falls no more than this between its piers, and whose springing stands between these over it (m)
		private const float ShopLevel = 0.8f, ShopLowest = 2.4f, ShopHighest = 4.5f;

		/// A straddle where a pier would stand in a way running along under the line: a leg each side, clear of the way by its clearance,
		/// and a lintel across under the deck, if the lintel leaves the way its headroom; else nothing (the deck spans on)
		private void Straddle(Transform holder, CellPlan plan, CellPiece piece, float point, Vector3 rail, Vector3 ground, string label, Color stone, int layer)
		{
			if (!RailPierSpots.Straddle(plan, piece, point, out Vector2 legA, out Vector2 legB, out float headroom))
			{
				return;
			}
			Vector3 up = host.Surface.Up(rail);
			Vector3 top = rail - up * DeckDepth;
			float room = host.Surface.Level(top) - host.Surface.Level(ground);
			GameObject leg = KitTemplate(ViaductKit.Part.Leg, stone, layer), lintel = KitTemplate(ViaductKit.Part.Lintel, stone, layer);
			if (room - ViaductKit.LintelDepth < headroom || !leg || !lintel)
			{
				return;
			}
			// (each leg under the lintel, at its own point of the plan carried up to the deck's underside)
			Vector3 a = host.Surface.Foot(plan.ToWorld(legA)).normalized * top.magnitude, b = host.Surface.Foot(plan.ToWorld(legB)).normalized * top.magnitude;
			Vector3 right = Vector3.ProjectOnPlane(b - a, up);
			if (right.sqrMagnitude < 1e-6f)
			{
				return;
			}
			Quaternion turned = Quaternion.LookRotation(Vector3.Cross(right.normalized, up), up);
			float legTall = room - ViaductKit.LintelDepth + PierSink;
			Copy(holder, leg, label + " Leg", a - up * ViaductKit.LintelDepth, turned, new Vector3(1, legTall, 1));
			Copy(holder, leg, label + " Other Leg", b - up * ViaductKit.LintelDepth, turned, new Vector3(1, legTall, 1));
			Copy(holder, lintel, label + " Lintel", (a + b) / 2, turned, new Vector3(right.magnitude + ViaductKit.LegWidth, 1, 1));
		}

		/// The plan's railway piece holding a plan point that lies at a direction from the planet's centre
		private CellPiece PieceAt(CellPlan plan, int point, Vector3 direction)
		{
			foreach (CellPiece piece in plan.pieces)
			{
				int k = point - piece.firstPoint;
				if (WorldCorridors.IsRailway(piece.kind) && k >= 0 && k < piece.points.Length && (host.Surface.Foot(plan.ToWorld(piece.points[k])) - direction).sqrMagnitude < 1e-8f)
				{
					return piece;
				}
			}
			return null;
		}
	}
}
