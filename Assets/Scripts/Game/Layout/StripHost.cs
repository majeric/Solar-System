using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using FairWeather;
using UnityEngine;

namespace Layout
{
	/// A ring's answers for what streams on it. Its ground is a baked lattice, so heights come back at once, in metres; its
	/// water stands at one level; and it has no horizon, so its woods reach right round to the far side
	public sealed class StripHost : ILayoutHost, INearGround
	{
		/// Further than the ring is across, so the far side stays built
		private const float WholeRing = 4000;

		/// How far trees and small plants are drawn, and how far the fine ground reaches (m)
		private const float TreesTo = 3300, SmallTo = 950, FineTo = 300;

		private readonly RingStrip space = GroundSpace.Ring;
		private WorldHeights heights;
		private LayoutGround edits;
		private FairWeatherTerrain terrain;
		private Vector3[] nearVertices, nearNormals;
		private Vector4[] nearShading;
		private int[] nearTriangles;
		private RingCellHiding hiding;
		private Material hidingFor;
		private int[] cellOfTriangle;
		private int labelledCells;

		public StripHost(CelestialBody body)
		{
			Body = body;
		}

		public CelestialBody Body { get; }

		public ISurface Surface => LayoutSurfaces.For(Body.bodyName);

		public bool Ready => true;

		public bool TerrainReady => true;

		public float Scale => 1;

		public float SeaRadius => space.WaterLevel;

		public float SeaLevel => space.WaterLevel;

		public float BaseLevel => 0;

		public float Apart(Vector3 footA, Vector3 footB)
		{
			Vector3 a = space.FromLocal(footA);
			Vector3 b = space.FromLocal(footB);
			return space.Distance(a.x, a.y, b.x, b.y);
		}

		public float HorizonFrom(Vector3 point) => float.PositiveInfinity;

		/// Answered before this returns: a ring's heights need no GPU
		public void AskHeights(Vector3[] feet, Action<float[]> got)
		{
			WorldHeights ground = Heights;
			float[] metres = new float[feet.Length];
			for (int i = 0; i < feet.Length; i++)
			{
				metres[i] = ground.HeightAt(feet[i]);
			}
			got(metres);
		}

		/// The layout's edits on heights from AskHeights, in place
		public int Edit(Vector3[] feet, float[] metres)
		{
			edits ??= LayoutGround.Read(Body.bodyName, 1);
			return edits == null ? 0 : EditMetres(edits, feet, metres);
		}

		/// The edits read heights as multiples of a radius, 1 at the base surface: a ring's radius for this is a metre
		private static int EditMetres(LayoutGround ground, Vector3[] feet, float[] metres)
		{
			for (int i = 0; i < metres.Length; i++)
			{
				metres[i] += 1;
			}
			int changed = ground.Edit(feet, metres);
			for (int i = 0; i < metres.Length; i++)
			{
				metres[i] -= 1;
			}
			return changed;
		}

		/// The layout's edits on a ring's height grid when it loads, as a planet's shape takes them in its height pass, so
		/// the ground and its colliders carry them too
		public static void EditGround(RingGrid grid, RingStrip space, string bodyName)
		{
			LayoutGround ground = LayoutGround.Read(bodyName, 1);
			if (ground == null || !ground.AnyEdits)
			{
				return;
			}
			Vector3[] feet = new Vector3[RingGrid.VertsAlong * RingGrid.VertsAcross];
			for (int chunk = 0; chunk < space.Chunks; chunk++)
			{
				float[] metres = grid.Chunk(chunk);
				for (int i = 0; i < RingGrid.VertsAlong; i++)
				{
					for (int j = 0; j < RingGrid.VertsAcross; j++)
					{
						feet[i * RingGrid.VertsAcross + j] = space.ToLocal(space.Wrap(grid.S(chunk, i)), grid.A(j), 0);
					}
				}
				EditMetres(ground, feet, metres);
			}
		}

		public float EdgeReach => 300;

		public float WoodReach => WholeRing;

		public float TreeEnd => TreesTo;

		public float SmallEnd => SmallTo;

		public float GroundReach => FineTo;

		/// Heights are metres already
		public float UnitMetres => 1;

		public float HeightOf(float metres) => metres;

