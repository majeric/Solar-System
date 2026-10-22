using System.Collections.Generic;
using UnityEngine;

namespace Heliopause.GeometryNodes
{
	/// What a building is for. Mixed is shops or workshops under homes, the thing the old grammar never showed; Kept is
	/// a store, a shed or a shelter nobody lives or works in.
	public enum BuildingUse
	{
		Homes,
		Work,
		Mixed,
		Kept,
	}

	/// What the two neighbouring lots did. A row happens because lots agree, not because a row was drawn from a hat.
	public enum BuildingAttachment
	{
		Detached,
		EndOfRow,
		MidRow,
	}

	/// What the street sees at eye level, from the way's role and whether this side faces it
	public enum BuildingGroundFloor
	{
		ShopFront,
		Door,
		Blank,
		YardGate,
	}

	/// Which of the three authored styles a settlement is built in (Majeric, 2026-10-01 and -02): the city is white
	/// curved terraces and blue glass, the village is the same solarpunk in earth and timber, and the town sits
	/// between them - rammed earth and timber below, the city's white slab and glass above. A village, a town and a
	/// city should differ in material as well as in shape, and that is what this says.
	public enum BuildingTier
	{
		Village,
		Town,
		City,
	}

	/// The six shapes a brief can come out as. Everything that made the old grammar's thirty-five named forms distinct
	/// survives as numbers inside one of these, so no list is consulted to pick a building.
	public enum BuildingEnvelope
	{
		Block,
		RowUnit,
		Tower,
		Hall,
		Vault,
		Shelter,
	}

	/// A lot's brief: what the planner knows about a building before anything is built, and all the building is allowed
	/// to know. The envelope is derived from it by arithmetic (see Envelope), and the numbers the envelope needs that a
	/// planner shouldn't have to think about are derived too (WindowWidth, PlinthHeight, Tint and the rest), so two
	/// buildings differ because their briefs differ rather than because a die was rolled.
	///
	/// Shared by Humble Abode's and Fair Weather's planners: it mentions neither, and nothing in it is spherical or
	/// ring-bound. Seed is for grain within one building (which bay is shuttered), never for what it is.
	///
	/// Age is the big one, and it means what it means in an English village: a place built in layers over centuries,
	/// an old core of tight frontages and heavy walls inside later, more regular building, so a cottage, a terrace and
	/// a modern infill stand in the same street. It is read as a date, not as a state of repair: the old end has
	/// narrower windows, heavier piers, a deeper stringcourse, a taller plinth and a warmer limewash, and the new end
	/// has wide glass and balconies. Both are lived in and in use.
	public struct BuildingBrief
	{
		/// The grammar's floor height (m), shared with FloorsNode so storeys line up with the old forms
		public const float FloorHeight = 3.5f;

		// ---- the brief proper: the eight things the plan asks a quarter to hand down

		public BuildingUse use;

		/// Which of the three authored styles the settlement round it is built in
		public BuildingTier tier;

		/// Along the street (m), from the room left between its neighbours
		public float frontage;

		/// Front to back (m), from the quarter's plot depth
		public float depth;

		/// Storeys, from the quarter's density falling with distance from the centre
		public int floors;

		/// 0 the newest street, 1 the settlement's first: the radial field about the original centre
		public float age;

		public BuildingAttachment attachment;

		public BuildingGroundFloor ground;

		/// The fall across the plot (m), which the plinth takes up
		public float rise;

		/// The way downhill (degrees about the up, 0 being the building's front)
		public float downhill;

		// ---- character: what made the thirty-five forms distinct, as numbers

		/// Total height above its ground (m) for anything whose height is not its storeys: a needle, a silo, a mast.
		/// Zero means floors by FloorHeight.
		public float height;

		/// How far a curved front bows (m, its sagitta, towards the front): a crescent is a row with a curve
		public float curve;

