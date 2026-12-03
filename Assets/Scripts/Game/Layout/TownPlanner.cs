using System.Collections.Generic;
using Heliopause.GeometryNodes;
using UnityEngine;

namespace Layout
{
	/// A settlement's buildings on its plots, in its province's forms (Majeric, 2026-11-03), planned as the game reads a cell, as
	/// the farms are, so nothing is cut again and every other cell stays as it is. A plot gets the largest block of its form that
	/// stands inside it, fronting the nearest way; a plot too small or too odd stays open ground. The ring has no province, so no
	/// settlement of its is listed
	public static class TownPlanner
	{
		/// The settlements built so far: none. Majeric had towns 28 and 31 taken out again (2026-11-03: "Can you remove those modern
		/// buildings please"), so nothing is placed until they say so
		private static readonly HashSet<int> PlanetTrial = new HashSet<int>();

		/// Every settlement of the planet is built (Majeric, 2026-11-21, on finding town 34 streets and plots with nothing on them:
		/// "Build every settlement"), each by its kind: a village its earth houses, a town and a city their province's own buildings
		/// (CityComposer). Before that only the pilots were: village 64, city 8 and towns 27 and 28. The kinds are read from the
		/// settlements saved beside the cells, once, and again when they are saved again
		private static readonly Dictionary<string, (System.DateTime written, SettlementKind[] kinds)> KindsRead = new Dictionary<string, (System.DateTime, SettlementKind[])>();
		private static readonly object KindsLock = new object();

		/// What a settlement of a world is (the planet's, or the ring's since Majeric's "do the landscaping for Fairweather using the
		/// same system", 2026-12-03), or null where it isn't known (no settlements saved, or no such settlement)
		public static SettlementKind? KindOf(ISurface surface, int settlement)
		{
			if (settlement < 0)
			{
				return null;
			}
			string body = surface == SphereSurface.Instance ? "Humble Abode" : "Fair Weather";
			string path = GameAssets.Data($"Assets/Generated/Layout/{body} Settlements.bytes");
			lock (KindsLock)
			{
				System.DateTime written = System.IO.File.Exists(path) ? System.IO.File.GetLastWriteTimeUtc(path) : default;
				KindsRead.TryGetValue(body, out (System.DateTime written, SettlementKind[] kinds) kindsRead);
				if (kindsRead.kinds == null || kindsRead.written != written)
				{
					SettlementKind[] kinds = new SettlementKind[0];
					if (written != default)
					{
						WorldSettlements saved = WorldSettlements.FromBytes(System.IO.File.ReadAllBytes(path));
						kinds = new SettlementKind[saved.Places.Length];
						for (int s = 0; s < kinds.Length; s++)
						{
							kinds[s] = saved.Places[s].kind;
						}
					}
					kindsRead = (written, kinds);
					KindsRead[body] = kindsRead;
				}
				return settlement < kindsRead.kinds.Length ? kindsRead.kinds[settlement] : (SettlementKind?)null;
			}
		}

		/// How far a building keeps from its plot's edges (m), and the ring from which a province's second form may stand
		private const float Margin = 0.75f;
		private const int OuterFrom = 2;

		/// The share of outer plots in a province's second form
		private const float SecondForm = 0.6f;

		private const int Salt = 400;

