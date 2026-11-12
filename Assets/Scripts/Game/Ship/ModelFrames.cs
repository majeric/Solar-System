using UnityEngine;

/// A moving part of a model baked as a row of meshes, one for each step of the part's movement, shown by swapping the
/// mesh: the Solarpunk Shuttle's iris and boarding stair, whose shapes come from Ada3D's engine, which rebuilds the
/// whole model in about half a second, far too slow to run live while a door opens. The builder bakes the frames
/// from the graph's own input (Iris Open, Ramp Open), so the part moves as Majeric drew it, in steps.
[RequireComponent(typeof(MeshFilter))]
public class ModelFrames : MonoBehaviour
{
	[Tooltip("The graph input the frames were baked from, for reading the hierarchy")]
	public string input;
	[Tooltip("The part's mesh at evenly spaced values of the input, from 0 to 1")]
	public Mesh[] frames;

	private MeshFilter _filter;
	private int _shown = -1;

	/// Shows the frame nearest to the input's value (0..1)
	public void Show(float value)
	{
		if (frames == null || frames.Length == 0)
		{
			return;
		}
		if (!_filter)
		{
			_filter = GetComponent<MeshFilter>();
		}
		int frame = Mathf.Clamp(Mathf.RoundToInt(Mathf.Clamp01(value) * (frames.Length - 1)), 0, frames.Length - 1);
		if (frame != _shown)
		{
			_shown = frame;
			_filter.sharedMesh = frames[frame];
		}
	}
}
