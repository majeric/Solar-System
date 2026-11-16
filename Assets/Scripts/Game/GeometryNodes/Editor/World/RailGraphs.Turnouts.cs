using System.Collections.Generic;
using GeometryNodes;
using UnityEngine;
using static Heliopause.GeometryNodes.Editor.CityGraphs;

namespace Heliopause.GeometryNodes.Editor
{
	/// A turnout, where a line leaves another: what a real one adds to the two tracks running through it (Layout.LayoutEdges
	/// lays it at the toe, the plan's two lines already drawn across it). The switch rails, tapered and thrown for the
	/// straight road, the frog where one line's rail crosses the other's, the check rails that hold the wheels through it,
	/// long timbers under both roads, and the point machine. z is along the line from the toe, the leg curving away to
	/// the side asked for. Its radius sets the frog: a rail crosses the other road a gauge off, at the square root of
	/// twice the radius times the gauge along, 1 in 8 for a branch's 190 m and 1 in 10 for a main line's 300 m
	public static partial class RailGraphs
	{
		private const float Gauge = 1.435f, RailOffset = 0.7175f;

		/// How far the switch rails run from the toe (m)
		private const float BladeLength = 9;

		/// The turnouts' names: by the line's radius, leg to the left or the right of the way the line goes on
		public static string TurnoutName(float radius, int side) => $"Rail Turnout {(radius >= 250 ? 300 : 190)} {(side > 0 ? "Right" : "Left")}";

		private static readonly (float Radius, int Side)[] TurnoutKinds = { (190, 1), (190, -1), (300, 1), (300, -1) };

		public static string[] TurnoutNames => System.Array.ConvertAll(TurnoutKinds, k => TurnoutName(k.Radius, k.Side));

		[UnityEditor.MenuItem("Tools/Geometry Nodes/Create Rail Turnouts")]
		public static void CreateTurnouts()
		{
			_save = true;
			_made ??= new Dictionary<string, GeometryGraph>();
			EnsureFolder(Folder);
			foreach ((float radius, int side) in TurnoutKinds)
			{
				Add(TurnoutName(radius, side), b => TurnoutGraph(b, radius, side));
			}
			UnityEditor.AssetDatabase.SaveAssets();
		}

		/// The tall viaducts' two graphs, without making every rail graph again
		public static void CreateTallPiers()
		{
			_save = true;
			_made ??= new Dictionary<string, GeometryGraph>();
			EnsureFolder(Folder);
			Add("Rail Tall Pier", TallPierGraph);
			Add("Rail Pier Head", PierHeadGraph);
			UnityEditor.AssetDatabase.SaveAssets();
		}

		/// The leg's sideways reach at a distance along
		private static float Leg(float s, float radius) => s * s / (2 * radius);

		private static float FrogAt(float radius) => Mathf.Sqrt(2 * radius * Gauge);

		private static void TurnoutGraph(GraphBuilder b, float radius, int side)
		{
			b.Output(Join(b, Part(b, "Timbers", p => TurnoutTimbers(p, radius, side)), Part(b, "Switch Rails", p => TurnoutBlades(p, radius, side)),
				Part(b, "Frog", p => TurnoutFrog(p, radius, side)), Part(b, "Point Machine", p => TurnoutMachine(p, side))), "Geometry");
		}

		/// Sleepers lengthening as the roads part: each set reaches under both
		private static GraphBuilder.NodeRef TurnoutTimbers(GraphBuilder b, float radius, int side)
		{
			float end = FrogAt(radius) + 4;
			GraphBuilder.NodeRef Set(float from, float to, int count, string name)
			{
				float reach = Leg(to, radius);
				GraphBuilder.NodeRef timber = Slot(b, Paint(b, Move(b, Box(b, Vector3.one), Vector3.zero, new Vector3(2.7f + reach, 0.18f, 0.28f)), Sleeper), Plain);
				float x = side * reach / 2;
				return Row(b, timber, count, new Vector3(x, 0.09f, from), new Vector3(x, 0.09f, to), name);
			}
			return Join(b, Set(0.4f, end * 0.4f, 7, "Near timbers"), Set(end * 0.45f, end * 0.7f, 5, "Middle timbers"), Set(end * 0.75f, end, 5, "Far timbers"));
		}

