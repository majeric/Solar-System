using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using FairWeather;
using GeometryNodes;
using Heliopause.GeometryNodes;
using Heliopause.GeometryNodes.Editor;

namespace HumbleAbode.Editor
{
	/// Puts the enclosure round a settlement that is already standing on the planet: a low wall along the front of
	/// every garden with a gate where the path comes in, and a field wall round the land beyond the houses with a
	/// field gate wherever a way crosses it.
	///
	/// Boundaries are what make country read as looked after from a distance, and they are drawn from the real plan -
	/// the lots' own fronts and the ways' own lines - rather than sprinkled on, so a wall goes where a wall would go.
	/// The runs follow the real ground, sampled every two metres, and a gate is a GAP in the run: the wall stops
	/// either side of the gateway and the gate stands in it. There is no boolean anywhere.
	///
	/// This is the editor pass that puts it on the planet to be looked at. It does not yet run inside
	/// SettlementBuild, so a settlement that streams in afresh has no walls until this is run again; wiring it into
	/// the builder is the next step and belongs with whoever owns the planner.
	public static class TownEnclosure
	{
		/// How far out in front of a lot its garden wall stands (m)
		private const float FrontSetback = 1.2f;

		/// The gateway left in a garden wall, and in a field wall where a way crosses (m)
		private const float GardenGateway = 1.8f, FieldGateway = 4.4f;

		/// How far inside the patch's own ground the field wall runs, and how far it keeps off the plots (m)
		private const float FieldInset = 8f, PlotClear = 3f;

		/// A run is sampled this often, so it follows the ground rather than cutting through it (m)
		private const float Step = 2f;

		[MenuItem("Heliopause/Sites/Wall the Settlements")]
		private static void Menu()
		{
			int walls = 0;
			foreach (Settlement settlement in Object.FindObjectsByType<Settlement>(FindObjectsSortMode.None))
			{
				walls += Place(settlement);
			}

			Debug.Log(walls == 0 ? "No settlement is built to wall" : $"Built {walls} runs of wall and gates");
		}

		/// Walls one settlement that is already built. Returns how many pieces it made.
		public static int Place(Settlement settlement)
		{
			if (!settlement.Built)
			{
				return 0;
			}
			Dictionary<string, GeometryGraph> graphs = BoundaryGraphs.CreateAll(save: false);
			int made = 0;
			foreach (SettlementPatchData data in settlement.Patches)
			{
				Transform old = settlement.transform.Find(Name(data));
				if (old != null)
				{
					Object.DestroyImmediate(old.gameObject);
				}
				Transform holder = new GameObject(Name(data)) { layer = settlement.gameObject.layer }.transform;
				holder.SetParent(settlement.transform, false);
				holder.localPosition = data.origin;
				holder.localRotation = data.rotation;
				BuildingTier tier = TierOf(data.patch.kind);
				made += Gardens(holder, data, tier, graphs);
				made += Fields(holder, data, tier, graphs);
			}

			return made;
		}

		private static string Name(SettlementPatchData data) => $"Enclosure {data.patch.region}";

		/// Which of the three authored styles a settlement is built in. This is the seam a province will take over:
		/// when land use hands a place its tier, this one method reads it from there instead of from the kind.
		public static BuildingTier TierOf(SettlementKind kind) => kind switch
		{
			SettlementKind.Village => BuildingTier.Village,
			SettlementKind.CityCore or SettlementKind.CityDistrict or SettlementKind.CityPark => BuildingTier.City,
			_ => BuildingTier.Town,
		};

		// ------------------------------------------------------------------------------------------------------------

		/// A low wall along the front of each lot, with a gateway in the middle where the path to the door comes in
		private static int Gardens(Transform holder, SettlementPatchData data, BuildingTier tier, Dictionary<string, GeometryGraph> graphs)
		{
			SettlementPatch p = data.patch;
			int made = 0;
			int lot = 0;
			foreach (SettlementLot one in p.lots)
			{
				lot++;
				if (one.building.form is Buildings.Form.Fountain or Buildings.Form.Pavilion or Buildings.Form.Sculpture)
				{
					continue;
				}
				Vector2 side = one.Side;
				Vector2 line = one.centre + one.front * (one.half.y + FrontSetback);
				float reach = one.half.x + 1.5f;
				float gap = GardenGateway / 2;
				// Two runs, left and right of the gateway, and the gate standing in the gap between them
				made += Wall(holder, graphs, "Garden Wall", data, line - side * reach, line - side * gap, tier,
					$"Garden wall {lot}, left of the gate");
				made += Wall(holder, graphs, "Garden Wall", data, line + side * gap, line + side * reach, tier,
					$"Garden wall {lot}, right of the gate");
				made += Gate(holder, graphs, "Gate", data, line, one.front, tier, $"Garden gate {lot}");
			}

			return made;
		}

