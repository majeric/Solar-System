using UnityEngine;

namespace HumbleAbode
{
	/// Dissolves a streamed-in place into view instead of letting it pop: on the renderers under it that use a shader
	/// with an _Appear property (HumbleAbode/Structure), ramps _Appear from 0 to 1 over a second or two, then removes
	/// itself. Add it to a place's root when its meshes are ready: Appear.On(root)
	public class Appear : MonoBehaviour
	{
		[Tooltip("Seconds to dissolve in")]
		public float seconds = 1.5f;

		private static readonly int AppearId = Shader.PropertyToID("_Appear");
		private Renderer[] _renderers;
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
			Apply(0);
		}

		private void Update()
		{
			if (_renderers == null)
			{
				Begin();
			}
			_t += Time.deltaTime / Mathf.Max(0.01f, seconds);
			if (_t >= 1)
			{
				Apply(1);
				Destroy(this);
				return;
			}

			Apply(Mathf.SmoothStep(0, 1, _t));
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