		/// The cell's buildings, among its features
		public static void Gather(CellPlan plan)
		{
			// (the same rules, read from the recipe book: RecipePlanners)
			if (RecipePlanners.On)
			{
				RecipeTowns.Gather(plan);
				return;
			}
			SettlementKind? kind = KindOf(plan.surface, plan.settlement);
			if (kind == SettlementKind.Village)
			{
				// (a village laid out by role, its lane through it: CityRoles; its station's cell, and the ring's, as before)
				if (CityRoles.Of(plan.surface, plan.cell) == CellRole.Village)
				{
					Lane(plan);
				}
				else
				{
					Village(plan, Vector2.zero, float.PositiveInfinity);
				}
				return;
			}
			// (a town laid out by role: CityRoles.Town)
			if (kind == SettlementKind.Town && Structured(plan))
			{
				return;
			}
			// (a city laid out by role, every city and the capital since Majeric's "roll out to all cities", 2026-11-06: CityRoles,
			// CityPlanner; a cell without a role goes on below)
			if (CityPlanner.Gather(plan))
			{
				return;
			}
			if (kind is SettlementKind.Town or SettlementKind.City or SettlementKind.Capital)
			{
				Grown(plan, kind != SettlementKind.Town);
				return;
			}
			// (a settlement's hero among a few of its houses, where nothing else is built yet: Heroes)
			if (Heroes.Place(plan, out Heroes.Placed hero) && WorldSpecialPlaces.IsHero(hero.kind))
			{
				Village(plan, hero.at, Heroes.CoreReach);
				return;
			}
			if (plan.surface != SphereSurface.Instance || !PlanetTrial.Contains(plan.settlement))
			{
				return;
			}
			List<int> forms = TownForms.Of(LayoutEdges.ProvinceOf(plan));
			for (int p = 0; p < plan.plots.Count && forms.Count > 0; p++)
			{
				CellPlot plot = plan.plots[p];
				bool second = forms.Count > 1 && plot.ring >= OuterFrom && WoodStands.Hash(plan.cell, Salt, p) < SecondForm;
				int form = forms[second ? 1 : 0];
				WorldStreets.Bounds2(new List<Vector2>(plot.corners), out Vector2 axis, out Vector2 centre, out float length, out float width);
				Vector2 front = Front(plan, centre, new Vector2(-axis.y, axis.x));
				(float Width, float Depth, int Storeys) size = Fit(plot, TownForms.All[form], centre, axis, front, length, width, out bool fits);
				if (fits)
				{
					plan.features.Add(new CellFeature
					{
						kind = CellFeatureKind.TownBuilding, at = centre, facing = Mathf.Atan2(front.y, front.x), species = (byte)form,
						size = new Vector3(size.Width, size.Storeys, size.Depth), seed = (byte)((plan.cell + p) % 2),
					});
				}
			}
		}

		/// A village's earth houses, one a plot, each filling the largest rectangle that stands inside it, facing the nearer way; the
		/// province and the cell's climate go with it for the composer
		private static void Village(CellPlan plan, Vector2 near, float reach)
		{
			string province = LayoutEdges.ProvinceOf(plan);
			int index = System.Array.IndexOf(Provinces.Names, province);
			if (index < 0)
			{
				return;
			}
			float warmth = plan.band switch
			{
				HumbleAbode.ClimateBand.Polar or HumbleAbode.ClimateBand.Boreal => 0.2f,
				HumbleAbode.ClimateBand.Temperate => 0.5f,
				_ => 0.8f,
			};
			float wetness = plan.wetness < 0.34f ? 0.2f : plan.wetness < 0.67f ? 0.5f : 0.8f;
			for (int p = 0; p < plan.plots.Count; p++)
			{
				if (House(plan, plan.plots[p], out Vector2 centre, out Vector2 front, out Vector2 size) && (centre - near).magnitude <= reach)
				{
					plan.features.Add(new CellFeature
					{
						kind = CellFeatureKind.VillageBuilding, at = centre, facing = Mathf.Atan2(front.y, front.x), species = (byte)index,
						size = new Vector3(size.x, 1, size.y), seed = (byte)((plan.cell * 31 + p) % 251), warmth = warmth, wetness = wetness,
					});
				}
			}
		}

		/// A village plot's front on its lane: the stretch of its outline lying along one of the cell's ways, the longest there is. The
		/// plan cuts each plot with its front first, but a join tile's splay or a clip against a way can change its corners after, so the
		/// front is found again here; the first two corners where no edge lies along a way
		private static void LaneFront(CellPlan plan, CellPlot plot, out Vector2 a, out Vector2 b)
		{
			a = plot.corners[0];
			b = plot.corners[1];
			float longest = 0;
			foreach (CellPath path in plan.paths)
			{
				Vector2 along = path.b - path.a;
				if (along.magnitude < 1)
				{
					continue;
				}
				along.Normalize();
				float reach = path.width / 2 + 1.5f, low = float.PositiveInfinity, high = float.NegativeInfinity;
				for (int i = 0; i < plot.corners.Length; i++)
				{
					Vector2 p = plot.corners[i], q = plot.corners[(i + 1) % plot.corners.Length];
					if (ClaimRules.Distance(p, path.a, path.b, out float _) > reach || ClaimRules.Distance(q, path.a, path.b, out float _) > reach)
					{
						continue;
					}
					foreach (Vector2 corner in new[] { p, q })
					{
						float t = Vector2.Dot(corner - path.a, along);
						low = Mathf.Min(low, t);
						high = Mathf.Max(high, t);
					}
				}
				if (high - low > longest)
				{
					longest = high - low;
					Vector2 side = Vector2.zero;
					foreach (Vector2 corner in plot.corners)
					{
						side += (corner - path.a - along * Vector2.Dot(corner - path.a, along)) / plot.corners.Length;
					}
					// (on the plot's side of the way, where its corners stand)
					Vector2 off = side.normalized * Mathf.Min(side.magnitude, path.width / 2);
					a = path.a + along * low + off;
					b = path.a + along * high + off;
				}
			}
		}