		/// A single clear span wanted (m), so there are no storeys in it: a barn, a glasshouse, a hangar. Zero means
		/// floors and rooms.
		public float span;

		/// How much of the walls are glass, 0 to 1: a glasshouse 1, a laboratory half, a barn none
		public float glazed;

		/// How much of the walls are missing, 0 to 1: a pavilion, a stand, a field shelter open to the weather
		public float open;

		/// The roof's steepness as rise over half-span: 0 flat, 0.5 a farm roof, 1 steep. A farmhouse is a block with a
		/// steep roof.
		public float pitch;

		/// Grain within one building, never what it is
		public int seed;

		/// Total height above its ground (m)
		public float Height => height > 0 ? height : Mathf.Max(1, floors) * FloorHeight;

		/// The envelope, by arithmetic. The order is the argument: each test asks something the one below it can no
		/// longer be. Eight metres of frontage, three floors, mid-row and a shop-front below is a row unit and could
		/// not be anything else.
		public BuildingEnvelope Envelope
		{
			get
			{
				// Nothing above it and a clear span through it: the roof is the building (barn, glasshouse, hangar, byre)
				if (floors <= 1 && span > 0)
				{
					return BuildingEnvelope.Vault;
				}
				// Taller than it is wide, or simply tall: read from away, and crowned (tower, needle, silo). Tallness
				// is asked before smallness, or a needle on a six-metre base would come out a shed.
				if (floors >= 5 || Height / Mathf.Max(1, Mathf.Max(frontage, depth)) >= 1.5f)
				{
					return BuildingEnvelope.Tower;
				}
				// Small, or open to the weather: there is no inside to speak of (shed, hut, stand, field shelter)
				if (floors <= 1 && (open > 0.5f || frontage * depth < 48))
				{
					return BuildingEnvelope.Shelter;
				}
				// One big room under few storeys, and nobody sleeps in it (civic hall, school, depot, terminal, dome)
				if (floors <= 2 && use != BuildingUse.Homes && frontage >= 16 && depth >= 11)
				{
					return BuildingEnvelope.Hall;
				}
				// Its neighbours built to the same line, so it has party walls and only two faces
				if (attachment != BuildingAttachment.Detached)
				{
					return BuildingEnvelope.RowUnit;
				}
				return BuildingEnvelope.Block;
			}
		}

		// ---- numbers derived for the envelope, so a planner never sets them

		/// Windows: wide on the newest streets, narrow in the old core, where the wall carries more
		public float WindowWidth => Mathf.Lerp(2.6f, 1.1f, Saturated);

		/// The wall between windows: heavier the older the street
		public float PierWidth => Mathf.Lerp(0.9f, 1.6f, Saturated);

		/// How far a floor's rim stands proud: a thin modern band, a deep old stringcourse
		public float Proud => Mathf.Lerp(0.12f, 0.34f, Saturated);

		/// Balconies belong to the newer homes; the old core has none
		public bool Balconies => floors >= 3 && use != BuildingUse.Work && Saturated < 0.5f;

		/// The stone plinth under it, taller on the old streets, and always enough to take the plot's fall
		public float PlinthHeight => Mathf.Max(Mathf.Lerp(0.3f, 0.9f, Saturated), rise * 0.6f);

		/// The wall colour, from the tier and then limewashed warmer the older the street. The three tiers' colours are
		/// the ones VillageGraphs, TownGraphs and CivicGraphs already author (cob, lime render, white); they are
		/// repeated here rather than referenced because those live in the editor assembly and a brief must not.
		public Color Tint => tier switch
		{
			BuildingTier.Village => Color.Lerp(new Color(0.89f, 0.76f, 0.56f), new Color(0.84f, 0.68f, 0.46f), Saturated),
			BuildingTier.Town => Color.Lerp(new Color(0.97f, 0.97f, 0.96f), new Color(0.95f, 0.93f, 0.88f), Saturated),
			_ => Color.Lerp(new Color(0.97f, 0.97f, 0.96f), new Color(0.94f, 0.91f, 0.84f), Saturated),
		};

