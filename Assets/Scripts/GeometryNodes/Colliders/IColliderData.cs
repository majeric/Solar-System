using UnityEngine;

namespace GeometryNodes
{
	/// Collider descriptions stay in graph space until the output creates Unity components.
	public interface IColliderData
	{
		IColliderData Transformed(Matrix4x4 matrix);
		/// The collider's object's name (the game finds some by name, like the ship's COL_Door); empty for "Collider"
		string Name { get; set; }
		/// A trigger volume (a zone the game watches) rather than something solid
		bool Trigger { get; set; }
		/// While baking: the moving piece it rides on (0 for the frozen part)
		int Piece { get; set; }
		Collider Build(GameObject target);
		void DrawGizmos(Matrix4x4 parent);
	}
}