		/// A cell of a village laid out by role (WorldStreets.Planned; docs/settlement-plan.html, "The village"). Each house plot an earth
		/// house at its front on the lane, facing it, its garden behind with a fruit tree; each allotment plot its beds; the paddock
		/// fenced round, a gate's gap in its front; the green left open for the hero (Heroes)
		private static void Lane(CellPlan plan)
		{
			string province = LayoutEdges.ProvinceOf(plan);
			int index = System.Array.IndexOf(Provinces.Names, province);
			if (index < 0)
			{
				return;
			}
			float warmth = plan.band switch
			{
				HumbleAbode.ClimateBand.Polar or HumbleAbode.ClimateBand.Boreal => 0.2f,
				HumbleAbode.ClimateBand.Temperate => 0.5f,
				_ => 0.8f,
			};
			float wetness = plan.wetness < 0.34f ? 0.2f : plan.wetness < 0.67f ? 0.5f : 0.8f;
			ClaimRules rules = FarmPlanner.RulesFor(plan.surface);
			List<(Vector2 at, float radius)> taken = new List<(Vector2, float)>();
			List<(int plot, Vector2 a, Vector2 b, Vector2 inward)> houses = new List<(int, Vector2, Vector2, Vector2)>();
			for (int p = 0; p < plan.plots.Count; p++)
			{
				CellPlot plot = plan.plots[p];
				if (plot.corners.Length < 3 || plot.ring == WorldStreets.Green)
				{
					continue;
				}
				Vector2 middle = Vector2.zero;
				foreach (Vector2 corner in plot.corners)
				{
					middle += corner / plot.corners.Length;
				}
				LaneFront(plan, plot, out Vector2 a, out Vector2 b);
				float front = (b - a).magnitude;
				Vector2 along = (b - a) / Mathf.Max(front, 0.01f), inward = new Vector2(-along.y, along.x);
				inward *= Vector2.Dot(inward, middle - a) < 0 ? -1 : 1;
				if (plot.ring == WorldStreets.Paddock)
				{
					plan.farm ??= new FarmPlan();
					const float Gate = 3;
					plan.farm.borders.Add((a, (a + b) / 2 - along * Gate / 2, EdgeKind.Fence));
					plan.farm.borders.Add(((a + b) / 2 + along * Gate / 2, b, EdgeKind.Fence));
					for (int k = 1; k < plot.corners.Length; k++)
					{
						plan.farm.borders.Add((plot.corners[k], plot.corners[(k + 1) % plot.corners.Length], EdgeKind.Fence));
					}
					continue;
				}
				bool allotment = plot.ring == WorldStreets.Allotment;
				Vector2 least = allotment ? CityComposer.Least(CityComposer.Form.Allotment) : new Vector2(11, 9.5f);
				Vector2 size = allotment ? Vector2.Min(new Vector2(front - 4, 22), least * 2.2f) : new Vector2(Mathf.Min(front - 6, 14), 10);
				Vector2 centre = (a + b) / 2 + inward * ((allotment ? 5 : 3) + size.y / 2);
				// (an allotment plot at the cell's slanting end has a short front: its beds then where the plot has room for them)
				if (allotment && (size.x < least.x || size.y < least.y) && Fits(plan, plot, least, out Vector2 fitted, out Vector2 toward, out Vector2 room))
				{
					centre = fitted;
					inward = -toward;
					size = Vector2.Min(room, least * 2.2f);
				}
				if (size.x < least.x || size.y < least.y)
				{
					continue;
				}
				taken.Add((centre, size.magnitude / 2));
				if (!allotment)
				{
					houses.Add((p, a, b, inward));
				}
				plan.features.Add(new CellFeature
				{
					kind = CellFeatureKind.VillageBuilding, at = centre, facing = Mathf.Atan2(-inward.y, -inward.x), species = (byte)index,
					size = new Vector3(size.x, allotment ? (int)CityComposer.Form.Allotment + 2 : 1, size.y), seed = (byte)((plan.cell * 31 + p) % 251), warmth = warmth,
					wetness = wetness,
				});
			}
			CityPlanner.Orchards(plan, rules, taken);
			// (each house's yard behind it and the paths between the houses, after the plots' fronts are found: LaneFront reads the paths)
			HouseYards.Gather(plan, rules, houses);
		}