		/// The woodwork: a shop's piers and fascia, a gate's slats, an eaves beam. Timber in the village and the town,
		/// where the ground floor is earth and timber; in the city the trim is the wall, and only the glass stands out.
		public Color Trim => tier switch
		{
			BuildingTier.Village => new Color(0.50f, 0.34f, 0.20f),
			BuildingTier.Town => new Color(0.72f, 0.52f, 0.34f),
			_ => new Color(0.95f, 0.92f, 0.86f),
		};

		/// The stone of a plinth, a field wall or a coping: the field stone the village and town graphs already use
		public Color Stone => tier == BuildingTier.City ? new Color(0.64f, 0.62f, 0.58f) : new Color(0.66f, 0.60f, 0.50f);

		/// How much of the sunward roof slope carries solar. Everything this civilisation builds does; a city tower
		/// gives its roof to a terrace instead.
		public float Solar => Envelope == BuildingEnvelope.Tower ? 0f : tier == BuildingTier.City ? 0.45f : 0.75f;

		/// Which of Building/Crown's three a tower wears, from what it is for
		public string CrownKind => use switch
		{
			BuildingUse.Mixed => "Rings",
			BuildingUse.Homes => "Planted",
			_ => "Disc",
		};

		/// The share of ground-floor bays with a solid panel instead of glass: a stock room behind the shop, a unit
		/// between tenants. A working street has one or two; it is not a street of closed shops.
		public float Shuttered => ground == BuildingGroundFloor.ShopFront ? 0.18f : 0f;

		/// A shop in use hangs a sign out. Only a shop-front does, and the older the street the more likely a
		/// projecting board over the pavement rather than lettering flat on the fascia.
		public float Sign => ground == BuildingGroundFloor.ShopFront ? Mathf.Lerp(0.4f, 1f, Saturated) : 0f;

		/// A bed of planting round its foot: homes keep one, work and stores do not
		public bool FootBed => use is BuildingUse.Homes or BuildingUse.Mixed;

		private float Saturated => Mathf.Clamp01(age);

		/// The envelope graph's name, and its asset's: BuildingGraphs saves one graph per envelope under these
		public string EnvelopeName => Envelope switch
		{
			BuildingEnvelope.Block => "Block",
			BuildingEnvelope.RowUnit => "Row Unit",
			BuildingEnvelope.Tower => "Tower",
			BuildingEnvelope.Hall => "Hall",
			BuildingEnvelope.Vault => "Vault",
			_ => "Shelter",
		};

		/// The brief as the envelope graph's inputs. The names are the graph parameters BuildingGraphs declares, so
		/// this is the whole interface between a planner and a building.
		public Dictionary<string, object> Parameters()
		{
			return new Dictionary<string, object>
			{
				["Frontage"] = frontage,
				["Depth"] = depth,
				["Floors"] = Mathf.Max(1, floors),
				["Height"] = Height,
				["Age"] = Saturated,
				["Curve"] = curve,
				["Span"] = span,
				["Glazed"] = Mathf.Clamp01(glazed),
				["Open"] = Mathf.Clamp01(open),
				["Pitch"] = pitch,
				["Ground Floor"] = (int)ground,
				["Party Walls"] = (int)attachment,
				["Rise"] = rise,
				["Downhill"] = downhill,
				["Window Width"] = WindowWidth,
				["Pier Width"] = PierWidth,
				["Proud"] = Proud,
				["Balconies"] = Balconies,
				["Plinth Height"] = PlinthHeight,
				["Shuttered"] = Shuttered,
				["Sign"] = Sign,
				["Foot Bed"] = FootBed,
				["Colour"] = Tint,
				["Trim"] = Trim,
				["Stone"] = Stone,
				["Solar"] = Solar,
				["Seed"] = seed,
			};
		}
	}
}
