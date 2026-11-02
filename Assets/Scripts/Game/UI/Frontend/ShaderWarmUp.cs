using System.Diagnostics;
using UnityEngine;

/// Prepares the shaders the game uses while the loading screen is up (Frontend's WarmUpState), so they don't stall the game
/// the first time something is drawn with them. The list is Resources/Shader Warm-up, saved from what has really been drawn
/// by Heliopause > Save Shaders for Warm-up. A little each frame, so the loading screen keeps moving.
public static class ShaderWarmUp
{
	private const string ListName = "Shader Warm-up";
	private const long MillisecondsAFrame = 50;

	private static ShaderVariantCollection _list;
	private static bool _looked;

	/// How far through the list, 0 .. 1
	public static float Progress => !_list || _list.variantCount == 0 ? 1 : (float)_list.warmedUpVariantCount / _list.variantCount;

	/// Prepares some more; true once they're all done, or there's no list
	public static bool Step()
	{
		if (!_looked)
		{
			_looked = true;
			_list = Resources.Load<ShaderVariantCollection>(ListName);
		}
		if (!_list)
		{
			return true;
		}
		Stopwatch watch = Stopwatch.StartNew();
		while (!_list.WarmUpProgressively(1))
		{
			if (watch.ElapsedMilliseconds >= MillisecondsAFrame)
			{
				return false;
			}
		}
		return true;
	}

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ResetStatics()
	{
		_list = null;
		_looked = false;
	}
}