		/// A cell of a town laid out by role (CityRoles.Town; docs/settlement-plan.html, "The town"); false for a cell with no role. The
		/// town's own buildings, placed by what the cell is for. The square's cell and the old core: a plot each built out to the street,
		/// market rows and courts by the square, terraces and town houses beyond (the plot's ring is its distance from the square). The
		/// later rows: a town house or an earth house on the half of the plots nearer the square, no bigger than its form needs, the rest
		/// of its plot garden; allotments on the others, and orchards. The green is the city's park planting (CityPlanner). The square is
		/// furnished and the streets planted as a city's are
		private static bool Structured(CellPlan plan)
		{
			CellRole role = CityRoles.Of(plan.surface, plan.cell);
			if (role == CellRole.None)
			{
				return false;
			}
			if (role is CellRole.Park or CellRole.Water)
			{
				return CityPlanner.Gather(plan);
			}
			string province = LayoutEdges.ProvinceOf(plan);
			int index = System.Array.IndexOf(Provinces.Names, province);
			if (index < 0)
			{
				return true;
			}
			float warmth = plan.band switch
			{
				HumbleAbode.ClimateBand.Polar or HumbleAbode.ClimateBand.Boreal => 0.2f,
				HumbleAbode.ClimateBand.Temperate => 0.5f,
				_ => 0.8f,
			};
			float wetness = plan.wetness < 0.34f ? 0.2f : plan.wetness < 0.67f ? 0.5f : 0.8f;
			ClaimRules rules = FarmPlanner.RulesFor(plan.surface);
			List<(Vector2 at, float radius)> taken = new List<(Vector2, float)>();
			CityComposer.Form? house = null;
			for (int p = 0; p < plan.plots.Count; p++)
			{
				CellPlot plot = plan.plots[p];
				float chance = WoodStands.Hash(plan.cell, Salt + 11, p);
				bool garden = plot.ring is WorldStreets.GardenHouse or WorldStreets.Allotment;
				CityComposer.Form?[] forms = plot.ring == WorldStreets.Allotment ? new CityComposer.Form?[] { CityComposer.Form.Allotment }
					: plot.ring == WorldStreets.GardenHouse ? chance < 0.5f ? new[] { CityComposer.Form.TownHouse, house } : new[] { house }
					: Choices(Mathf.Min(plot.ring, 1), false, chance);
				// (a long shallow plot, or a slanted one, holds no share of its own bounds: a house at its least size then, so the
				// blocks by the square aren't half lawn)
				bool smallest = false;
				// (on the ring a town's garden cell is often one plot, the whole cell and no rectangle: a house at its least size there too)
				for (int f = 0; f < forms.Length + (garden && plan.surface == SphereSurface.Instance ? 0 : 2); f++)
				{
					smallest = f >= forms.Length;
					CityComposer.Form? form = !smallest ? forms[f] : f == forms.Length ? CityComposer.Form.TownHouse : house;
					Vector2 least = form.HasValue ? CityComposer.Least(form.Value) : new Vector2(11, 9.5f);
					Vector2 centre, front, size = least;
					if (smallest ? !FitsLeast(plan, plot, least, out centre, out front) : !Fits(plan, plot, least, out centre, out front, out size))
					{
						continue;
					}
					if (garden)
					{
						size = Vector2.Min(size, least * (form == CityComposer.Form.Allotment ? 2.2f : 1.7f));
					}
					taken.Add((centre, size.magnitude / 2));
					plan.features.Add(new CellFeature
					{
						kind = CellFeatureKind.VillageBuilding, at = centre, facing = Mathf.Atan2(front.y, front.x), species = (byte)index,
						size = new Vector3(size.x, form.HasValue ? (int)form.Value + 2 : 1, size.y), seed = (byte)((plan.cell * 31 + p) % 251), warmth = warmth,
						wetness = wetness,
					});
					break;
				}
			}
			if (role == CellRole.Market)
			{
				CityPlanner.Square(plan, rules, index);
			}
			CityPlanner.Avenues(plan, rules, taken);
			if (role == CellRole.Gardens)
			{
				CityPlanner.Orchards(plan, rules, taken);
			}
			return true;
		}