		/// A field wall round the land beyond the houses, with a field gate wherever a way crosses it
		private static int Fields(Transform holder, SettlementPatchData data, BuildingTier tier, Dictionary<string, GeometryGraph> graphs)
		{
			SettlementPatch p = data.patch;
			Rect inner = p.ground.Inner;
			Rect field = new Rect(inner.xMin + FieldInset, inner.yMin + FieldInset, inner.width - FieldInset * 2, inner.height - FieldInset * 2);
			if (field.width < 20 || field.height < 20)
			{
				return 0;
			}
			Vector2[] corners =
			{
				new Vector2(field.xMin, field.yMin), new Vector2(field.xMax, field.yMin),
				new Vector2(field.xMax, field.yMax), new Vector2(field.xMin, field.yMax),
			};
			int made = 0;
			for (int k = 0; k < 4; k++)
			{
				made += FieldSide(holder, data, tier, graphs, corners[k], corners[(k + 1) % 4], k + 1);
			}

			return made;
		}

		/// One side of the field boundary: the runs between the gateways where the ways cross it, and a gate in each
		private static int FieldSide(Transform holder, SettlementPatchData data, BuildingTier tier, Dictionary<string, GeometryGraph> graphs,
			Vector2 from, Vector2 to, int side)
		{
			SettlementPatch p = data.patch;
			Vector2 along = (to - from).normalized;
			float length = (to - from).magnitude;
			List<float> gateways = new List<float>();
			foreach (SettlementWay way in p.ways)
			{
				for (int k = 0; k < way.line.Count - 1; k++)
				{
					if (Crosses(from, to, way.line[k], way.line[k + 1], out float at) && at > 2 && at < length - 2)
					{
						gateways.Add(at);
					}
				}
			}

			gateways.Sort();
			int made = 0;
			float walked = 0;
			int piece = 0;
			float half = FieldGateway / 2;
			foreach (float gateway in gateways)
			{
				if (gateway - half > walked + 2)
				{
					piece++;
					made += Wall(holder, graphs, "Field Wall", data, from + along * walked, from + along * (gateway - half), tier,
						$"Field wall {side}.{piece}");
				}
				made += Gate(holder, graphs, "Field Gate", data, from + along * gateway, new Vector2(-along.y, along.x), tier,
					$"Field gate {side}.{gateways.IndexOf(gateway) + 1}");
				walked = gateway + half;
			}

			if (length - walked > 2)
			{
				piece++;
				made += Wall(holder, graphs, "Field Wall", data, from + along * walked, to, tier, $"Field wall {side}.{piece}");
			}

			return made;
		}

		/// Where two segments cross in plan, as a distance along the first
		private static bool Crosses(Vector2 a, Vector2 b, Vector2 c, Vector2 d, out float at)
		{
			at = 0;
			Vector2 r = b - a;
			Vector2 s = d - c;
			float cross = r.x * s.y - r.y * s.x;
			if (Mathf.Abs(cross) < 1e-6f)
			{
				return false;
			}
			float t = ((c.x - a.x) * s.y - (c.y - a.y) * s.x) / cross;
			float u = ((c.x - a.x) * r.y - (c.y - a.y) * r.x) / cross;
			at = t * r.magnitude;
			return t >= 0 && t <= 1 && u >= 0 && u <= 1;
		}

		// ------------------------------------------------------------------------------------------------------------

