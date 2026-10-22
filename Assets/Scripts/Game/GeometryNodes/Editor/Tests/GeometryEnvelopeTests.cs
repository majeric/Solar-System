using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using GeometryNodes;

namespace Heliopause.GeometryNodes.Editor
{
	/// The six envelopes, and the claim that makes them worth having: a building is derived from its brief rather than
	/// picked from a list. So these tests check what the old grammar's named forms now come out as, that two buildings
	/// differ when their briefs differ, that one does not differ when only its seed does, and that every graph stays
	/// inside the node and triangle budgets.
	public partial class HeliopauseNodesTests
	{
		private static Dictionary<string, GeometryGraph> _envelopes;

		private static GeometryGraph Envelope(string name)
		{
			_envelopes ??= BuildingGraphs.CreateAll(save: false);
			return _envelopes[name];
		}

		/// A brief with the defaults a town house has, for a test to change one thing about
		private static BuildingBrief House(float frontage = 12, float depth = 11, int floors = 2, float age = 0.4f) => new BuildingBrief
		{
			use = BuildingUse.Homes,
			frontage = frontage,
			depth = depth,
			floors = floors,
			age = age,
			ground = BuildingGroundFloor.Door,
			seed = 7,
		};

		private static GraphResult Built(BuildingBrief brief)
		{
			GraphResult r = Envelope(brief.EnvelopeName).Evaluate(brief.Parameters());
			Assert.IsTrue(r.Ok, brief.EnvelopeName + ": " + string.Join("; ", r.Errors));
			return r;
		}

		private static int Triangles(Geometry g)
		{
			MeshData m = g?.Mesh;
			if (m == null)
			{
				return 0;
			}
			int n = 0;
			for (int f = 0; f < m.FaceCount; f++)
			{
				n += Mathf.Max(0, m.FaceSize[f] - 2);
			}
			return n;
		}

		// ------------------------------------------------------------------------------------------------------------