		/// A town's or a city's buildings, a plot each, by how far out from its middle the plot lies (its ring): a city's middle its
		/// pebble towers and market rows, then terraces and courts, town houses, and earth houses at its edge; a town's middle its
		/// market rows and courts, then terraces and town houses, earth houses beyond. Each plot takes the first of its ring's forms
		/// that fits it, the seed choosing among them, falling back to a town house and then to the village's earth house
		private static void Grown(CellPlan plan, bool city)
		{
			string province = LayoutEdges.ProvinceOf(plan);
			int index = System.Array.IndexOf(Provinces.Names, province);
			if (index < 0)
			{
				return;
			}
			float warmth = plan.band switch
			{
				HumbleAbode.ClimateBand.Polar or HumbleAbode.ClimateBand.Boreal => 0.2f,
				HumbleAbode.ClimateBand.Temperate => 0.5f,
				_ => 0.8f,
			};
			float wetness = plan.wetness < 0.34f ? 0.2f : plan.wetness < 0.67f ? 0.5f : 0.8f;
			if (city && plan.plots.Count == 0)
			{
				Downtown(plan, index, warmth, wetness);
				return;
			}
			for (int p = 0; p < plan.plots.Count; p++)
			{
				CellPlot plot = plan.plots[p];
				float chance = WoodStands.Hash(plan.cell, Salt + 7, p);
				foreach (CityComposer.Form? form in Choices(plot.ring, city, chance))
				{
					Vector2 least = form.HasValue ? CityComposer.Least(form.Value) : new Vector2(11, 9.5f);
					if (Fits(plan, plot, least, out Vector2 centre, out Vector2 front, out Vector2 size))
					{
						plan.features.Add(new CellFeature
						{
							kind = CellFeatureKind.VillageBuilding, at = centre, facing = Mathf.Atan2(front.y, front.x), species = (byte)index,
							size = new Vector3(size.x, form.HasValue ? (int)form.Value + 2 : 1, size.y), seed = (byte)((plan.cell * 31 + p) % 251), warmth = warmth,
							wetness = wetness,
						});
						break;
					}
				}
			}
		}

		/// A city's middle, its cells streets with no plots between them: its towers and market rows where the ground between the streets
		/// has room, the towers first, each clear of the streets and of the others, facing the nearest street
		private static void Downtown(CellPlan plan, int province, float warmth, float wetness)
		{
			ClaimRules rules = FarmPlanner.RulesFor(plan.surface);
			const float Step = 6;
			List<(Vector2 at, float radius)> taken = new List<(Vector2, float)>();
			Vector2 low = plan.corners[0], high = plan.corners[0];
			foreach (Vector2 corner in plan.corners)
			{
				low = Vector2.Min(low, corner);
				high = Vector2.Max(high, corner);
			}
			int number = 0;
			foreach (CityComposer.Form form in new[] { CityComposer.Form.TwinPebble, CityComposer.Form.PebbleTower, CityComposer.Form.MarketRow, CityComposer.Form.TerraceSteps })
			{
				Vector2 size = CityComposer.Least(form) * (form == CityComposer.Form.TwinPebble ? 1.1f : 1.25f);
				float radius = size.magnitude / 2;
				for (float x = low.x; x <= high.x; x += Step)
				{
					for (float y = low.y; y <= high.y; y += Step)
					{
						Vector2 at = new Vector2(x, y);
						if (!Room(plan, rules, at, radius) || taken.Exists(t => (t.at - at).magnitude < t.radius + radius + 2))
						{
							continue;
						}
						taken.Add((at, radius));
						Vector2 front = Toward(plan, at);
						plan.features.Add(new CellFeature
						{
							kind = CellFeatureKind.VillageBuilding, at = at, facing = Mathf.Atan2(front.y, front.x), species = (byte)province,
							size = new Vector3(size.x, (int)form + 2, size.y), seed = (byte)((plan.cell * 37 + number++) % 251), warmth = warmth, wetness = wetness,
						});
					}
				}
			}
		}

