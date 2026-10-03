using System.Collections.Generic;
using UnityEngine;
using Form = FairWeather.Buildings.Form;

namespace FairWeather
{
	/// Street furniture and water: lamps with their lanterns, benches and the rest (Build(Props.Prop)), boats, and falls down the gullies. Part of the building grammar (TownGrammar.cs has the shared shapes and planting)
	public partial class TownGrammar
	{
		/// Lamps' lanterns are glass that is always lit at night (lit share 0 passes every window test)
		public static readonly Color Lantern = new(1.0f, 0.93f, 0.78f, 0);

		public void Build(Props.Prop prop)
		{
			Frame(prop.s, prop.a, prop.h, prop.yaw, prop.seed);
			_b = new Buildings.Building { s = prop.s, a = prop.a, yaw = prop.yaw, ground = prop.h };
			_kit.Tint = 0.1f;
			_share = 0.4f;
			_dark = false;
			// Far: street furniture is left out (under a pixel from a kilometre); lamps too, whose glowing discs face
			// down, away from anyone that far across the curve
			if (Far && prop.kind is Props.Kind.Lamp or Props.Kind.Bench or Props.Kind.Bin or Props.Kind.Fingerpost
				    or Props.Kind.Planter or Props.Kind.CafeTable or Props.Kind.PicnicTable or Props.Kind.ShuttleStop) return;
			switch (prop.kind)
			{
				case Props.Kind.Lamp:
					Frustum(0.16f, 0.12f, -0.2f, 0.3f, 8, White);
					Frustum(0.075f, 0.045f, 0.3f, 4.4f, 8, White);
					Frustum(0.08f, 0.08f, 0.9f, 1.0f, 8, Accent);
					Halo(4.4f);
					break;
				case Props.Kind.CafeTable:
					Frustum(0.05f, 0.05f, 0, 0.72f, 6, White);
					Frustum(0.45f, 0.45f, 0.72f, 0.76f, 12, White, White);
					for (var k = 0; k < 3; k++)
					{
						var angle = (k * 120 + Range(-15, 15)) * Mathf.Deg2Rad;
						var c = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * 0.8f;
						Frustum(0.2f, 0.2f, 0.42f, 0.46f, 8, Wood, Wood, c.x, c.y);
						Frustum(0.03f, 0.03f, 0, 0.42f, 5, White, null, c.x, c.y);
					}

					if (Range(0, 1) < 0.5f)
					{
						Frustum(0.03f, 0.03f, 0.76f, 2.4f, 5, White);
						Frustum(1.3f, 0.05f, 2.1f, 2.55f, 12, WarmWhite, null);
					}

					break;
				case Props.Kind.ShuttleStop:
					Prism(RoundedRect(1.8f, 0.25f, 0.01f, 0, 0, -0.6f), 0.42f, 0.48f, Wood, Wood, Wood);
					Vault(1.3f, 2.2f, 0.7f, 2.4f, White, null, null, 8, 0, 0);
					Frustum(0.06f, 0.06f, 0, 2.4f, 6, White, null, -2.0f, -0.9f);
					Frustum(0.06f, 0.06f, 0, 2.4f, 6, White, null, 2.0f, -0.9f);
					Frustum(0.07f, 0.07f, 0, 2.8f, 6, White, null, 2.6f, 0.6f);
					_kit.Box(P(2.6f, 0.6f, 2.6f), _x * 0.3f, _y * 0.04f, _z * 0.3f, Accent);
					break;
				case Props.Kind.Pod:
				{
					// A kiosk pod (after the reference): a glass drum under a thick white rim, a small dome
					var drum = Circle(2.2f, 20);
					Frustum(3.0f, 2.9f, -0.2f, 0.25f, 20, Stone, Stone);
					Prism(drum, 0.25f, 2.6f, Glass);
					Door(new Vector2(0, 2.2f), Vector2.up, 0.25f, 1.2f, 2.1f);
					Rim(drum, 2.6f, 0.55f, 0.9f, White, true);
					Frustum(2.0f, 2.0f, 3.15f, 3.3f, 20, Accent);
					FacetDome(1.9f, 0.9f, 3.3f, 16, 3, White, WarmWhite);
					break;
				}
				case Props.Kind.Canopy:
				{
					// A low sweeping white canopy on slender columns, its top planted
					var roof = Band(12, 5.5f, 2.2f, 16);
					_dark = true;
					Prism(roof, 3.6f, 3.95f, White, Garden, White, true);
					_dark = false;
					for (var x = -10f; x <= 10.01f; x += 5)
					{
						var t = x / 12;
						var y = 2.2f * (1 - t * t) - 1.1f;
						Frustum(0.12f, 0.12f, 0, 3.6f, 6, White, null, x, y - 1.8f);
					}

					for (var x = -9f; x <= 9.01f; x += 4.5f)
					{
						var t = x / 12;
						Plant(new Vector2(x, 2.2f * (1 - t * t) - 1.1f), 3.95f, 1);
					}

					break;
				}
				case Props.Kind.Hedge:
					// Far: a plain box
					Prism(RoundedRect(2.9f, 0.45f, 0.35f, Far ? 0 : 2), 0, 0.95f, Hedge, Hedge);
					break;
				case Props.Kind.PicnicTable:
					Prism(RoundedRect(0.9f, 0.4f, 0.1f, 1), 0.72f, 0.78f, Wood, Wood, Wood);
					foreach (var y in new[] { -0.7f, 0.7f }) Prism(RoundedRect(0.9f, 0.15f, 0.05f, 1, 0, y), 0.42f, 0.47f, Wood, Wood, Wood);
					foreach (var x in new[] { -0.7f, 0.7f }) Prism(RoundedRect(0.05f, 0.7f, 0.01f, 0, x, 0), 0, 0.72f, Wood);
					break;
				case Props.Kind.Bench:
					Prism(RoundedRect(0.9f, 0.22f, 0.01f, 0, 0, 0), 0.42f, 0.48f, Wood, Wood, Wood);
					Prism(RoundedRect(0.9f, 0.04f, 0.01f, 0, 0, -0.24f), 0.5f, 0.9f, Wood, Wood);
					foreach (var x in new[] { -0.75f, 0.75f }) Prism(RoundedRect(0.04f, 0.2f, 0.01f, 0, x, 0), 0, 0.42f, Dark);
					break;
				case Props.Kind.Bin:
					Frustum(0.22f, 0.25f, 0, 0.8f, 8, Dark, Slate);
					break;
				case Props.Kind.Planter:
					Prism(RoundedRect(0.9f, 0.9f, 0.2f, 1), 0, 0.6f, White, Garden);
					Prism(RoundedRect(0.5f, 0.5f, 0.2f, 1), 0.6f, 1.3f, Hedge, Hedge);
					break;
				case Props.Kind.Fingerpost:
					Prism(RoundedRect(0.06f, 0.06f, 0.01f, 0), 0, 2.4f, Wood, Wood);
					Prism(RoundedRect(0.45f, 0.02f, 0.01f, 0, 0.4f, 0), 2.0f, 2.2f, Wood, Wood, Wood);
					Prism(RoundedRect(0.02f, 0.4f, 0.01f, 0, 0, 0.35f), 1.7f, 1.9f, Wood, Wood, Wood);
					break;
				case Props.Kind.Rowboat:
					Hull(Range(2.2f, 2.8f), 0.7f, Range(0, 1) < 0.5f ? White : Wood, false);
					break;
				case Props.Kind.Sailboat:
					Hull(Range(3.2f, 4.2f), 1.0f, White, true);
					break;
			}
		}