		/// The old grammar's thirty-five forms, as the briefs that used to make them, each coming out as the envelope it
		/// has to be. Nine of the thirty-five were never buildings - the fountain, the sculpture, the playground, the
		/// monitor, the vent, the pylon and the hatch are fittings, and they stay props - so twenty-six are listed, and
		/// nothing among them has to be given up.
		[Test]
		public void EveryOldFormIsOneOfTheSixEnvelopes()
		{
			(string Form, BuildingBrief Brief, BuildingEnvelope Want)[] forms =
			{
				("TerracedTower", new BuildingBrief { use = BuildingUse.Mixed, frontage = 18, depth = 16, floors = 6 }, BuildingEnvelope.Tower),
				("GlassTower", new BuildingBrief { use = BuildingUse.Work, frontage = 20, depth = 18, floors = 8, glazed = 0.9f }, BuildingEnvelope.Tower),
				("Needle", new BuildingBrief { use = BuildingUse.Kept, frontage = 6, depth = 6, floors = 1, height = 40 }, BuildingEnvelope.Tower),
				("Silo", new BuildingBrief { use = BuildingUse.Work, frontage = 8, depth = 8, floors = 1, height = 16 }, BuildingEnvelope.Tower),
				("Lookout", new BuildingBrief { use = BuildingUse.Kept, frontage = 5, depth = 5, floors = 1, height = 12 }, BuildingEnvelope.Tower),
				("Pylon", new BuildingBrief { use = BuildingUse.Work, frontage = 4, depth = 4, floors = 1, height = 18 }, BuildingEnvelope.Tower),
				("MidRise", new BuildingBrief { use = BuildingUse.Mixed, frontage = 28, depth = 13, floors = 4, ground = BuildingGroundFloor.ShopFront }, BuildingEnvelope.Block),
				("Villa", new BuildingBrief { use = BuildingUse.Homes, frontage = 13, depth = 11, floors = 2 }, BuildingEnvelope.Block),
				("Farmhouse", new BuildingBrief { use = BuildingUse.Homes, frontage = 12, depth = 8, floors = 2, pitch = 0.55f, ground = BuildingGroundFloor.YardGate }, BuildingEnvelope.Block),
				("Lab", new BuildingBrief { use = BuildingUse.Work, frontage = 16, depth = 9, floors = 1, glazed = 0.5f }, BuildingEnvelope.Block),
				("Observatory", new BuildingBrief { use = BuildingUse.Work, frontage = 12, depth = 12, floors = 2 }, BuildingEnvelope.Block),
				("Processor", new BuildingBrief { use = BuildingUse.Work, frontage = 11, depth = 10, floors = 2 }, BuildingEnvelope.Block),
				("TerraceRow", new BuildingBrief { use = BuildingUse.Homes, frontage = 7, depth = 10.5f, floors = 2, attachment = BuildingAttachment.MidRow }, BuildingEnvelope.RowUnit),
				("Crescent", new BuildingBrief { use = BuildingUse.Homes, frontage = 7, depth = 10, floors = 3, curve = -4, attachment = BuildingAttachment.MidRow }, BuildingEnvelope.RowUnit),
				("CivicHall", new BuildingBrief { use = BuildingUse.Work, frontage = 24, depth = 16, floors = 2 }, BuildingEnvelope.Hall),
				("School", new BuildingBrief { use = BuildingUse.Work, frontage = 30, depth = 14, floors = 2 }, BuildingEnvelope.Hall),
				("Depot", new BuildingBrief { use = BuildingUse.Work, frontage = 24, depth = 14, floors = 2 }, BuildingEnvelope.Hall),
				("Terminal", new BuildingBrief { use = BuildingUse.Work, frontage = 30, depth = 16, floors = 2 }, BuildingEnvelope.Hall),
				("Dome", new BuildingBrief { use = BuildingUse.Work, frontage = 18, depth = 18, floors = 1, pitch = 0.9f }, BuildingEnvelope.Hall),
				("Barn", new BuildingBrief { use = BuildingUse.Work, frontage = 16, depth = 10, floors = 1, span = 10, height = 7, ground = BuildingGroundFloor.YardGate }, BuildingEnvelope.Vault),
				("Greenhouse", new BuildingBrief { use = BuildingUse.Work, frontage = 16, depth = 7.5f, floors = 1, span = 7.5f, height = 4.5f, glazed = 1 }, BuildingEnvelope.Vault),
				("Hangar", new BuildingBrief { use = BuildingUse.Work, frontage = 26, depth = 18, floors = 1, span = 18, height = 11 }, BuildingEnvelope.Vault),
				("Boathouse", new BuildingBrief { use = BuildingUse.Kept, frontage = 12, depth = 7, floors = 1, span = 7, height = 4.5f }, BuildingEnvelope.Vault),
				("Shed", new BuildingBrief { use = BuildingUse.Kept, frontage = 6, depth = 4, floors = 1 }, BuildingEnvelope.Shelter),
				("SummitHut", new BuildingBrief { use = BuildingUse.Kept, frontage = 6, depth = 5, floors = 1 }, BuildingEnvelope.Shelter),
				("Pavilion", new BuildingBrief { use = BuildingUse.Kept, frontage = 10, depth = 10, floors = 1, open = 1 }, BuildingEnvelope.Shelter),
				("Stand", new BuildingBrief { use = BuildingUse.Kept, frontage = 8, depth = 4, floors = 1, open = 0.8f }, BuildingEnvelope.Shelter),
				("Shelter", new BuildingBrief { use = BuildingUse.Kept, frontage = 4, depth = 3, floors = 1, open = 0.7f }, BuildingEnvelope.Shelter),
				("TransitEntrance", new BuildingBrief { use = BuildingUse.Kept, frontage = 7, depth = 5, floors = 1, open = 0.6f }, BuildingEnvelope.Shelter),
			};
			foreach ((string Form, BuildingBrief Brief, BuildingEnvelope Want) f in forms)
			{
				Assert.AreEqual(f.Want, f.Brief.Envelope, f.Form + " is a " + f.Want);
			}

			// Every envelope is actually reached by the table, or one of the six is dead code
			foreach (BuildingEnvelope e in System.Enum.GetValues(typeof(BuildingEnvelope)))
			{
				Assert.IsTrue(forms.Any(f => f.Want == e), e + " is reached by one of the old forms");
			}
		}

		/// The plan's own example: eight metres of frontage, three floors, mid-row, a shop-front below. There is no
		/// other envelope it could be, and taking any one of those away changes the answer.
		[Test]
		public void TheBriefsOwnExampleCouldNotBeAnythingElse()
		{
			BuildingBrief shop = new BuildingBrief
			{
				use = BuildingUse.Mixed, frontage = 8.4f, depth = 11, floors = 3, age = 0.8f,
				attachment = BuildingAttachment.MidRow, ground = BuildingGroundFloor.ShopFront,
			};
			Assert.AreEqual(BuildingEnvelope.RowUnit, shop.Envelope);
			BuildingBrief alone = shop;
			alone.attachment = BuildingAttachment.Detached;
			Assert.AreEqual(BuildingEnvelope.Block, alone.Envelope, "detached, it is a block");
			BuildingBrief tall = shop;
			tall.floors = 6;
			Assert.AreEqual(BuildingEnvelope.Tower, tall.Envelope, "six floors, it is a tower");
			BuildingBrief spanned = shop;
			spanned.floors = 1;
			spanned.span = 9;
			Assert.AreEqual(BuildingEnvelope.Vault, spanned.Envelope, "one clear span, it is a vault");
		}