		/// Whether a disc of a cell is free for a building: inside the cell and clear of every claim that keeps buildings off
		internal static bool Room(CellPlan plan, ClaimRules rules, Vector2 at, float radius)
		{
			for (int k = 0; k <= 8; k++)
			{
				Vector2 p = k == 0 ? at : at + new Vector2(Mathf.Cos(k * Mathf.PI / 4), Mathf.Sin(k * Mathf.PI / 4)) * radius;
				if (!WorldStreets.Inside(plan.corners, p) || !rules.Allows(plan, p, Occupant.Building))
				{
					return false;
				}
			}
			return true;
		}

		/// The way to the nearest street from a point
		internal static Vector2 Toward(CellPlan plan, Vector2 at)
		{
			float nearest = float.PositiveInfinity;
			Vector2 toward = Vector2.up;
			foreach (CellPath path in plan.paths)
			{
				float d = ClaimRules.Distance(at, path.a, path.b, out float along);
				if (d < nearest && d > 0.01f)
				{
					nearest = d;
					toward = (Vector2.Lerp(path.a, path.b, along) - at).normalized;
				}
			}
			return toward;
		}

		/// The forms a plot of a ring tries, best first; none is the village's earth house
		private static CityComposer.Form?[] Choices(int ring, bool city, float chance)
		{
			CityComposer.Form? house = null;
			if (city)
			{
				return ring switch
				{
					0 => chance < 0.22f ? new CityComposer.Form?[] { CityComposer.Form.PebbleTower, CityComposer.Form.MarketRow, CityComposer.Form.TownHouse, house }
						: chance < 0.32f ? new CityComposer.Form?[] { CityComposer.Form.TwinPebble, CityComposer.Form.PebbleTower, CityComposer.Form.MarketRow, CityComposer.Form.TownHouse, house }
						: new CityComposer.Form?[] { CityComposer.Form.MarketRow, CityComposer.Form.TerraceSteps, CityComposer.Form.TownHouse, house },
					1 => chance < 0.3f ? new CityComposer.Form?[] { CityComposer.Form.MarketRow, CityComposer.Form.TerraceSteps, CityComposer.Form.TownHouse, house }
						: chance < 0.65f ? new CityComposer.Form?[] { CityComposer.Form.TerraceSteps, CityComposer.Form.TownHouse, house }
						: new CityComposer.Form?[] { CityComposer.Form.CourtHouse, CityComposer.Form.TerraceSteps, CityComposer.Form.TownHouse, house },
					2 => chance < 0.6f ? new CityComposer.Form?[] { CityComposer.Form.TownHouse, house } : new CityComposer.Form?[] { CityComposer.Form.TerraceSteps, CityComposer.Form.TownHouse, house },
					_ => new CityComposer.Form?[] { house },
				};
			}
			return ring switch
			{
				0 => chance < 0.5f ? new CityComposer.Form?[] { CityComposer.Form.MarketRow, CityComposer.Form.TownHouse, house }
					: chance < 0.75f ? new CityComposer.Form?[] { CityComposer.Form.CourtHouse, CityComposer.Form.TownHouse, house }
					: new CityComposer.Form?[] { CityComposer.Form.TerraceSteps, CityComposer.Form.TownHouse, house },
				1 => chance < 0.4f ? new CityComposer.Form?[] { CityComposer.Form.TerraceSteps, CityComposer.Form.TownHouse, house } : new CityComposer.Form?[] { CityComposer.Form.TownHouse, house },
				_ => chance < 0.4f ? new CityComposer.Form?[] { CityComposer.Form.TownHouse, house } : new CityComposer.Form?[] { house },
			};
		}

		/// Whether a form's least footprint stands inside a plot about its middle, facing its nearer way
		private static bool FitsLeast(CellPlan plan, CellPlot plot, Vector2 least, out Vector2 centre, out Vector2 front)
		{
			WorldStreets.Bounds2(new List<Vector2>(plot.corners), out Vector2 axis, out centre, out float _, out float _);
			front = Front(plan, centre, new Vector2(-axis.y, axis.x));
			foreach ((float x, float z) in new[] { (-1f, -1f), (1f, -1f), (1f, 1f), (-1f, 1f) })
			{
				if (!WorldStreets.Inside(plot.corners, centre + axis * (x * least.x / 2) + front * (z * least.y / 2)))
				{
					return false;
				}
			}
			return GroundSay.Holds(plan, centre, axis, least.x / 2, least.y / 2, Occupant.Building);
		}

