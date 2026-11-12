using System.Collections.Generic;
using UnityEngine;

namespace Layout
{
	/// The ground already on a body, which the fine ground replaces near the player. A planet's is its generator's near
	/// mesh; a ring's will be its terrain. Only LayoutCellGround and LayoutRivers' lakes read this
	public interface INearGround
	{
		/// Whether the near mesh's arrays can be read yet
		bool NearReady { get; }

		Vector3[] NearVertices { get; }

		Vector3[] NearNormals { get; }

		Vector4[] NearShading { get; }

		int[] NearTriangles { get; }

		/// Where the fine ground's pieces go, and their layer and material: in the near mesh's own frame
		Transform Parent { get; }

		int Layer { get; }

		Material Material { get; }

		/// From the near mesh's frame to the body's
		Matrix4x4 UnitToBody { get; }

		/// A point's shading data as a mesh with another point in it should hold it: a ring's position round it runs on past
		/// the join, where it would otherwise jump from the whole way round to nothing inside a triangle
		Vector4 ShadingBeside(Vector4 shading, Vector4 reference);

		/// Whether cells can be hidden from the near mesh's drawing now
		bool HidesCells { get; }

		/// Whether the near mesh could hide cells, once it's told each triangle's cell
		bool WantsCellLabels { get; }

		void LabelCells(int[] triangleCell, int cellCount);

		void RelabelCells(double budget);

		/// The cells hidden from the near mesh's drawing from now on, replacing those hidden before. Those newly hidden
		/// dissolve out from a time on the ground's clock and those given back dissolve in (GroundFade.Now; 0: at once)
		void HideCells(IEnumerable<int> cells, float now);

		/// How many times a near triangle's edge is cut for the fine ground
		int Cuts { get; }

		/// Whether fine cells are cut from the near ground's colliders, and have colliders of their own
		bool CutsHoles { get; }

		bool FineColliders { get; }

		/// Whether holes are being cut in the near mesh or its colliders
		bool HolesBusy { get; }

		void WhenHolesCut(System.Action action);
	}

	/// A body's facts, for what streams on it: the builders' other half to ISurface, which holds the shape's maths. Everything a
	/// streamer needs that differs between a planet and a ring goes through here
	public interface ILayoutHost
	{
		CelestialBody Body { get; }

		ISurface Surface { get; }

		/// Whether the body's ground exists yet
		bool Ready { get; }

		/// Whether its far ground is made too
		bool TerrainReady { get; }

		/// Metres in one of the near mesh's units
		float Scale { get; }

		/// The same for the fine ground's own sums: a planet's works in multiples of its radius
		float UnitMetres { get; }

		/// The sea's distance from the centre (m), 0 or less for none
		float SeaRadius { get; }

		/// Where the water stands, as ISurface.Level reads it
		float SeaLevel { get; }

		/// The ground's datum as ISurface.Level reads it, which heights over the body are measured from
		float BaseLevel { get; }

		/// How far apart two feet are along the ground (m)
		float Apart(Vector3 footA, Vector3 footB);

		/// How far the ground can be seen from a point (m), before any margin
		float HorizonFrom(Vector3 point);

		/// The natural ground at some feet, as multiples of Scale, a frame or two later; null if they couldn't be read
		void AskHeights(Vector3[] feet, System.Action<float[]> got);

		/// The layout's edits on heights from AskHeights, in place. Safe on workers once AskHeights has been called
		int Edit(Vector3[] feet, float[] heights);

		/// The height as AskHeights gives them of a level in metres over the base surface
		float HeightOf(float metres);

		/// How far from the camera the edges and the woods build (m)
		float EdgeReach { get; }

		float WoodReach { get; }

		/// The most the fine ground reaches from the camera (m)
		float GroundReach { get; }

		INearGround NearGround { get; }
	}

	public static class LayoutHosts
	{
		/// The bodies with woods and edges: the planets, and the ring (docs/shared-builder-plan.md)
		public static IEnumerable<ILayoutHost> WithRing()
		{
			foreach (ILayoutHost host in All())
			{
				yield return host;
			}
			foreach (CelestialBody body in GameWorld.CurrentOrScene.Bodies)
			{
				if (body.GetComponent<SpinHabitat>())
				{
					yield return new StripHost(body);
				}
			}
		}

