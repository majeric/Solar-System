using UnityEngine;
using GeometryNodes;

namespace Heliopause.GeometryNodes
{
	/// What a form is asked to fill: a block of Width (along the street, x) by Depth (front to back, z, front +z),
	/// this many Storeys, and a Seed for the grain within the building
	public readonly struct FormSpec
	{
		public readonly float Width;
		public readonly float Depth;
		public readonly int Storeys;
		public readonly int Seed;

		public FormSpec(float width, float depth, int storeys, int seed)
		{
			Width = width;
			Depth = depth;
			Storeys = storeys;
			Seed = seed;
		}

		public float Rnd(int salt) => FormKitB.Hash(Seed, salt);
	}

	/// The drawings a form makes: the walls (and ground, decks, plinths), the roof, and the details (windows, doors, planting,
	/// solar), and what stands or lies on the ground apart from the building (Ground: a bed, a water butt; Paving: slabs on the
	/// ground), which a graph marks Rooted and Draped so they meet the ground wherever the model is placed (Ada3DGroundMarks). A graph
	/// runs the node once per part, each in a named group, so the editor shows them and the parts can be told apart by name in the
	/// scene. Most forms draw nothing on the ground apart from themselves, and leave the last two empty
	public sealed class FormParts
	{
		public readonly PrismWriter Walls = new();
		public readonly PrismWriter Roof = new();
		public readonly PrismWriter Details = new();
		public readonly PrismWriter Ground = new();
		public readonly PrismWriter Paving = new();
	}

	/// The base of the province forms (Saltmere, Carrowmoor, Appleforth): a building that fills a block of Width x
	/// Depth centred on the origin, standing on y = 0 with its front on +z, so a block builder can carve one to fit.
	/// Whatever the Width and Depth, nothing is drawn outside the block. Part picks which of the three drawings comes
	/// out as Mesh; Height is how tall the whole building is.
	public abstract class FormNodeB : GeoNode
	{
		protected abstract float DefaultWidth { get; }
		protected abstract float DefaultDepth { get; }
		protected virtual int DefaultStoreys => 2;

		public sealed override void Define()
		{
			InFloat("Width", DefaultWidth);
			InFloat("Depth", DefaultDepth);
			InInt("Storeys", DefaultStoreys);
			InInt("Seed", 1);
			DefineMore();
			Setting("Part", "Walls", "Walls", "Roof", "Details", "Ground", "Paving");
			OutGeometry("Mesh");
			Out("Height", ValueKind.Float);
		}

		/// Inputs a form has beyond the four every form takes
		protected virtual void DefineMore()
		{
		}

		public sealed override void Run(NodeContext ctx)
		{
			FormSpec spec = new FormSpec(Mathf.Max(3f, ctx.Float("Width")), Mathf.Max(3f, ctx.Float("Depth")), Mathf.Clamp(ctx.Int("Storeys"), 1, 6), ctx.Int("Seed"));
			FormParts parts = new FormParts();
			float height;
			// The form's boxes are kept while it is built and drawn together after, so none fights another (FormKitB.DrawBoxes)
			FormKitB.KeepBoxes();
			try
			{
				height = Build(ctx, spec, parts);
			}
			finally
			{
				FormKitB.DrawBoxes();
			}

			PrismWriter pick = ctx.Setting("Part") switch
			{
				"Roof" => parts.Roof,
				"Details" => parts.Details,
				"Ground" => parts.Ground,
				"Paving" => parts.Paving,
				_ => parts.Walls,
			};
			ctx.Set("Mesh", new Geometry { Mesh = FormMesh.Finish(pick) });
			ctx.Set("Height", height);
		}

		/// Draws the form into the three parts; returns its height
		protected abstract float Build(NodeContext ctx, FormSpec spec, FormParts parts);
	}

	/// Registers the province form nodes of Saltmere, Carrowmoor and Appleforth with the package. HeliopauseNodes holds
	/// the game's main list; these arrive by their own module so the forms can be added without touching it.
	public static class FormsBNodes
	{
		[UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
#if UNITY_EDITOR
		[UnityEditor.InitializeOnLoadMethod]
#endif
		public static void Register()
		{
			NodeRegistry.Register(Add);
		}

		private static void Add(NodeModule m)
		{
			m.Add(() => new CanalRowNode());
			m.Add(() => new StiltHouseNode());
			m.Add(() => new TurfHouseNode());
			m.Add(() => new HillHouseNode());
			m.Add(() => new EngawaHouseNode());
			m.Add(() => new CottagePairNode());
			m.Add(() => new OutbuildingNode());
		}
	}
}