		/// The largest rectangle a plot holds facing its nearer way, as House finds it, if it's at least a form's least footprint
		internal static bool Fits(CellPlan plan, CellPlot plot, Vector2 least, out Vector2 centre, out Vector2 front, out Vector2 size)
		{
			WorldStreets.Bounds2(new List<Vector2>(plot.corners), out Vector2 axis, out centre, out float length, out float width);
			front = Front(plan, centre, new Vector2(-axis.y, axis.x));
			for (float share = 0.95f; share > 0.6f; share -= 0.1f)
			{
				float hx = length * share / 2, hz = width * share / 2;
				bool inside = true;
				foreach ((float x, float z) in new[] { (-hx, -hz), (hx, -hz), (hx, hz), (-hx, hz) })
				{
					inside &= WorldStreets.Inside(plot.corners, centre + axis * x + front * z);
				}
				if (inside && hx * 2 >= least.x && hz * 2 >= least.y && GroundSay.Holds(plan, centre, axis, hx, hz, Occupant.Building))
				{
					size = new Vector2(hx * 2, hz * 2);
					return true;
				}
			}
			size = Vector2.zero;
			return false;
		}

		/// The largest house a plot holds, as Village builds it: the plot's bounds shrunk until they stand inside it, 11 by 9.5 m at
		/// the least; false for a plot too small or too odd
		private static bool House(CellPlan plan, CellPlot plot, out Vector2 centre, out Vector2 front, out Vector2 size)
		{
			WorldStreets.Bounds2(new List<Vector2>(plot.corners), out Vector2 axis, out centre, out float length, out float width);
			front = Front(plan, centre, new Vector2(-axis.y, axis.x));
			for (float share = 0.95f; share > 0.6f; share -= 0.1f)
			{
				float hx = length * share / 2, hz = width * share / 2;
				bool inside = true;
				foreach ((float x, float z) in new[] { (-hx, -hz), (hx, -hz), (hx, hz), (-hx, hz) })
				{
					inside &= WorldStreets.Inside(plot.corners, centre + axis * x + front * z);
				}
				if (inside && hx * 2 >= 11 && hz * 2 >= 9.5f && GroundSay.Holds(plan, centre, axis, hx, hz, Occupant.Building))
				{
					size = new Vector2(hx * 2, hz * 2);
					return true;
				}
			}
			size = Vector2.zero;
			return false;
		}

		/// How many houses would stand on the plots within reach of a point, clear of a disc round it (a hero's footprint), for Heroes
		public static int HousesNear(CellPlan plan, Vector2 at, float reach, float clear)
		{
			// (the same rules, read from the recipe book: RecipePlanners)
			if (RecipePlanners.On)
			{
				return RecipeTowns.HousesNear(plan, at, reach, clear);
			}
			int houses = 0;
			foreach (CellPlot plot in plan.plots)
			{
				if (House(plan, plot, out Vector2 centre, out Vector2 _, out Vector2 _) && (centre - at).magnitude <= reach && (centre - at).magnitude >= clear)
				{
					houses++;
				}
			}
			return houses;
		}

		/// Which way across its plot a building faces: towards the nearer way
		private static Vector2 Front(CellPlan plan, Vector2 centre, Vector2 across)
		{
			float nearest = float.PositiveInfinity;
			Vector2 front = across;
			foreach (Vector2 side in new[] { across, -across })
			{
				foreach (CellPath path in plan.paths)
				{
					float distance = ClaimRules.Distance(centre + side * 3, path.a, path.b, out float _);
					if (distance < nearest)
					{
						nearest = distance;
						front = side;
					}
				}
			}
			return front;
		}

		/// The largest of a form's blocks standing inside a plot, its width along the plot's length
		private static (float Width, float Depth, int Storeys) Fit(CellPlot plot, TownForm form, Vector2 centre, Vector2 axis, Vector2 front, float length, float width, out bool fits)
		{
			for (int k = form.Sizes.Length - 1; k >= 0; k--)
			{
				(float Width, float Depth, int Storeys) size = form.Sizes[k];
				float hx = size.Width / 2 + Margin, hz = size.Depth / 2 + Margin;
				if (hx * 2 > length || hz * 2 > width)
				{
					continue;
				}
				bool inside = true;
				foreach ((float x, float z) in new[] { (-hx, -hz), (hx, -hz), (hx, hz), (-hx, hz) })
				{
					inside &= WorldStreets.Inside(plot.corners, centre + axis * x + front * z);
				}
				if (inside)
				{
					fits = true;
					return size;
				}
			}
			fits = false;
			return default;
		}
	}
}
