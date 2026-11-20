using System.Collections.Generic;
using UnityEngine;

/// A model that conforms to whatever ground it is put on (Majeric, 2026-11-19: "I should be able to place the model on
/// any terrain and have that portion of it dynamically conform"). Put on an object that draws a model's baked mesh: the
/// mesh's ground parts (GroundFit: what the model's own graph marked as rooted in or draped on the ground) are fitted
/// to the scene's colliders under them, and again whenever the object is moved, turned or scaled, in the editor as in
/// play. The body never changes. With Stand On Ground, the object itself is first set on the ground under its origin.
/// The mesh drawn is a copy: the model's own mesh asset is never changed
[ExecuteAlways]
[RequireComponent(typeof(MeshFilter))]
public class GroundConform : MonoBehaviour
{
	[Tooltip("The model's mesh as baked, its ground marks in its third UV channel. Left empty, the Mesh Filter's own.")]
	public Mesh source;

	[Tooltip("The layers that are ground.")]
	public LayerMask ground = ~0;

	[Tooltip("Set the object itself on the ground under its origin before fitting its ground parts.")]
	public bool standOnGround = true;

	private Mesh _fitted;
	private Vector3[] _vertices;
	private readonly List<Vector4> _marks = new List<Vector4>();
	private Mesh _read;

	private void OnEnable()
	{
		Refit();
	}

	private void OnDisable()
	{
		MeshFilter filter = GetComponent<MeshFilter>();
		if (filter != null && source != null && filter.sharedMesh == _fitted)
		{
			filter.sharedMesh = source;
		}

		if (_fitted != null)
		{
			DestroyImmediate(_fitted);
		}

		_fitted = null;
		_read = null;
	}

	private void OnValidate()
	{
		_read = null;
	}

	private void Update()
	{
		if (transform.hasChanged || _read != source)
		{
			Refit();
		}
	}

	/// Fits the model to the ground as it now is under it. Called for you when the object moves; call it when the
	/// ground itself has changed
	public void Refit()
	{
		MeshFilter filter = GetComponent<MeshFilter>();
		if (filter == null)
		{
			return;
		}

		if (source == null && filter.sharedMesh != _fitted)
		{
			source = filter.sharedMesh;
		}

		if (source == null)
		{
			return;
		}

		if (_read != source)
		{
			if (_fitted != null)
			{
				DestroyImmediate(_fitted);
				_fitted = null;
			}

			_vertices = source.vertices;
			source.GetUVs(GroundFit.Channel, _marks);
			_read = source;
		}

		Physics.SyncTransforms();
		GroundFit.Ground under = GroundFit.Colliders(ground, transform);
		if (standOnGround && under(transform.position, transform.up, out Vector3 onGround))
		{
			transform.position = onGround;
		}

		GroundFit.Fit(_vertices, _marks, transform.localToWorldMatrix, under, out Vector3[] fitted);
		if (_fitted == null)
		{
			_fitted = Instantiate(source);
			_fitted.name = source.name + " (on the ground)";
			_fitted.hideFlags = HideFlags.DontSave;
		}

		_fitted.vertices = fitted;
		_fitted.RecalculateNormals();
		_fitted.RecalculateBounds();
		filter.sharedMesh = _fitted;
		transform.hasChanged = false;
	}
}
