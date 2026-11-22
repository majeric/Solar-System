using UnityEngine;
using GeometryNodes;
using static Heliopause.GeometryNodes.FormKitB;

namespace Heliopause.GeometryNodes
{
	/// The small buildings that stand where no tradition's form is chosen (Majeric's review of Farm Block, "What is the purpose of
	/// this block?", and his call, "Replace, then retire"): a lighthouse keeper's hut, a shed by the launch gantry, and a farm's
	/// fallback building, a two-storey house or a one-storey working building. The house style, as every province builds it: white
	/// rendered walls on a stone plinth, a planted flat roof with rounded corners (no pitched roofs, Majeric's call of 2026-11-21), timber doors and frames, blue glass. Every face is designed (Majeric,
	/// 2026-11-19: "the sides and backs of buildings are neglected"): a door and steps on the front, windows on both sides and the
	/// back, a back door on the house; something at the foot, drawn as ground parts for the graph to mark (Ground: a bed and a water
	/// butt, Rooted; Paving: an apron of slabs before a wide door, Draped). The block is Width x Depth about the origin, front +z, as
	/// Farm Block's was; the building stands back from the front by its foot's room, on a foundation of its own reaching down as far
	/// as its long side falls on the steepest ground a building stands on. Height is Farm Block's (twice the height above the
	/// ground): a farm building given 10 m or more is the house
	[GeoNode("World/Outbuilding")]
	public class OutbuildingNode : FormNodeB
	{
		protected override float DefaultWidth => 12;
		protected override float DefaultDepth => 9;

		private const float Plinth = 0.15f, Storey = 2.7f, Overhang = 0.35f;
		private static readonly Color Frame = LightWood;

		protected override void DefineMore()
		{
			InFloat("Height", 12);
			Setting("Kind", "Farm Building", "Farm Building", "Keeper's Hut", "Shed");
		}

		protected override float Build(NodeContext ctx, FormSpec f, FormParts parts)
		{
			string kind = ctx.Setting("Kind");
			bool hut = kind == "Keeper's Hut", shed = kind == "Shed";
			bool house = !hut && !shed && ctx.Float("Height") / 2 >= 5;
			bool wide = shed || (!hut && !house);
			float hx = f.Width / 2, hz = f.Depth / 2;
			float foot = Mathf.Clamp(f.Depth * 0.22f, 1.2f, 2.2f);
			float x0 = -hx + 0.3f, x1 = hx - 0.3f, z0 = -hz + 0.3f, z1 = hz - foot;
			int storeys = house ? 2 : 1;
			float eave = Plinth + storeys * Storey + (shed ? 0.5f : 0);

			// The foundation and its plinth course, a little proud of the walls; the walls on it
			float below = Mathf.Max(1.2f, GroundRule.Depth(Mathf.Max(x1 - x0, z1 - z0), GroundRule.BuildingSlope));
			Box(parts.Walls, x0 - 0.06f, x1 + 0.06f, -below, Plinth, z0 - 0.06f, z1 + 0.06f, Stone, BoxSides.All);
			Box(parts.Walls, x0, x1, Plinth, eave, z0, z1, White, BoxSides.Standing);

			// A planted roof with rounded corners, out past the walls, shrubs along its front (Majeric, 2026-11-21: "no pitched roofs at all";
			// these stood under a plain gable); a flue on the hut, solar on legs on the house and the working buildings
			const float Thick = 0.25f;
			PlantedRoof(parts.Roof, x0 - Overhang, x1 + Overhang, z0 - Overhang, z1 + Overhang, eave + Thick, Thick, 0.6f);
			float top = eave + Thick;
			int shrubs = Mathf.Max(2, Mathf.FloorToInt((x1 - x0) / 1.6f));
			for (int i = 0; i < shrubs; i++)
			{
				Shrub(parts.Roof, V(Mathf.Lerp(x0 + 0.5f, x1 - 0.5f, i / (float)(shrubs - 1)), top, z1 + Overhang - 0.45f), 0.32f, 0.55f, Hedge, i + 3);
			}
			if (hut)
			{
				Chimney(parts.Roof, x1 - 0.7f, (z0 + z1) / 2 - 0.4f, eave, top + 1.1f, 0.45f, Stone, DarkStone);
			}
			else
			{
				float px = Mathf.Min(2.2f, (x1 - x0) * 0.32f);
				SolarOnLegs(parts.Roof, -px, px, Mathf.Lerp(z0, z1, 0.6f), Mathf.Lerp(z0, z1, 0.25f), top);
			}

			Front(parts, f, x0, x1, z1, wide, house, hut);
			Sides(parts.Details, x0, x1, z0, z1, storeys);
			Back(parts.Details, x0, x1, z0, storeys, house);
			return eave + Thick + 1.2f;
		}