		/// The bodies the layout's other streamers run on. The ring joins them step by step (docs/shared-builder-plan.md)
		public static IEnumerable<ILayoutHost> All()
		{
			foreach (CelestialBody body in GameWorld.CurrentOrScene.Bodies)
			{
				if (body.bodyName == "Humble Abode" && body.GetComponent<PlanetRotation>())
				{
					yield return new PlanetLayoutHost(body);
				}
			}
		}
	}

	/// A planet's answers, from its generator and shape
	public sealed class PlanetLayoutHost : ILayoutHost, INearGround
	{
		private readonly CelestialBody body;
		private CelestialBodyGenerator generator;
		private LayoutGround edits;

		public PlanetLayoutHost(CelestialBody body)
		{
			this.body = body;
		}

		private CelestialBodyGenerator Generator => generator ? generator : generator = body.GetComponentInChildren<CelestialBodyGenerator>();

		public CelestialBody Body => body;

		public ISurface Surface => LayoutSurfaces.For(body.bodyName);

		public bool Ready => Generator;

		public bool TerrainReady => Generator.TerrainReady;

		public float Scale => Generator.BodyScale;

		public float SeaRadius => Generator.GetOceanRadius();

		public float SeaLevel
		{
			get
			{
				float radius = Generator.GetOceanRadius();
				return radius > 0 ? radius : body.radius;
			}
		}

		public float BaseLevel => body.radius;

		public float Apart(Vector3 footA, Vector3 footB) => Vector3.Angle(footA, footB) * Mathf.Deg2Rad * body.radius;

		public float HorizonFrom(Vector3 point)
		{
			float sea = SeaLevel;
			float above = point.magnitude - sea;
			return Mathf.Sqrt(Mathf.Max(0, 2 * sea * above));
		}

		public void AskHeights(Vector3[] feet, System.Action<float[]> got)
		{
			edits = LayoutGround.For(body);
			ComputeBuffer feetBuffer = new ComputeBuffer(feet.Length, sizeof(float) * 3);
			ComputeBuffer heightBuffer = new ComputeBuffer(feet.Length, sizeof(float));
			feetBuffer.SetData(feet);
			Generator.body.shape.RequestPlannedHeights(feetBuffer, heightBuffer, heights =>
			{
				feetBuffer.Release();
				heightBuffer.Release();
				got(heights);
			});
		}

		public int Edit(Vector3[] feet, float[] heights) => edits?.Edit(feet, heights) ?? 0;

		public float EdgeReach => 300;

		public float WoodReach => 1700;

		public float HeightOf(float metres) => 1 + metres / body.radius;

		public float GroundReach => float.PositiveInfinity;

		public float UnitMetres => body.radius;

		public int Cuts => 9;

		public bool CutsHoles => true;

		public bool FineColliders => true;

		public INearGround NearGround => this;

		public bool NearReady => Generator.NearMesh != null && Generator.NearVertices != null;

		public Vector3[] NearVertices => Generator.NearVertices;

		public Vector3[] NearNormals => Generator.NearNormals;

		public Vector4[] NearShading => Generator.NearShading.ToArray();

		public int[] NearTriangles => Generator.UncutNearTriangles;

		public Transform Parent => Generator.transform;

		public int Layer => Generator.gameObject.layer;

		public Material Material => Generator.TerrainMaterial;

		public Matrix4x4 UnitToBody => body.transform.worldToLocalMatrix * Generator.transform.localToWorldMatrix;

		public Vector4 ShadingBeside(Vector4 shading, Vector4 reference) => shading;

		public bool HidesCells => Generator.RenderTiles != null && Generator.RenderTiles.CellsReady;

		public bool WantsCellLabels => Generator.RenderTiles != null && !Generator.RenderTiles.CellsReady;

		public void LabelCells(int[] triangleCell, int cellCount) => Generator.RenderTiles.SetCells(triangleCell, cellCount);

		public void RelabelCells(double budget) => Generator.RenderTiles.Relabel(budget);

		public void HideCells(IEnumerable<int> cells, float now) => Generator.RenderTiles.HideCells(cells, now);

		public bool HolesBusy => Generator.HolesBusy;

		public void WhenHolesCut(System.Action action) => Generator.WhenHolesCut(action);
	}
}