		/// A street of row units differs because the briefs differ, not because a die was rolled: five houses with
		/// their own frontages and ages come out five different sizes and five different weights of geometry.
		[Test]
		public void AStreetOfHousesDiffersBecauseItsBriefsDiffer()
		{
			List<int> triangles = new List<int>();
			List<float> widths = new List<float>();
			for (int k = 0; k < 5; k++)
			{
				BuildingBrief brief = House(6.4f + k * 0.8f, 10.5f, 2 + k % 2, 0.1f + k * 0.2f);
				brief.attachment = BuildingAttachment.MidRow;
				brief.ground = k < 2 ? BuildingGroundFloor.ShopFront : BuildingGroundFloor.Door;
				brief.seed = 100 + k;
				GraphResult r = Built(brief);
				triangles.Add(Triangles(r.Geometry));
				widths.Add(r.Geometry.Bounds().size.x);
			}

			Assert.AreEqual(5, triangles.Distinct().Count(), "five briefs, five different buildings: " + string.Join(", ", triangles));
			Assert.AreEqual(5, widths.Distinct().Count(), "and five different frontages");
			// Age alone changes the frontage's grain: the old core has narrower windows, so more piers
			BuildingBrief young = House(12, 11, 3, 0.05f);
			BuildingBrief old = House(12, 11, 3, 0.95f);
			Assert.Greater(old.PierWidth, young.PierWidth, "the old core carries more wall");
			Assert.Less(old.WindowWidth, young.WindowWidth, "and has narrower windows");
			Assert.AreNotEqual(Triangles(Built(young).Geometry), Triangles(Built(old).Geometry), "and so is built differently");
		}

		/// The seed is grain, never what a building is: with nothing on the ground floor to shutter, two buildings whose
		/// briefs differ only in their seed are the same building. That is the whole difference from a picker.
		[Test]
		public void TheSeedAloneChangesNothingStructural()
		{
			foreach (string name in BuildingGraphs.Names)
			{
				BuildingBrief a = Standard(name);
				BuildingBrief b = a;
				b.seed = a.seed + 4891;
				Assert.AreEqual(name, a.EnvelopeName, "the standard brief for " + name + " is one");
				Assert.AreEqual(Triangles(Built(a).Geometry), Triangles(Built(b).Geometry), name + " does not change with its seed");
				// A metre of play: a tower's crown keeps a little seeded grain, as the old grammar's crowns do (the disc
				// sweeps and the terrace plants where the seed says), and a shop's shutters move from bay to bay. The
				// building is the same building: the triangle count above is exact.
				Vector3 moved = Built(a).Geometry.Bounds().size - Built(b).Geometry.Bounds().size;
				Assert.Less(moved.magnitude, 1f, name + " is the same size (moved " + moved + ")");
			}
		}

		/// Every graph is readable: each envelope is split into the plan's named parts as node groups, and no graph or
		/// group holds more than a screenful (25 nodes)
		[Test]
		public void EveryEnvelopeIsNamedPartsInsideTheNodeBudget()
		{
			foreach (string name in BuildingGraphs.Names)
			{
				GeometryGraph graph = Envelope(name);
				Assert.LessOrEqual(graph.nodes.Count, 25, name + " itself is one screenful (" + graph.nodes.Count + " nodes)");
				List<string> parts = new List<string>();
				foreach (NodeData n in graph.nodes.Where(n => n.type == "Group/Node Group"))
				{
					GeometryGraph inner = n.GetDefault("Graph")?.obj as GeometryGraph;
					Assert.IsNotNull(inner, name + "'s group " + n.label + " has a graph");
					Assert.LessOrEqual(inner.nodes.Count, 25, name + " > " + inner.name + " is one screenful (" + inner.nodes.Count + " nodes)");
					parts.Add(inner.name);
				}

				Assert.Contains("Plinth", parts, name + " stands on a plinth");
				Assert.Contains("Shell", parts, name + " has a shell");
				// Everything with a street side has a frontage, which is the half the old grammar never built; only the
				// shelter has none, having no storey for a shop or a doorway to go in
				if (name != "Shelter")
				{
					Assert.Contains("Frontage", parts, name + " has a frontage");
				}
				foreach (string part in parts)
				{
					Assert.Contains(part, new[] { "Plinth", "Shell", "Floors", "Frontage", "Roof" }, name + "'s parts are the plan's");
				}
			}
		}

		/// The look is held by a budget per envelope, not by eye: generated geometry drifts towards smooth realism if
		/// nothing stops it
		[Test]
		public void EveryEnvelopeIsInsideItsTriangleBudget()
		{
			foreach (string name in BuildingGraphs.Names)
			{
				int triangles = Triangles(Built(Standard(name)).Geometry);
				Assert.Greater(triangles, 20, name + " built something");
				Assert.LessOrEqual(triangles, BuildingGraphs.BudgetTriangles[name], name + " is inside its budget (" + triangles + ")");
			}
		}

