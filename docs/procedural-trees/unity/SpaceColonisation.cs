using System;
using System.Collections.Generic;
using UnityEngine;

namespace Tutorial.Trees
{
	/// The numbers for growing a crown by space colonisation (Runions, Lane and Prusinkiewicz, 2007). The tree is
	/// not described by angles at all: you describe the space you want the crown to fill, and the branches grow
	/// towards the light in it.
	[Serializable]
	public class ColonisationSettings
	{
		[Tooltip("The crown's envelope: an ellipsoid this wide and this tall, its bottom at this height")]
		public float crownRadius = 3.2f;
		public float crownHeight = 4.5f;
		public float crownBottom = 3;
		[Tooltip("How many points of light are thrown into the envelope; more is a finer, bushier crown")]
		public int attractors = 400;
		[Tooltip("A point pulls on any branch tip within this distance (m)")]
		public float influence = 3;
		[Tooltip("A point is used up once a tip is this close (m); smaller grows further before stopping")]
		public float kill = 0.6f;
		[Tooltip("How far a tip grows each step (m)")]
		public float step = 0.35f;
		[Tooltip("The radius of the thinnest twig (m); the pipe model thickens everything below it")]
		public float twigRadius = 0.025f;
		[Tooltip("Da Vinci's exponent: a parent's radius^n is the sum of its children's. 2 is his rule; nearer 2.5 makes a sturdier trunk")]
		public float pipeExponent = 2.2f;
		public int maxSteps = 200;
	}

	/// Space colonisation. Each step: every attraction point finds the nearest tip within its influence and votes
	/// for it; every tip that got votes grows one step towards the average of them; any point with a tip inside its
	/// kill distance is removed. It stops when no tip has a vote or the points run out.
	public static class SpaceColonisation
	{
		private struct Node
		{
			public Vector3 Position;
			public int Parent;
			public Vector3 Pull;
			public int Votes;
			public float Radius;
		}

		public static List<Bone> Grow(ColonisationSettings c, int seed)
		{
			var rng = new System.Random(seed);
			var points = new List<Vector3>(c.attractors);
			// Points thrown at random and kept if inside the ellipsoid: rejection sampling
			while (points.Count < c.attractors)
			{
				var p = new Vector3(Rand(rng), Rand(rng), Rand(rng));
				if (p.sqrMagnitude > 1) continue;
				points.Add(new Vector3(p.x * c.crownRadius, c.crownBottom + c.crownHeight / 2 + p.y * c.crownHeight / 2, p.z * c.crownRadius));
			}

			// The trunk: nodes stacked from the ground to just under the crown, so the first pulls have a tip to act on
			var nodes = new List<Node>();
			var trunkSteps = Mathf.Max(1, Mathf.CeilToInt(c.crownBottom / c.step));
			for (var k = 0; k <= trunkSteps; k++)
			{
				nodes.Add(new Node { Position = Vector3.up * (c.crownBottom * k / trunkSteps), Parent = k - 1 });
			}

			var influenceSq = c.influence * c.influence;
			var killSq = c.kill * c.kill;
			for (var step = 0; step < c.maxSteps && points.Count > 0; step++)
			{
				for (var n = 0; n < nodes.Count; n++)
				{
					var node = nodes[n];
					node.Pull = Vector3.zero;
					node.Votes = 0;
					nodes[n] = node;
				}

				// Each point votes for its nearest tip. (A grid or k-d tree makes this fast; a plain scan is fine
				// for a few hundred points and a tree built once.)
				foreach (var p in points)
				{
					var best = -1;
					var bestSq = influenceSq;
					for (var n = 0; n < nodes.Count; n++)
					{
						var d = (p - nodes[n].Position).sqrMagnitude;
						if (d >= bestSq) continue;
						bestSq = d;
						best = n;
					}

					if (best < 0) continue;
					var node = nodes[best];
					node.Pull += (p - node.Position).normalized;
					node.Votes++;
					nodes[best] = node;
				}

				var grew = false;
				var count = nodes.Count;
				for (var n = 0; n < count; n++)
				{
					if (nodes[n].Votes == 0) continue;
					// The average direction of the pulls, plus a whisper of noise so straight rows of points don't
					// make straight branches
					var direction = (nodes[n].Pull / nodes[n].Votes + new Vector3(Rand(rng), Rand(rng), Rand(rng)) * 0.15f).normalized;
					nodes.Add(new Node { Position = nodes[n].Position + direction * c.step, Parent = n });
					grew = true;
				}

				if (!grew) break;
				points.RemoveAll(p =>
				{
					for (var n = count; n < nodes.Count; n++)
					{
						if ((p - nodes[n].Position).sqrMagnitude < killSq) return true;
					}

					return false;
				});
			}

			return ToBones(nodes, c);
		}

		/// Radii by the pipe model, from the twigs down: every leaf node starts at twigRadius, and each parent's
		/// radius^n is the sum of its children's radius^n. Nodes are appended after their parents, so one pass
		/// backwards through the list does it.
		private static List<Bone> ToBones(List<Node> nodes, ColonisationSettings c)
		{
			var childPower = new float[nodes.Count];
			for (var n = nodes.Count - 1; n >= 0; n--)
			{
				var node = nodes[n];
				node.Radius = childPower[n] > 0 ? Mathf.Pow(childPower[n], 1 / c.pipeExponent) : c.twigRadius;
				nodes[n] = node;
				if (node.Parent >= 0) childPower[node.Parent] += Mathf.Pow(node.Radius, c.pipeExponent);
			}

			var bones = new List<Bone>(nodes.Count);
			for (var n = 1; n < nodes.Count; n++)
			{
				var parent = nodes[nodes[n].Parent];
				bones.Add(new Bone
				{
					Start = parent.Position, End = nodes[n].Position,
					RadiusStart = parent.Radius, RadiusEnd = nodes[n].Radius,
					// Thick pieces are drawn with more sides; thin ones as twigs
					Level = nodes[n].Radius > c.twigRadius * 3 ? 0 : 2,
					Parent = nodes[n].Parent - 1,
					Tip = childPower[n] == 0,
				});
			}

			return bones;
		}

		private static float Rand(System.Random rng) => (float)rng.NextDouble() * 2 - 1;
	}
}
