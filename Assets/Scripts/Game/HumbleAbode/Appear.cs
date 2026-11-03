using Unity.Profiling;
using UnityEngine;

namespace HumbleAbode
{
	/// Dissolves a streamed-in place into view instead of letting it pop: on the renderers under it that use a shader
	/// with an _Appear property (HumbleAbode/Structure), ramps _Appear from 0 to 1 over a second or two, then removes
	/// itself. Add it to a place's root when its meshes are ready: Appear.On(root). Done, it takes its property block off
	/// the renderers that had none before: a renderer with a block isn't drawn instanced with its fellows, so every copy of
	/// a tree was its own draw in every pass (Majeric, 2026-10-28: "batch what you can")
	public class Appear : MonoBehaviour
	{
		[Tooltip("Seconds to dissolve in")]
		public float seconds = 1.5f;

		private static readonly int AppearId = Shader.PropertyToID("_Appear");
		private static readonly ProfilerMarker UpdateMarker = new ProfilerMarker("Appear.Update");
		private Renderer[] _renderers;
		private bool[] _hadBlock;
		private MaterialPropertyBlock _block;
		private float _t;

		/// Starts (or restarts) the dissolve on a place's root
		public static Appear On(GameObject root, float seconds = 1.5f)
		{
			if (!root)
			{
				return null;
			}
			Appear appear = root.GetComponent<Appear>() ?? root.AddComponent<Appear>();
			appear.seconds = seconds;
			appear.Begin();
			return appear;
		}

		private void Begin()
		{
			_t = 0;
			_block ??= new MaterialPropertyBlock();
			_renderers = GetComponentsInChildren<Renderer>(true);
			// Restarted midway (a pooled copy reused), the blocks are this dissolve's own: what came before still counts
			if (_hadBlock != null && _hadBlock.Length == _renderers.Length)
			{
				Apply(0);
				return;
			}
			_hadBlock = new bool[_renderers.Length];
			for (int i = 0; i < _renderers.Length; i++)
			{
				_hadBlock[i] = _renderers[i] && _renderers[i].HasPropertyBlock();
			}
			Apply(0);
		}

		private void Update()
		{
			using (UpdateMarker.Auto())
			{
				Dissolve();
			}
		}

		private void Dissolve()
		{
			if (_renderers == null)
			{
				Begin();
			}
			_t += Time.deltaTime / Mathf.Max(0.01f, seconds);
			if (_t >= 1)
			{
				Finish();
				Destroy(this);
				return;
			}

			Apply(Mathf.SmoothStep(0, 1, _t));
		}

		/// Fully in: the block off where there was none before, which leaves _Appear at its default (1)
		private void Finish()
		{
			Apply(1);
			for (int i = 0; i < _renderers.Length; i++)
			{
				if (_renderers[i] && !_hadBlock[i])
				{
					_renderers[i].SetPropertyBlock(null);
				}
			}
		}

		private void Apply(float appear)
		{
			foreach (Renderer r in _renderers)
			{
				if (!r)
				{
					continue;
				}
				r.GetPropertyBlock(_block);
				_block.SetFloat(AppearId, appear);
				r.SetPropertyBlock(_block);
			}
		}
	}
}
