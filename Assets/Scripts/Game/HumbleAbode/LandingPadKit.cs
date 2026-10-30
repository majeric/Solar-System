using System.Collections.Generic;
using UnityEngine;

namespace HumbleAbode
{
	/// The Landing Pad graph (Geometry Nodes, LandmarkGraphs.LandingPad) baked for the game (Heliopause &gt; Humble Abode
	/// &gt; Bake landing pad): a deck mesh for each of a few seeds (the greening and fading differ), its round
	/// collider and its edge lights, in the pad's own frame (y up, +z towards its settlement, the deck's top at
	/// LandingPads.Top). Every settlement's pad is one of these, set on its graded ground.
	public class LandingPadKit : ScriptableObject
	{
		public const string ResourcePath = "HumbleAbode/Landing Pad";

		[System.Serializable]
		public struct Box
		{
			public Vector3 centre;
			public Quaternion rotation;
			public Vector3 size;
		}

		[Tooltip("The deck, posts and rim, one mesh per seed (vertex coloured; the posts' glass marked to light at night)")]
		public Mesh[] decks = new Mesh[0];
		[Tooltip("The deck's collider: a convex mesh over the whole disc (built as a convex MeshCollider)")]
		public Mesh deckCollider;
		[Tooltip("Box colliders, for a kit baked before the round collider (empty once rebaked)")]
		public List<Box> boxes = new();
		[Tooltip("Where the edge posts' real lights hang")]
		public List<Vector3> lights = new();
		public Color lightColour = new(0.72f, 0.9f, 1f);
		public float lightRange = 10, lightIntensity = 2.6f;

		private static LandingPadKit _loaded;

		/// The baked kit (null if it hasn't been baked)
		public static LandingPadKit Load()
		{
			if (!_loaded)
			{
				_loaded = Resources.Load<LandingPadKit>(ResourcePath);
			}
			return _loaded;
		}

		/// A seed's deck
		public Mesh Deck(int seed) => decks.Length == 0 ? null : decks[(seed & 0x7fffffff) % decks.Length];
	}
}