		/// One run of wall between two map points, following the ground, as the named boundary graph builds it
		private static int Wall(Transform holder, Dictionary<string, GeometryGraph> graphs, string graph, SettlementPatchData data,
			Vector2 from, Vector2 to, BuildingTier tier, string label)
		{
			SettlementPatch p = data.patch;
			float length = (to - from).magnitude;
			if (length < 1.5f)
			{
				return 0;
			}
			int steps = Mathf.Max(1, Mathf.CeilToInt(length / Step));
			List<Vector3> points = new List<Vector3>();
			for (int k = 0; k <= steps; k++)
			{
				Vector2 at = Vector2.Lerp(from, to, k / (float)steps);
				if (!p.ground.Inner.Contains(at) || Blocked(p, at))
				{
					// A run stops where it would walk through a building or off the patch's own ground
					if (points.Count > 1)
					{
						break;
					}
					points.Clear();
					continue;
				}

				points.Add(Local(p, data, at));
			}

			if (points.Count < 2)
			{
				return 0;
			}
			CurveData curve = new CurveData();
			curve.AddSpline(points, false);
			GeometryOutput output = graphs[graph].Build(new Dictionary<string, object>
			{
				["Curve"] = new Geometry { Curves = curve },
				["Colour"] = graph == "Field Wall" ? BoundaryGraphs.FieldStone : Palette(tier),
				["Seed"] = Mathf.Abs(label.GetHashCode()) % 1000,
			});
			Hang(holder, output, Vector3.zero, Quaternion.identity, label);
			return 1;
		}

		/// A gate standing in a gap in a run, facing the way the lot or the way faces
		private static int Gate(Transform holder, Dictionary<string, GeometryGraph> graphs, string graph, SettlementPatchData data,
			Vector2 at, Vector2 facing, BuildingTier tier, string label)
		{
			SettlementPatch p = data.patch;
			if (!p.ground.Inner.Contains(at) || Blocked(p, at))
			{
				return 0;
			}
			GeometryOutput output = graphs[graph].Build(new Dictionary<string, object>
			{
				["Colour"] = Timber(tier),
				["Stone"] = BoundaryGraphs.FieldStone,
				["Seed"] = Mathf.Abs(label.GetHashCode()) % 1000,
			});
			// The gate is built across x facing +z, so it is turned to face the way out
			Vector3 up = p.frame.Direction(at.x, at.y);
			Vector3 forward = Vector3.ProjectOnPlane(p.frame.East * facing.x + p.frame.North * facing.y, up).normalized;
			Quaternion toLocal = Quaternion.Inverse(data.rotation);
			Hang(holder, output, Local(p, data, at), Quaternion.LookRotation(toLocal * forward, toLocal * up), label);
			return 1;
		}

		/// Whether a point stands on a building or its margins, where no wall belongs
		private static bool Blocked(SettlementPatch p, Vector2 at)
		{
			foreach (SettlementLot lot in p.lots)
			{
				Vector2 d = at - lot.centre;
				Vector2 local = new Vector2(Vector2.Dot(d, lot.Side), Vector2.Dot(d, lot.front));
				if (Mathf.Abs(local.x) < lot.half.x + PlotClear && Mathf.Abs(local.y) < lot.half.y + PlotClear)
				{
					return true;
				}
			}

			return p.OnPad(at, 4);
		}

		/// A map point in the patch's local space, standing on the real ground
		private static Vector3 Local(SettlementPatch p, SettlementPatchData data, Vector2 at) =>
			Quaternion.Inverse(data.rotation) * (p.frame.Point(at.x, at.y, p.ground.TrueHeight(at.x, at.y)) - data.origin);

		/// The tier's own wall colour, as VillageGraphs, TownGraphs and CivicGraphs author them
		private static Color Palette(BuildingTier tier) => tier switch
		{
			BuildingTier.Village => BoundaryGraphs.Cob,
			BuildingTier.Town => new Color(0.95f, 0.93f, 0.88f),
			_ => new Color(0.97f, 0.97f, 0.96f),
		};

		private static Color Timber(BuildingTier tier) => tier == BuildingTier.City ? new Color(0.95f, 0.92f, 0.86f) : BoundaryGraphs.Timber;

		/// Builds a graph's output under the holder, named so the hierarchy reads like the place
		private static void Hang(Transform holder, GeometryOutput output, Vector3 at, Quaternion turn, string label)
		{
			GameObject go = new GameObject(label) { layer = holder.gameObject.layer };
			go.transform.SetParent(holder, false);
			go.transform.localPosition = at;
			go.transform.localRotation = turn;
			output.Build(go.transform, null, colliders: false, layer: holder.gameObject.layer);
		}
	}
}