		/// The two switch rails from the toe, a thin section that takes up the wheel from the stock rail beside it
		private static GraphBuilder.NodeRef TurnoutBlades(GraphBuilder b, float radius, int side)
		{
			GraphBuilder.NodeRef Section() => Poly(b, -0.04f, 0.16f, 0.04f, 0.16f, 0.03f, 0.335f, -0.03f, 0.335f);
			List<Vector3> curved = new List<Vector3>();
			List<Vector3> straight = new List<Vector3>();
			for (int i = 0; i <= 6; i++)
			{
				float s = BladeLength * i / 6;
				curved.Add(new Vector3(side * (Leg(s, radius) - RailOffset + 0.05f), 0, s));
				straight.Add(new Vector3(side * (RailOffset + 0.1f * (1 - i / 6f) - 0.05f), 0, s));
			}
			GraphBuilder.NodeRef blades = Join(b, Sweep(b, Path(b, curved).Label("Curved road's blade"), Section()), Sweep(b, Path(b, straight).Label("Straight road's blade"), Section()));
			GraphBuilder.NodeRef bar = BoxAt(b, new Vector3(Gauge + 0.3f, 0.05f, 0.12f), new Vector3(0, 0.2f, 0.5f), Dark).Label("Stretcher bar");
			return Join(b, Slot(b, Paint(b, blades, Steel), Plain), Slot(b, bar, Plain));
		}

		/// The frog, a steel casting where the rails cross, with its wing rails, and a check rail on the far rail of each road
		private static GraphBuilder.NodeRef TurnoutFrog(GraphBuilder b, float radius, int side)
		{
			float at = FrogAt(radius);
			float angle = Mathf.Atan(at / radius) * Mathf.Rad2Deg;
			GraphBuilder.NodeRef Rail(Vector3 position, float length, float turn, string name) =>
				Slot(b, Paint(b, Move(b, Box(b, Vector3.one), position, new Vector3(0.09f, 0.17f, length), new Vector3(0, turn, 0)), Steel), Plain).Label(name);
			float frogX = side * RailOffset;
			// Its top is 1 cm under the rails' (0.33): level with them, the dark casting's top lay in the steel wing rails' where they cross it
			GraphBuilder.NodeRef casting = Slot(b, Paint(b, Move(b, Box(b, Vector3.one), new Vector3(frogX, 0.195f, at + 0.6f), new Vector3(0.34f, 0.25f, 3.2f), new Vector3(0, side * angle / 2, 0)), Dark), Plain)
				.Label("Frog casting");
			GraphBuilder.NodeRef wing = Join(b, Rail(new Vector3(frogX - side * 0.22f, 0.245f, at - 1.1f), 2.6f, 0, "Wing rail"), Rail(new Vector3(frogX + side * 0.22f, 0.245f, at - 1.1f), 2.6f, side * angle, "Wing rail, far"));
			GraphBuilder.NodeRef checks = Join(b, Rail(new Vector3(-frogX + side * 0.09f, 0.245f, at), 4.2f, 0, "Straight road's check rail"),
				Rail(new Vector3(side * (Leg(at, radius) + RailOffset - 0.09f), 0.245f, at), 4.2f, side * angle, "Curved road's check rail"));
			return Join(b, casting, wing, checks);
		}

		/// The motor that throws the switch, beside the toe, in the kit's cyan for transit
		private static GraphBuilder.NodeRef TurnoutMachine(GraphBuilder b, int side)
		{
			float x = -side * 1.95f;
			GraphBuilder.NodeRef box = Slot(b, BoxAt(b, new Vector3(0.7f, 0.42f, 1.1f), new Vector3(x, 0.21f, 0.5f), Concrete), Plain).Label("Motor case");
			GraphBuilder.NodeRef cap = Slot(b, BoxAt(b, new Vector3(0.72f, 0.05f, 1.12f), new Vector3(x, 0.44f, 0.5f), Accent), CyanSlot).Label("Cyan cap");
			return Join(b, box, cap);
		}
	}
}
