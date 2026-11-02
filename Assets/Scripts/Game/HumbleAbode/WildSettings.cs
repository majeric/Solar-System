using UnityEngine;

namespace HumbleAbode
{
	/// The wild scatter's reach, levels of detail and costs. Humble Abode's horizon is close (about 155 m standing,
	/// 1.1 km from 100 m up), so everything here is short-range: the rest of the planet is out of sight.
	[System.Serializable]
	public class WildSettings
	{
		[Header("Cells")]
		[Tooltip("Size of a cell of the sphere (m): each is filled from its own seed, about a hectare at 100 m")]
		public float cellSize = 100;
		public int seed = 290927;
		[Tooltip("Grow the wild from the baked wild map (WildMap: Kerr's stands over the whole planet) where there is one; off, from random candidates per cell as before")]
		public bool fromMap = true;
		[Tooltip("Cells are filled out to this distance from the camera (m), nearest first")]
		public float fillDistance = 1300;
		[Tooltip("Nothing is filled or drawn when the camera is higher than this above the sea (m)")]
		public float maxCameraHeight = 1500;
		[Tooltip("Time spent filling cells per frame (ms): each cell is a few hundred raycasts against the planet's collider")]
		public float buildBudgetMs = 1.5f;
		[Tooltip("Use at most this many of each plant's model variants (fewer variants, fewer draw calls)")]
		[Range(1, 7)] public int variantsPerPlant = 3;

		[Header("Drawing")]
		[Tooltip("Trees: full meshes within this distance (m), their cheap stand-ins beyond")]
		public float nearDistance = 220;
		[Tooltip("Nothing is drawn beyond this distance (m)")]
		public float drawDistance = 1300;
		[Tooltip("Bushes and rocks: full meshes within this distance (m), stand-ins out to smallFarDistance")]
		public float smallNearDistance = 110;
		public float smallFarDistance = 380;
		[Tooltip("Small things on the ground (plants, logs, stumps): drawn within this distance (m), not at all beyond")]
		public float groundDistance = 50;
		[Tooltip("Ground plants: how many times the catalogue's density. Twice at 50 m draws about what once did at 70 m (Majeric, 2026-11-02)")]
		public float groundDensity = 2;
		[Tooltip("Level-of-detail cross-fades (m): how wide the band is where a tree's full mesh dissolves into its " +
		         "stand-in, the same for bushes and rocks, and how far before the draw distance things dissolve out")]
		public float treeFade = 40;
		public float smallFade = 20;
		public float edgeFade = 150;
		[Tooltip("Trees cast shadows within this distance (m); bushes and rocks don't (every cascade draws its casters again)")]
		public float shadowDistance = 150;

		[Header("Collisions")]
		[Tooltip("Trunk and rock colliders are kept for cells within this distance (m) of the player or the ship")]
		public float colliderDistance = 70;
		public bool colliders = true;

		[Header("Where nothing grows")]
		[Tooltip("How big the woods and clearings are (m): the size of the noise that patches the land with woods")]
		public float woodScale = 350;

		[Header("Spacing")]
		[Tooltip("How far a tree's crown reaches from its trunk, as a share of its height")]
		public float crownRatio = 0.22f;
		[Tooltip("How far a bush or rock reaches from its centre, as a share of its height")]
		public float smallRatio = 0.45f;
		[Tooltip("Two trees stand at least this share of their two crowns apart (1: crowns just touch; lower lets them " +
		         "interlock, as in a wood)")]
		[Range(0.3f, 1.2f)] public float crownSpacing = 0.75f;
		[Tooltip("How much of its grid square a tree may wander within (1: anywhere, which can bring two trees in " +
		         "neighbouring squares together; lower is more even)")]
		[Range(0.2f, 1)] public float treeJitter = 0.7f;
		[Tooltip("Bushes, rocks and ground plants keep this far from a tree's trunk (m), and at least a fifth of its crown")]
		public float trunkClearance = 1.2f;

		[Header("Debugging")]
		[Tooltip("Log what the scatter draws (instances, draw calls, triangles) for the main camera every few seconds")]
		public bool logBudget;
	}
}