		public Vector3 Stand(Vector3 foot, float height) => Surface.At(foot, height);

		public bool StreamsWoods => true;

		public bool StreamsEdges => true;

		public bool StreamsGround => false;

		public bool StreamsRivers => false;

		public INearGround NearGround => this;

		private WorldHeights Heights => heights ??= WorldHeights.FromBytes(System.IO.File.ReadAllBytes($"{GameAssets.Data("Assets/Generated/Layout")}/{Body.bodyName} Heights.bytes"));

		private FairWeatherTerrain Terrain => terrain ? terrain : terrain = Body.GetComponentInChildren<FairWeatherTerrain>(true);

		public bool NearReady => Terrain && Terrain.GroundMaterial;

		public Vector3[] NearVertices
		{
			get
			{
				MakeNear();
				return nearVertices;
			}
		}

		public Vector3[] NearNormals
		{
			get
			{
				MakeNear();
				return nearNormals;
			}
		}

		public Vector4[] NearShading
		{
			get
			{
				MakeNear();
				return nearShading;
			}
		}

		public int[] NearTriangles
		{
			get
			{
				MakeNear();
				return nearTriangles;
			}
		}

		/// The ring's 2 m lattice, the near mesh of FairWeatherTerrain's own corners and triangles, made once
		private void MakeNear()
		{
			if (nearVertices != null)
			{
				return;
			}
			StripGrid grid = (StripGrid)Heights.Grid;
			FairWeatherTerrain ground = Terrain;
			ground.EnsureGrids();
			Vector3[] vertices = new Vector3[grid.CornerCount];
			Vector3[] normals = new Vector3[vertices.Length];
			Vector4[] shading = new Vector4[vertices.Length];
			Parallel.For(0, vertices.Length, c =>
			{
				float s = grid.CornerS(c);
				float a = grid.CornerA(c);
				// (the terrain's own heights, which carry the layout's edits)
				float h = ground.Height(s, a);
				vertices[c] = grid.Place(c, h);
				normals[c] = ground.Normal(s, a);
				shading[c] = new Vector4(s, a, h, 0);
			});
			int[] triangles = new int[grid.TriangleCount * 3];
			for (int t = 0; t < grid.TriangleCount; t++)
			{
				grid.Corners(t, out triangles[t * 3], out triangles[t * 3 + 1], out triangles[t * 3 + 2]);
			}
			nearNormals = normals;
			nearShading = shading;
			nearTriangles = triangles;
			nearVertices = vertices;
		}

		/// The fine meshes are one for each cell's corners, as the lattice's triangles are already as fine as the grid
		public int Cuts => 1;

		/// The ring keeps its base chunks' colliders, which carry the edits, so the fine ground only draws
		public bool CutsHoles => false;

		public bool FineColliders => false;

		public Transform Parent => Body.transform;

		public int Layer => Terrain.gameObject.layer;

		public Material Material => Hiding.FineMaterial;

		public Matrix4x4 UnitToBody => Matrix4x4.identity;

		/// The terrain's material is replaced when it's rebuilt, so the hiding is made again for the new one
		private RingCellHiding Hiding
		{
			get
			{
				Material material = Terrain.GroundMaterial;
				if (hiding == null || hidingFor != material)
				{
					hiding?.Dispose();
					hiding = new RingCellHiding(Terrain, (StripGrid)Heights.Grid);
					hidingFor = material;
					if (cellOfTriangle != null)
					{
						hiding.Label(cellOfTriangle, labelledCells);
					}
				}
				return hiding;
			}
		}

		public Vector4 ShadingBeside(Vector4 shading, Vector4 reference)
		{
			shading.x = reference.x + space.Delta(reference.x, shading.x);
			return shading;
		}

		public bool HidesCells => cellOfTriangle != null;

		public bool WantsCellLabels => cellOfTriangle == null;

		public void LabelCells(int[] triangleCell, int cellCount)
		{
			cellOfTriangle = triangleCell;
			labelledCells = cellCount;
			Hiding.Label(triangleCell, cellCount);
		}

		public void RelabelCells(double budget)
		{
		}

		public void HideCells(IEnumerable<int> cells) => Hiding.Hide(cells);

		public bool HolesBusy => false;

		public void WhenHolesCut(Action action) => action();
	}
}
