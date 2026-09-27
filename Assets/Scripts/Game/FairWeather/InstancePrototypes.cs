using System;
using System.Collections.Generic;
using UnityEngine;

namespace FairWeather
{
	/// The things Fair Weather's generator scatters, each with its near mesh and a cheap far stand-in, all drawn
	/// with the instanced shader. Built by the generator from the CC0 models; instance data refers to prototypes by
	/// their index here.
	public class InstancePrototypes : ScriptableObject
	{
		[Serializable]
		public class Part
		{
			public Mesh mesh;
			public int submesh;
			public Material material;
		}

		[Serializable]
		public class Prototype
		{
			public string name;
			[Tooltip("The model's own transform (the FBX's turn and scale), applied before the instance's")]
			public Matrix4x4 model = Matrix4x4.identity;
			public List<Part> near = new();
			public List<Part> far = new();
			[Tooltip("Height of the model at scale 1, metres")]
			public float height = 1;
			[Tooltip("Collider near the player: a trunk capsule (radius as a fraction of height), or none")]
			public float trunkRadius;
			public bool castShadows = true;
		}

		public List<Prototype> prototypes = new();

		public int IndexOf(string name) => prototypes.FindIndex(p => p.name == name);
	}
}