		/// A modern luminaire: a thin white disc, its underside glowing (always lit at night), a cyan rim
		private void Halo(float z)
		{
			Frustum(0.42f, 0.42f, z, z + 0.07f, 16, White, White);
			Cap(Circle(0.36f, 16), z - 0.01f, -_z, Lantern, false);
			Frustum(0.43f, 0.43f, z + 0.02f, z + 0.05f, 16, Accent);
		}

		private void LanternHead(float z)
		{
			_kit.Quad(P(-0.2f, -0.2f, z), P(0.2f, -0.2f, z), P(0.2f, 0.2f, z), P(-0.2f, 0.2f, z), -_z, Lantern, 0);
			var ring = Circle(0.2f, 6);
			for (var k = 0; k < ring.Count; k++)
			{
				var p0 = ring[k];
				var p1 = ring[(k + 1) % ring.Count];
				var outward = Dir(new Vector2(p1.y - p0.y, -(p1.x - p0.x)));
				_kit.Quad(P(p0, z), P(p1, z), P(p1 * 1.4f, z + 0.45f), P(p0 * 1.4f, z + 0.45f), outward, Lantern, 0);
			}

			Frustum(0.36f, 0.05f, z + 0.45f, z + 0.75f, 6, Dark);
		}

		/// A boat's hull: pointed at the bow (+x), floating with its gunwale above the water; a mast and sail
		private void Hull(float halfLength, float halfBeam, Color colour, bool sail)
		{
			var outline = new List<Vector2>
			{
				new(halfLength, 0),
				new(halfLength * 0.45f, halfBeam),
				new(-halfLength * 0.8f, halfBeam * 0.9f),
				new(-halfLength, halfBeam * 0.6f),
				new(-halfLength, -halfBeam * 0.6f),
				new(-halfLength * 0.8f, -halfBeam * 0.9f),
				new(halfLength * 0.45f, -halfBeam),
			};
			var keel = outline.ConvertAll(p => p * 0.7f);
			for (var k = 0; k < outline.Count; k++)
			{
				var p0 = outline[k];
				var p1 = outline[(k + 1) % outline.Count];
				var k0 = keel[k];
				var k1 = keel[(k + 1) % keel.Count];
				var outward = Dir(new Vector2(p1.y - p0.y, -(p1.x - p0.x))) - _z * 0.5f;
				_kit.Quad(P(k0, -0.3f), P(k1, -0.3f), P(p1, 0.45f), P(p0, 0.45f), outward, colour);
			}

			Cap(outline, 0.3f, _z, Wood, false);
			if (!sail) return;
			Frustum(0.06f, 0.04f, 0.3f, halfLength * 2.2f, 5, White);
			_kit.Triangle(P(0.1f, 0, 0.9f), P(0.1f, 0, halfLength * 2.1f), P(-halfLength * 0.9f, 0, 0.9f), _y, White);
			_kit.Triangle(P(0.1f, 0, 0.9f), P(0.1f, 0, halfLength * 2.1f), P(-halfLength * 0.9f, 0, 0.9f), -_y, White);
		}

		/// Water down a gully: a ribbon over the ground, and foam where it meets the lake
		public void Build(Props.Fall fall)
		{
			var foam = new Color(0.9f, 0.95f, 1f, 0);
			_kit.Sweep(fall.points, -fall.width / 2, fall.width / 2, -0.1f, 0.05f, new Color(0.55f, 0.75f, 0.88f, 0), false);
			var end = fall.points[^1];
			Frame(end.x, end.y, RingSpace.WaterLevel, 0, 1);
			Frustum(fall.width * 0.9f, fall.width * 0.6f, -0.1f, 0.25f, 10, foam, foam);
		}
	}
}