		/// The front: a door and its steps, windows beside it (and above it on the house); at its foot a bed and a water butt, or an
		/// apron of slabs before a wide door
		private static void Front(FormParts parts, FormSpec f, float x0, float x1, float z1, bool wide, bool house, bool hut)
		{
			PrismWriter d = parts.Details;
			float span = x1 - x0;
			float doorW = wide ? Mathf.Min(2.6f, span * 0.4f) : 1.0f, doorH = wide ? 2.6f : 2.2f;
			float doorX = wide ? 0 : x0 + span * 0.3f;
			FarmKit.DoorZ(d, doorX, z1, doorW, doorH, DarkWood, Plinth);
			StoopZ(d, doorX, z1, 1, Mathf.Max(doorW, HumanScale.DoorWidth) + 0.6f, Plinth, DarkStone);
			if (!wide)
			{
				WindowZ(d, x0 + span * 0.72f, Plinth + 1.5f, z1, 1, Mathf.Min(1.3f, span * 0.22f), 1.2f, Frame, Glass);
			}
			else
			{
				foreach (float side in new[] { -1f, 1f })
				{
					float wx = side * (doorW / 2 + (span / 2 - doorW / 2) * 0.5f);
					WindowZ(d, wx, Plinth + 1.8f, z1, 1, 0.8f, 0.7f, Frame, Glass);
				}
			}
			if (house)
			{
				foreach (float t in new[] { 0.3f, 0.72f })
				{
					WindowZ(d, x0 + span * t, Plinth + Storey + 1.4f, z1, 1, Mathf.Min(1.2f, span * 0.2f), 1.2f, Frame, Glass);
				}
			}

			// At the foot, clear of the wall by a hair: ground parts, which the graph marks so they meet the ground wherever it is placed
			float frontEdge = f.Depth / 2 - 0.1f;
			if (wide)
			{
				// Slabs before the door, about a metre each, a joint between them (Draped: each lies on the ground under it)
				float half = Mathf.Max(doorW, HumanScale.DoorWidth) / 2 + 0.6f;
				int across = Mathf.Max(1, Mathf.RoundToInt(2 * half / 1f)), out1 = Mathf.Max(1, Mathf.RoundToInt((frontEdge - z1 - 0.05f) / 1f));
				float sx = 2 * half / across, sz = (frontEdge - z1 - 0.05f) / out1;
				for (int i = 0; i < across; i++)
				{
					for (int k = 0; k < out1; k++)
					{
						float ax = -half + i * sx, az = z1 + 0.05f + k * sz;
						Box(parts.Paving, ax + 0.025f, ax + sx - 0.025f, 0, 0.06f, az + 0.025f, az + sz - 0.025f, DarkStone, BoxSides.All);
					}
				}
			}
			else
			{
				float bedX = x0 + span * 0.72f;
				Planter(parts.Ground, bedX, 0, z1 + 0.03f, Mathf.Min(1.6f, span * 0.3f), 0.45f, Wood, Green);
			}

			Butt(parts.Ground, (hut || house ? x0 + 0.5f : x1 - 0.5f), z1 + 0.45f, 0.32f, 0.85f, DarkWood);
		}

		/// Windows down each side, one every three metres or so, on every storey
		private static void Sides(PrismWriter d, float x0, float x1, float z0, float z1, int storeys)
		{
			int n = Mathf.Max(1, Mathf.FloorToInt((z1 - z0) / 3f));
			for (int s = 0; s < storeys; s++)
			{
				float cy = Plinth + s * Storey + 1.5f;
				for (int k = 0; k < n; k++)
				{
					float cz = Mathf.Lerp(z0, z1, (k + 0.5f) / n);
					WindowX(d, cz, cy, x1, 1, 0.9f, 1.1f, Frame, Glass);
					WindowX(d, cz, cy, x0, -1, 0.9f, 1.1f, Frame, Glass);
				}
			}
		}

		/// The back: windows across it on every storey, and on the house a back door with its steps
		private static void Back(PrismWriter d, float x0, float x1, float z0, int storeys, bool house)
		{
			float span = x1 - x0;
			int n = Mathf.Max(1, Mathf.FloorToInt(span / 3.5f));
			for (int s = 0; s < storeys; s++)
			{
				float cy = Plinth + s * Storey + 1.5f;
				for (int k = 0; k < n; k++)
				{
					float cx = Mathf.Lerp(x0, x1, (k + 0.5f) / n);
					if (house && s == 0 && k == n - 1 && n > 1)
					{
						continue;
					}
					WindowZ(d, cx, cy, z0, -1, 1.0f, 1.1f, Frame, Glass);
				}
			}
			if (house)
			{
				float bx = n > 1 ? Mathf.Lerp(x0, x1, (n - 0.5f) / n) : x0 + span * 0.8f;
				QuadZ(d, bx - 0.58f, bx + 0.58f, Plinth, Plinth + 2.3f, z0 - 0.02f, -1, White);
				QuadZ(d, bx - 0.5f, bx + 0.5f, Plinth, Plinth + 2.2f, z0 - 0.04f, -1, DarkWood);
				StoopZ(d, bx, z0, -1, 1.6f, Plinth, DarkStone);
			}
		}

		/// A water butt standing on the ground: a ten-sided drum with a lid, one closed solid
		private static void Butt(PrismWriter w, float x, float z, float radius, float height, Color colour)
		{
			const int Sides = 10;
			Vector3[] low = new Vector3[Sides], high = new Vector3[Sides];
			for (int k = 0; k < Sides; k++)
			{
				float a = k * Mathf.PI * 2 / Sides;
				low[k] = V(x + Mathf.Cos(a) * radius, 0, z + Mathf.Sin(a) * radius);
				high[k] = low[k] + Vector3.up * height;
			}

			FormMesh.Begin(w);
			FormMesh.Poly(w, high, Vector3.up, Tone(colour, 0.8f));
			FormMesh.Poly(w, low, Vector3.down, colour);
			for (int k = 0; k < Sides; k++)
			{
				int m = (k + 1) % Sides;
				Vector3 outward = (low[k] + low[m]) / 2 - V(x, 0, z);
				FormMesh.Poly(w, new[] { low[k], low[m], high[m], high[k] }, outward, colour);
			}

			FormMesh.End(w);
		}
	}
}
