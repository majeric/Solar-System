using System.Collections.Generic;
using GeometryNodes;
using UnityEngine;

namespace Heliopause.GeometryNodes
{
	/// A planet's ground as a graph sees it: its centre and turn, the sea's radius, the ground's distance from the centre
	/// along any directions, and the share of woods the wild has there. The game fills it in (HumbleAbodeGround: the
	/// planet's own shape read back on the GPU, its land-use map): this assembly can't see the game's planets.
	public interface IPlanetGround
	{
		/// The planet's centre in world space
		Vector3 Centre { get; }

		/// The planet's turn: directions are in its own frame (spin axis up), as its land-use map's are
		Quaternion Rotation { get; }

		/// The sea's radius from the centre (m)
		float SeaRadius { get; }

		/// The ground's distance from the centre (m) along each direction (unit, the planet's own frame), all at once
		float[] Radii(Vector3[] directions);

		/// The share of woods (0 none, 1 dense forest) the wild has along a direction (the planet's own frame)
		float WoodAt(Vector3 direction);

		/// The climate band a spot falls in (0 tropical, 1 warm, 2 temperate, 3 boreal, 4 polar), drawn from the bands'
		/// blend across their edges by draw (0..1), and how wet it is there (0 dry .. 1 wet)
		int Band(Vector3 direction, float heightAboveSea, float draw, out float wetness);

		/// What grows of a kind ("Tree", "Bush", "Rock", "Ground") in a band, each a model to place; empty if nothing
		IReadOnlyList<PlanetPlant> Plants(int band, string kind);

		/// How many of a kind stand per hectare along a direction (the planet's own frame) in a band: the band's own
		/// density as the land there shares it out
		float Density(Vector3 direction, int band, string kind);
	}

	/// One model of a plant (or rock) the wild places: its shape (vertex-coloured, its foot at the origin, y up) at the
	/// model's own height, the heights it's placed at, its share among the band's of its kind, and where it grows
	public sealed class PlanetPlant
	{
		public string Name;
		public Geometry Shape;
		/// The shape's own height (m), so a placed height is a scale of it
		public float ModelHeight = 1;
		/// The heights it's placed at (m): the oldest (or a random draw) at the top
		public Vector2 Height = new(8, 12);
		public float Weight = 1;
		/// The wetness (0..1) it grows in
		public Vector2 Wetness = new(0, 1);
		/// The lowest height over the sea it grows at (m)
		public float MinAboveSea;
		/// The steepest ground it grows on (degrees)
		public float MaxSlope = 90;
		/// How far it's sunk into the ground (m)
		public float Sink;
		/// Lean with the ground (rocks, logs) instead of standing upright
		public bool FollowGround;
	}

	/// Where the graphs find the planet a point stands on (Terrain/Planet Cells): the game sets Find; with none, or no
	/// planet there, a graph finds no ground
	public static class PlanetSurface
	{
		/// The planet under a world point, or null
		public static System.Func<Vector3, IPlanetGround> Find;
	}
}
