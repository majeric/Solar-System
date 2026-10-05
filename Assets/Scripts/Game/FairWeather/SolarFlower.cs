using System.Collections.Generic;
using UnityEngine;

namespace FairWeather
{
	/// The solar array's flower head as parts that move: the hub (boom and drum), one piece per petal hinged at the drum,
	/// and the truss that joins the petal tips. It folds like a fan: closing, each petal first turns edge-on about its own
	/// length (flat, the petals are far too wide to fold together: 24 of them up to 158 m across round a 70 m drum),
	/// then swings forward, closing like a bud towards the sun (swung back, 650 m petals on a 360 m boom would reach
	/// the mast); opening, the other way round. The truss and stays only hold together with the
	/// flower fully open, so they show only then. Used by SolarArray on the station and by the Solar Array Workshop.
	public class SolarFlower
	{
		/// The head: its +z faces the sun, the boom reaching back along -z
		public Transform Head { get; }

		private readonly List<Transform> _petals = new();
		private readonly GameObject _truss;
		private readonly int _count;
		private readonly float _innerRadius;
		private float _openness = -1;

		/// How far a folded petal swings forward from the flower's face, and how far a feathered one turns edge-on
		private const float FoldAngle = 84;
		private const float TwistAngle = 90;

		public SolarFlower(Transform parent, string name, float boomLength, int petals, float innerRadius, float outerRadius, float cup,
			Material frame, Material panel, HideFlags flags = HideFlags.None)
		{
			_count = petals;
			_innerRadius = innerRadius;
			Head = Part(name, parent, SolarArray.BuildHub(boomLength, innerRadius), frame, panel, flags).transform;
			var petal = SolarArray.BuildPetal(petals, innerRadius, outerRadius, cup);
			for (var p = 0; p < petals; p++)
			{
				_petals.Add(Part($"Petal {p + 1}", Head, petal, frame, panel, flags).transform);
			}
			_truss = Part("Truss", Head, SolarArray.BuildTruss(petals, innerRadius, outerRadius, cup), frame, panel, flags);
		}

		/// 0 folded shut into a bud, 1 open to the sun. Up to a half: the petals swing out (still edge-on); from a half
		/// to one they turn flat to face the sun
		public void SetOpenness(float openness)
		{
			openness = Mathf.Clamp01(openness);
			if (Mathf.Approximately(openness, _openness))
			{
				return;
			}
			_openness = openness;
			var unfold = Mathf.SmoothStep(0, 1, Mathf.Clamp01(openness * 2));
			var untwist = Mathf.SmoothStep(0, 1, Mathf.Clamp01(openness * 2 - 1));
			var fold = (1 - unfold) * FoldAngle;
			var twist = (1 - untwist) * TwistAngle;
			for (var p = 0; p < _count; p++)
			{
				var angle = 360f * p / _count;
				var round = Quaternion.AngleAxis(angle, Vector3.forward);
				// In the petal's own frame (x out along it, y across it, z to the sun): swing forward about y, turn about x
				var pose = round * Quaternion.AngleAxis(-fold, Vector3.up) * Quaternion.AngleAxis(twist, Vector3.right);
				_petals[p].localPosition = round * Vector3.right * _innerRadius;
				_petals[p].localRotation = pose;
			}

			_truss.SetActive(openness >= 0.999f);
		}

		private static GameObject Part(string name, Transform parent, Mesh mesh, Material frame, Material panel, HideFlags flags)
		{
			var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer)) { hideFlags = flags };
			go.transform.SetParent(parent, false);
			go.GetComponent<MeshFilter>().sharedMesh = mesh;
			go.GetComponent<MeshRenderer>().sharedMaterials = new[] { frame, panel };
			return go;
		}
	}
}
