using UnityEngine;

/// Layers for what needn't be drawn, or cast a shadow, from far off, so a camera drops them by distance instead of drawing
/// them behind a hill or from a thousand metres up. The distances are measured along the view (the Universal pipeline
/// has no spherical culling), so things at the screen's edge go a little sooner. Only things with no collider go on these
/// layers: the walkable and grounded masks read a collider's layer. Both halves of the camera
/// split need the distances, and they aren't saved with a camera, so a copy of one needs them again.
public static class ReachLayers
{
	/// Small things: a river's grass, gravel and rocks
	public const int Detail = 20;
	/// A cell's lanes, walls and hedges merged, and its lane trees and signposts
	public const int Landscape = 21;
	/// Other bodies seen from a planet's night side, which the sun still lights (SunShadowCaster)
	public const int Bodies = 22;

	/// How far from the camera each is drawn (m): a river's grass, reeds and stones, a few hundred a cell, to their range as the crops
	/// are to theirs (LayoutTiles.PaintedReach), the river's bed and banks carrying on past them; the landscape as far as the tiles,
	/// each wall, hedge or fence dissolving out at its own range before that (LayoutTiles.RangeOf, Majeric's distance rules)
	public const float DetailReach = 250, LandscapeReach = Layout.LayoutTiles.FarReach;
	/// How far from the camera each casts a shadow (m): the sun's shadows end at the quality level's distance anyway
	private const float DetailShadows = 40, LandscapeShadows = 70;

	private static readonly float[] Reaches = Distances(DetailReach, LandscapeReach);
	private static readonly float[] Shadows = Distances(DetailShadows, LandscapeShadows);

	/// Moves a camera's view of these layers to their distances
	public static void Apply(Camera camera)
	{
		camera.layerCullDistances = Reaches;
	}

	/// The sun's shadows of these layers stop at their distances (directional lights only)
	public static void ApplyShadows(Light sun)
	{
		sun.layerShadowCullDistances = Shadows;
	}

	/// A light with a culling mask of its own lights these layers too
	public static void Include(Light light)
	{
		light.cullingMask |= 1 << Detail | 1 << Landscape | 1 << Bodies;
	}

	/// The renderers under root with no collider of their own go on a layer
	public static void Move(GameObject root, int layer)
	{
		foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>(true))
		{
			if (!renderer.GetComponent<Collider>())
			{
				renderer.gameObject.layer = layer;
			}
		}
	}

	private static float[] Distances(float detail, float landscape)
	{
		float[] distances = new float[32];
		distances[Detail] = detail;
		distances[Landscape] = landscape;
		return distances;
	}
}