		/// Nothing hangs in the air and nothing is buried: every envelope's lowest geometry is its plinth, at the ground
		/// the brief put it on, and its top is about as tall as the brief asked
		[Test]
		public void EveryEnvelopeStandsOnItsGroundAndIsAsTallAsAsked()
		{
			foreach (string name in BuildingGraphs.Names)
			{
				BuildingBrief brief = Standard(name);
				Bounds box = Built(brief).Geometry.Bounds();
				Assert.LessOrEqual(box.min.y, 0.05f, name + " reaches the ground");
				Assert.GreaterOrEqual(box.min.y, -1.5f, name + " is not buried");
				float wanted = brief.PlinthHeight + brief.Height;
				Assert.Greater(box.max.y, wanted * 0.75f, name + " is about as tall as the brief asked (" + box.max.y + " of " + wanted + ")");
				Assert.Less(box.max.y, wanted * 1.9f, name + " is not taller than the brief asked (" + box.max.y + " of " + wanted + ")");
			}
		}

		/// Age is a date, not a state of repair: an old street is built heavier and tighter than the one beyond it, and
		/// both are in use. A cottage, a terrace and a modern infill can stand in one street because the age that made
		/// each of them is a number on its brief.
		[Test]
		public void AgeIsADateRatherThanAStateOfRepair()
		{
			BuildingBrief young = House(12, 11, 3, 0);
			BuildingBrief old = House(12, 11, 3, 1);
			Assert.Greater(old.PlinthHeight, young.PlinthHeight, "the old street sits higher");
			Assert.Greater(old.Proud, young.Proud, "and has a deeper stringcourse");
			Assert.Greater(old.PierWidth, young.PierWidth, "and carries more wall between its windows");
			Assert.IsTrue(young.Balconies, "the new homes have balconies");
			Assert.IsFalse(old.Balconies, "the old core does not");
			Assert.Greater(old.Tint.r - old.Tint.b, young.Tint.r - young.Tint.b, "and is limewashed warmer");
		}

		/// A shop-front reads as a shop in use: a board hung out over the way, and only the odd bay panelled over -
		/// a stock room or a unit between tenants, not a street of closed shops
		[Test]
		public void AShopFrontReadsAsAStreetInUse()
		{
			BuildingBrief shop = House(9, 11, 3, 0.9f);
			shop.ground = BuildingGroundFloor.ShopFront;
			Assert.Greater(shop.Sign, 0.5f, "an old high street hangs its boards out");
			Assert.Less(shop.Shuttered, 0.25f, "and only the odd bay is panelled over");
			BuildingBrief house = House(9, 11, 3, 0.9f);
			Assert.AreEqual(0f, house.Sign, "a house hangs no sign");
			Assert.AreEqual(0f, house.Shuttered, "and has no bays to panel");
			// The sign is real geometry the brief asked for, not a note in a comment
			Assert.Greater(Triangles(Built(shop).Geometry), Triangles(Built(house).Geometry), "a shop is more to build than a house");
		}

		/// A brief whose envelope is the one named, with that envelope's own numbers filled in: what the tests build
		private static BuildingBrief Standard(string name) => name switch
		{
			"Block" => new BuildingBrief { use = BuildingUse.Mixed, frontage = 24, depth = 13, floors = 4, age = 0.6f, ground = BuildingGroundFloor.ShopFront, seed = 3 },
			"Row Unit" => new BuildingBrief { use = BuildingUse.Homes, frontage = 8.4f, depth = 10.5f, floors = 3, age = 0.8f, attachment = BuildingAttachment.MidRow, ground = BuildingGroundFloor.Door, seed = 3 },
			"Tower" => new BuildingBrief { use = BuildingUse.Mixed, frontage = 18, depth = 16, floors = 6, age = 0.2f, ground = BuildingGroundFloor.Door, seed = 3 },
			"Hall" => new BuildingBrief { use = BuildingUse.Work, frontage = 26, depth = 15, floors = 2, age = 0.5f, ground = BuildingGroundFloor.Door, seed = 3 },
			"Vault" => new BuildingBrief { use = BuildingUse.Work, frontage = 16, depth = 10, floors = 1, span = 10, height = 7, ground = BuildingGroundFloor.YardGate, seed = 3 },
			_ => new BuildingBrief { use = BuildingUse.Kept, frontage = 6, depth = 4, floors = 1, height = 2.8f, pitch = 0.5f, ground = BuildingGroundFloor.Door, seed = 3 },
		};
	}
}
